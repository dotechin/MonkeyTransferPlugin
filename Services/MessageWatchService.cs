using System.Text.Json;

namespace MonkeyItemTransferPlugin.Services;

internal sealed class MessageWatch {
	public Guid Id { get; set; }
	public string BotName { get; set; } = "";
	public ulong SenderSteamID { get; set; }
	public ulong NotifySteamID { get; set; }
	public DateTimeOffset StartedAt { get; set; }
	public DateTimeOffset ExpiresAt { get; set; }
	public string[] Keywords { get; set; } = [];
}

internal sealed class MessageWatchService {
	private readonly string path;
	private readonly SemaphoreSlim gate = new(1, 1);

	internal MessageWatchService(string path) => this.path = path;

	internal async Task<bool> SendAndWatchAsync(MessageWatch watch, Func<Task<bool>> send) {
		await gate.WaitAsync().ConfigureAwait(false);
		try {
			List<MessageWatch> watches = Load();
			if (watches.Any(existing => existing.ExpiresAt > DateTimeOffset.UtcNow && existing.BotName.Equals(watch.BotName, StringComparison.OrdinalIgnoreCase) && existing.SenderSteamID == watch.SenderSteamID)) {
				throw new InvalidOperationException("An active watch already exists for that bot and user.");
			}

			watches.RemoveAll(static existing => existing.ExpiresAt <= DateTimeOffset.UtcNow);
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
				watch.ExpiresAt > DateTimeOffset.UtcNow &&
				watch.BotName.Equals(botName, StringComparison.OrdinalIgnoreCase) &&
				watch.SenderSteamID == senderSteamID &&
				(serverTimestamp == 0 || serverTimestamp >= watch.StartedAt.ToUnixTimeSeconds()) &&
				watch.Keywords.Any(keyword => message.Contains(keyword, StringComparison.OrdinalIgnoreCase)));
			if (match != null) {
				watches.Remove(match);
				Save(watches);
			}

			return match;
		} finally {
			gate.Release();
		}
	}

	internal async Task<List<MessageWatch>> ListAsync() {
		await gate.WaitAsync().ConfigureAwait(false);
		try {
			return Load().Where(static watch => watch.ExpiresAt > DateTimeOffset.UtcNow).ToList();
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
			watch.SenderSteamID == 0 || watch.NotifySteamID == 0 || watch.StartedAt == default || watch.ExpiresAt <= watch.StartedAt ||
			watch.Keywords == null || watch.Keywords.Length == 0 || watch.Keywords.Any(string.IsNullOrWhiteSpace))) {
			throw new JsonException("Invalid message watch configuration.");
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
