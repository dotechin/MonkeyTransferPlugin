using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MonkeyTransferPlugin.Services;

internal enum WatchSendResult {
	Sent,
	Failed,
	BotUnavailable
}

internal sealed class MessageWatch {
	public Guid Id { get; set; }
	public string BotName { get; set; } = "";
	public ulong SenderSteamID { get; set; }
	public ulong NotifySteamID { get; set; }
	public DateTimeOffset StartedAt { get; set; }
	public DateTimeOffset ExpiresAt { get; set; }
	public string[] Keywords { get; set; } = [];
	public int IntervalMinutes { get; set; }
	public int ReplyTimeoutMinutes { get; set; }
	public string Message { get; set; } = "";
	public string Pattern { get; set; } = "";
	public string Comparison { get; set; } = "";
	public decimal Threshold { get; set; }
	public DateTimeOffset NextRunAt { get; set; }
	public bool AwaitingReply { get; set; }
}

internal sealed class MessageWatchService {
	private readonly string path;
	private readonly SemaphoreSlim gate = new(1, 1);
	private readonly Func<DateTimeOffset> clock;

	internal MessageWatchService(string path, Func<DateTimeOffset>? clock = null) {
		this.path = path;
		this.clock = clock ?? (() => DateTimeOffset.UtcNow);
	}

	internal static void ValidateRule(string pattern, string comparison) {
		if (string.IsNullOrWhiteSpace(pattern) || comparison is not ("gt" or "gte" or "eq" or "ne" or "lt" or "lte")) {
			throw new ArgumentException("Provide a pattern and one of gt, gte, eq, ne, lt or lte.");
		}

		Regex regex = CreateRegex(pattern);
		if (!regex.GetGroupNames().Contains("count", StringComparer.Ordinal)) {
			throw new ArgumentException("The pattern must contain a named capture group (?<count>...).");
		}
	}

