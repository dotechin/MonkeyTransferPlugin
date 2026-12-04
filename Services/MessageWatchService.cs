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
	private readonly Dictionary<(string Bot, ulong Sender), PendingSend> pendingSends = new();

	private sealed class PendingSend(Guid watchId) {
		internal Guid WatchId { get; } = watchId;
		internal TaskCompletionSource<bool> Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
		internal int Replies { get; set; }
	}

	private static (string Bot, ulong Sender) Key(string bot, ulong sender) => (bot.ToUpperInvariant(), sender);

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
			if (pendingSends.ContainsKey(Key(watch.BotName, watch.SenderSteamID)) ||
				watches.Any(existing => IsActive(existing) && existing.BotName.Equals(watch.BotName, StringComparison.OrdinalIgnoreCase) && existing.SenderSteamID == watch.SenderSteamID)) {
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
		List<MessageWatch> due = [];
		List<MessageWatch> timedOut = [];
		await gate.WaitAsync().ConfigureAwait(false);
		try {
			List<MessageWatch> watches = Load();
			foreach (MessageWatch watch in watches.Where(static watch => watch.IntervalMinutes > 0)) {
				if (pendingSends.ContainsKey(Key(watch.BotName, watch.SenderSteamID))) {
					continue;
				}
				DateTimeOffset now = clock();
				if (watch.AwaitingReply && watch.ExpiresAt <= now) {
					watch.AwaitingReply = false;
					timedOut.Add(watch);
				}
				if (watch.AwaitingReply || watch.NextRunAt > now) {
					continue;
				}

				watch.StartedAt = now;
				watch.ExpiresAt = now.AddMinutes(watch.ReplyTimeoutMinutes);
				watch.NextRunAt = now.AddMinutes(watch.IntervalMinutes);
				watch.AwaitingReply = true;
				due.Add(watch);
			}
			if (due.Count > 0 || timedOut.Count > 0) {
				Save(watches);
			}
			foreach (MessageWatch watch in due) {
				pendingSends.Add(Key(watch.BotName, watch.SenderSteamID), new PendingSend(watch.Id));
			}
		} finally {
			gate.Release();
		}
		Task sends = Task.WhenAll(due.Select(watch => SendRecurringAsync(watch, send)));
		try {
			foreach (MessageWatch watch in timedOut) {
				onTimeout(watch);
			}
		} finally {
			await sends.ConfigureAwait(false);
		}
	}

	private bool IsActive(MessageWatch watch) => watch.IntervalMinutes > 0 || watch.ExpiresAt > clock();

	private async Task SendRecurringAsync(MessageWatch watch, Func<MessageWatch, Task<WatchSendResult>> send) {
		WatchSendResult result = WatchSendResult.Failed;
		try {
			result = await send(watch).ConfigureAwait(false);
		} finally {
			await FinishSendAsync(watch, result).ConfigureAwait(false);
		}
	}

	private async Task FinishSendAsync(MessageWatch watch, WatchSendResult result) {
		await gate.WaitAsync().ConfigureAwait(false);
		try {
			PendingSend pending = pendingSends[Key(watch.BotName, watch.SenderSteamID)];
			bool sent = false;
			try {
				if (result != WatchSendResult.Sent) {
					List<MessageWatch> watches = Load();
					MessageWatch? current = watches.Find(existing => existing.Id == watch.Id);
					if (current != null) {
						if (current.IntervalMinutes == 0) {
							watches.Remove(current);
						} else {
							current.AwaitingReply = false;
							if (result == WatchSendResult.BotUnavailable) {
								current.NextRunAt = clock().AddMinutes(1);
							}
						}
						Save(watches);
					}
				}
				sent = result == WatchSendResult.Sent;
			} finally {
				pending.Completion.TrySetResult(sent);
				if (pending.Replies == 0) {
					pendingSends.Remove(Key(watch.BotName, watch.SenderSteamID));
				}
			}
		} finally {
			gate.Release();
		}
	}

	internal async Task<bool> SendAndWatchAsync(MessageWatch watch, Func<Task<bool>> send) {
		await gate.WaitAsync().ConfigureAwait(false);
		try {
			List<MessageWatch> watches = Load();
			if (pendingSends.ContainsKey(Key(watch.BotName, watch.SenderSteamID)) ||
				watches.Any(existing => IsActive(existing) && existing.BotName.Equals(watch.BotName, StringComparison.OrdinalIgnoreCase) && existing.SenderSteamID == watch.SenderSteamID)) {
				throw new InvalidOperationException("An active watch already exists for that bot and user.");
			}

			watches.RemoveAll(existing => !IsActive(existing));
			watches.Add(watch);
			Save(watches);
			pendingSends.Add(Key(watch.BotName, watch.SenderSteamID), new PendingSend(watch.Id));
		} finally {
			gate.Release();
		}
		bool sent = false;
		try {
			sent = await send().ConfigureAwait(false);
			return sent;
		} finally {
			await FinishSendAsync(watch, sent ? WatchSendResult.Sent : WatchSendResult.Failed).ConfigureAwait(false);
		}
	}

	internal async Task<MessageWatch?> MatchAsync(string botName, ulong senderSteamID, string message, uint serverTimestamp = 0) {
		DateTimeOffset receivedAt = clock();
		(string Bot, ulong Sender) key = Key(botName, senderSteamID);
		PendingSend? pending;
		await gate.WaitAsync().ConfigureAwait(false);
		try {
			pendingSends.TryGetValue(key, out pending);
			if (pending != null) {
				pending.Replies++;
			}
		} finally {
			gate.Release();
		}
		if (pending != null) {
			await pending.Completion.Task.ConfigureAwait(false);
		}
		await gate.WaitAsync().ConfigureAwait(false);
		try {
			if (pending != null && !pending.Completion.Task.Result) {
				return null;
			}
			List<MessageWatch> watches = Load();
			MessageWatch? match = watches.FirstOrDefault(watch =>
				(watch.IntervalMinutes == 0 || watch.AwaitingReply) && watch.ExpiresAt > receivedAt &&
				watch.BotName.Equals(botName, StringComparison.OrdinalIgnoreCase) &&
				watch.SenderSteamID == senderSteamID &&
				(pending == null || watch.Id == pending.WatchId) &&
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
			if (pending != null && --pending.Replies == 0 && pending.Completion.Task.IsCompleted) {
				pendingSends.Remove(key);
			}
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
