using System.Text.Json;
using MonkeyItemTransferPlugin.Services;

internal static class WatchTests {
	internal static async Task RunAsync(string directory) {
		string path = Path.Combine(directory, "watches.json");
		MessageWatchService service = new(path);
		MessageWatch watch = CreateWatch();
		try {
			Check(await service.SendAndWatchAsync(watch, () => Task.FromResult(true)), "Send succeeds.");
			MessageWatchService restarted = new(path);
			Check((await restarted.ListAsync()).Count == 1, "Watch survives restart.");
			Check(await restarted.MatchAsync("other", watch.SenderSteamID, "yes") == null, "Other bot must not match.");
			Check(await restarted.MatchAsync("main", 99, "yes") == null, "Other sender must not match.");
			Check(await restarted.MatchAsync("main", watch.SenderSteamID, "no") == null, "Non-matching text must not match.");
			Check(await restarted.MatchAsync("main", watch.SenderSteamID, "yes", (uint) watch.StartedAt.AddSeconds(-10).ToUnixTimeSeconds()) == null, "Older messages must not match.");
			MessageWatch?[] results = await Task.WhenAll(
				restarted.MatchAsync("main", watch.SenderSteamID, "YES please"),
				restarted.MatchAsync("main", watch.SenderSteamID, "yes again"));
			Check(results.Count(static result => result != null) == 1, "Only the first match triggers.");
			Check((await restarted.ListAsync()).Count == 0, "Matched watch is removed persistently.");

			Check(!await service.SendAndWatchAsync(CreateWatch(), () => Task.FromResult(false)), "Send failure is reported.");
			Check((await service.ListAsync()).Count == 0, "Failed send does not leave a watch.");
			try {
				await service.SendAndWatchAsync(CreateWatch(), () => throw new InvalidOperationException("Send failed."));
				throw new Exception("Expected send failure.");
			} catch (InvalidOperationException exception) when (exception.Message == "Send failed.") { }
			Check((await service.ListAsync()).Count == 0, "A send exception does not leave a watch.");
			TaskCompletionSource<bool> sendStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
			TaskCompletionSource<bool> finishSend = new(TaskCreationOptions.RunContinuationsAsynchronously);
			Task<bool> sending = service.SendAndWatchAsync(CreateWatch(), async () => {
				sendStarted.SetResult(true);
				return await finishSend.Task;
			});
			await sendStarted.Task;
			Task<MessageWatch?> earlyReply = service.MatchAsync("MAIN", 123, "yes");
			Check(!earlyReply.IsCompleted, "Replies must wait until the send succeeds.");
			finishSend.SetResult(true);
			Check(await sending && await earlyReply != null, "An immediate reply is matched after sending.");
			MessageWatch expired = CreateWatch();
			expired.StartedAt = DateTimeOffset.UtcNow.AddMinutes(-2);
			expired.ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(-1);
			await service.SendAndWatchAsync(expired, () => Task.FromResult(true));
			Check(await service.MatchAsync("main", expired.SenderSteamID, "yes") == null, "Expired watches do not match.");
			MessageWatch active = CreateWatch();
			await service.SendAndWatchAsync(active, () => Task.FromResult(true));
			try {
				await service.SendAndWatchAsync(CreateWatch(), () => throw new Exception("Must not send."));
				throw new Exception("Duplicate watch was accepted.");
			} catch (InvalidOperationException) { }
			Check(await service.CancelAsync(active.Id), "Watch can be cancelled.");
			Check(!await service.CancelAsync(active.Id), "Cancelled watch cannot be cancelled twice.");

			File.WriteAllText(path, "invalid");
			try {
				await service.ListAsync();
				throw new Exception("Invalid file was accepted.");
			} catch (JsonException) { }
			Check(File.ReadAllText(path) == "invalid", "Invalid file is not overwritten.");
			Console.WriteLine("Message watch tests passed.");
		} finally {
			File.Delete(path);
		}
	}

	private static MessageWatch CreateWatch() => new() {
		Id = Guid.NewGuid(), BotName = "MAIN", SenderSteamID = 123, NotifySteamID = 456,
		StartedAt = DateTimeOffset.UtcNow, ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(10), Keywords = ["yes", "okay"]
	};

	private static void Check(bool condition, string message) {
		if (!condition) {
			throw new InvalidOperationException(message);
		}
	}
}