	private static Regex CreateRegex(string pattern) => new(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

	internal async Task AddRecurringAsync(MessageWatch watch) {
		ValidateRule(watch.Pattern, watch.Comparison);
		if (watch.IntervalMinutes < 1 || watch.IntervalMinutes > 525600 || watch.ReplyTimeoutMinutes < 1 ||
			watch.ReplyTimeoutMinutes > watch.IntervalMinutes || string.IsNullOrWhiteSpace(watch.Message)) {
			throw new ArgumentException("The interval and timeout must be 1-525600 minutes, and the timeout cannot exceed the interval.");
		}

		await gate.WaitAsync().ConfigureAwait(false);
		try {
			List<MessageWatch> watches = Load();
			if (watches.Any(existing => IsActive(existing) && existing.BotName.Equals(watch.BotName, StringComparison.OrdinalIgnoreCase) && existing.SenderSteamID == watch.SenderSteamID)) {
				throw new InvalidOperationException("An active watch already exists for that bot and user.");
			}
			watch.NextRunAt = clock();
			watches.Add(watch);
			Save(watches);
		} finally {
			gate.Release();
		}
	}

	internal async Task RunDueAsync(Func<MessageWatch, Task<WatchSendResult>> send, Action<MessageWatch> onTimeout) {
		await gate.WaitAsync().ConfigureAwait(false);
		try {
			List<MessageWatch> watches = Load();
			foreach (MessageWatch watch in watches.Where(static watch => watch.IntervalMinutes > 0)) {
				DateTimeOffset now = clock();
				if (watch.AwaitingReply && watch.ExpiresAt <= now) {
					watch.AwaitingReply = false;
					Save(watches);
					onTimeout(watch);
				}
				if (watch.AwaitingReply || watch.NextRunAt > now) {
					continue;
				}

				watch.StartedAt = now;
				watch.ExpiresAt = now.AddMinutes(watch.ReplyTimeoutMinutes);
				watch.NextRunAt = now.AddMinutes(watch.IntervalMinutes);
				watch.AwaitingReply = true;
				Save(watches);
				try {
					WatchSendResult result = await send(watch).ConfigureAwait(false);
					if (result != WatchSendResult.Sent) {
						watch.AwaitingReply = false;
						if (result == WatchSendResult.BotUnavailable) {
							watch.NextRunAt = clock().AddMinutes(1);
						}
						Save(watches);
					}
				} catch {
					watch.AwaitingReply = false;
					Save(watches);
					throw;
				}
			}
		} finally {
			gate.Release();
		}
	}

	private bool IsActive(MessageWatch watch) => watch.IntervalMinutes > 0 || watch.ExpiresAt > clock();

	internal async Task<bool> SendAndWatchAsync(MessageWatch watch, Func<Task<bool>> send) {
		await gate.WaitAsync().ConfigureAwait(false);
		try {
			List<MessageWatch> watches = Load();
			if (watches.Any(existing => IsActive(existing) && existing.BotName.Equals(watch.BotName, StringComparison.OrdinalIgnoreCase) && existing.SenderSteamID == watch.SenderSteamID)) {
				throw new InvalidOperationException("An active watch already exists for that bot and user.");
			}

			watches.RemoveAll(existing => !IsActive(existing));
			watches.Add(watch);
			Save(watches);
			bool sent;
			try {
				sent = await send().ConfigureAwait(false);
			} catch {
				watches.Remove(watch);
				Save(watches);
				throw;
			}

			if (!sent) {
				watches.Remove(watch);
				Save(watches);
			}

			return sent;
		} finally {
			gate.Release();
		}
	}

	internal async Task<MessageWatch?> MatchAsync(string botName, ulong senderSteamID, string message, uint serverTimestamp = 0) {
		await gate.WaitAsync().ConfigureAwait(false);
		try {
			List<MessageWatch> watches = Load();
			MessageWatch? match = watches.FirstOrDefault(watch =>
				(watch.IntervalMinutes == 0 || watch.AwaitingReply) && watch.ExpiresAt > clock() &&
				watch.BotName.Equals(botName, StringComparison.OrdinalIgnoreCase) &&
				watch.SenderSteamID == senderSteamID &&
				(serverTimestamp == 0 || serverTimestamp >= watch.StartedAt.ToUnixTimeSeconds()));
			if (match != null) {
				if (match.IntervalMinutes == 0) {
					if (!match.Keywords.Any(keyword => message.Contains(keyword, StringComparison.OrdinalIgnoreCase))) {
						return null;
					}
					watches.Remove(match);
					Save(watches);
				} else {
					Match result = CreateRegex(match.Pattern).Match(message);
					if (!result.Success || !result.Groups["count"].Success) {
						return null;
					}
					if (!decimal.TryParse(result.Groups["count"].Value, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out decimal count)) {
						throw new InvalidOperationException($"Message watch {match.Id} captured an invalid number.");
					}
					match.AwaitingReply = false;
					Save(watches);
					bool matched = match.Comparison switch {
						"gt" => count > match.Threshold,
						"gte" => count >= match.Threshold,
						"eq" => count == match.Threshold,
						"ne" => count != match.Threshold,
						"lt" => count < match.Threshold,
						"lte" => count <= match.Threshold,
						_ => throw new InvalidOperationException("Invalid message watch comparison.")
					};
					if (!matched) {
						return null;
					}
				}
			}

			return match;
		} finally {
			gate.Release();
		}
	}

	internal async Task<List<MessageWatch>> ListAsync() {
		await gate.WaitAsync().ConfigureAwait(false);
		try {
			return Load().Where(IsActive).ToList();
		} finally {
			gate.Release();
		}
	}

	internal async Task<bool> CancelAsync(Guid id) {
		await gate.WaitAsync().ConfigureAwait(false);
		try {
			List<MessageWatch> watches = Load();
			if (watches.RemoveAll(watch => watch.Id == id) == 0) {
				return false;
			}

			Save(watches);
			return true;
		} finally {
			gate.Release();
		}
	}

	private List<MessageWatch> Load() {
		string json;
		try {
			json = File.ReadAllText(path);
		} catch (FileNotFoundException) {
			return [];
		}

		List<MessageWatch>? watches = JsonSerializer.Deserialize<List<MessageWatch>>(json, JsonPersistence.JsonOptions);
		if (watches == null || watches.Any(static watch => watch == null || watch.Id == Guid.Empty || string.IsNullOrWhiteSpace(watch.BotName) ||
			watch.SenderSteamID == 0 || watch.NotifySteamID == 0 || watch.IntervalMinutes < 0 ||
			(watch.IntervalMinutes == 0 && (watch.StartedAt == default || watch.ExpiresAt <= watch.StartedAt ||
				watch.Keywords == null || watch.Keywords.Length == 0 || watch.Keywords.Any(string.IsNullOrWhiteSpace))) ||
			(watch.IntervalMinutes > 0 && (watch.IntervalMinutes > 525600 || watch.ReplyTimeoutMinutes < 1 || watch.ReplyTimeoutMinutes > watch.IntervalMinutes ||
				string.IsNullOrWhiteSpace(watch.Message) || string.IsNullOrWhiteSpace(watch.Pattern) || watch.NextRunAt == default ||
				watch.Comparison is not ("gt" or "gte" or "eq" or "ne" or "lt" or "lte") ||
				(watch.AwaitingReply && (watch.StartedAt == default || watch.ExpiresAt <= watch.StartedAt)))))) {
			throw new JsonException("Invalid message watch configuration.");
		}
		try {
			foreach (MessageWatch watch in watches.Where(static watch => watch.IntervalMinutes > 0)) {
				ValidateRule(watch.Pattern, watch.Comparison);
			}
		} catch (ArgumentException exception) {
			throw new JsonException("Invalid message watch pattern.", exception);
		}

		return watches;
	}

	private void Save(List<MessageWatch> watches) {
		string temporaryPath = $"{path}.{Guid.NewGuid():N}.tmp";
		try {
			File.WriteAllText(temporaryPath, JsonSerializer.Serialize(watches, JsonPersistence.JsonOptions));
			File.Move(temporaryPath, path, overwrite: true);
		} finally {
			if (File.Exists(temporaryPath)) {
				File.Delete(temporaryPath);
			}
		}
	}
}
