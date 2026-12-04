using System.Text.Json;
using MonkeyTransferPlugin.Services;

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

			await TestRecurringAsync(path);
			await TestConcurrentSendsAsync(path);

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

	private static async Task TestConcurrentSendsAsync(string path) {
		DateTimeOffset now = DateTimeOffset.UtcNow;
		MessageWatchService service = new(path, () => now);
		MessageWatch first = new() {
			Id = Guid.NewGuid(), BotName = "MAIN", SenderSteamID = 123, NotifySteamID = 456,
			IntervalMinutes = 60, ReplyTimeoutMinutes = 1, Message = "!check",
			Pattern = @"(?<count>\d+)", Comparison = "gt", Threshold = 0
		};
		MessageWatch slow = new() {
			Id = Guid.NewGuid(), BotName = "MAIN", SenderSteamID = 124, NotifySteamID = 456,
			IntervalMinutes = 60, ReplyTimeoutMinutes = 1, Message = "!check",
			Pattern = @"(?<count>\d+)", Comparison = "gt", Threshold = 0
		};
		await service.AddRecurringAsync(slow);
		await service.AddRecurringAsync(first);
		TaskCompletionSource<bool> slowStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
		TaskCompletionSource<WatchSendResult> finishSlow = new(TaskCreationOptions.RunContinuationsAsynchronously);
		Task batch = service.RunDueAsync(watch => {
			if (watch.Id == slow.Id) {
				slowStarted.SetResult(true);
				return finishSlow.Task;
			}
			return Task.FromResult(WatchSendResult.Sent);
		}, _ => { });
		await slowStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
		Check(await service.MatchAsync("MAIN", 123, "3").WaitAsync(TimeSpan.FromSeconds(5)) != null,
			"A slow send must not block a timely reply to another watch.");
		MessageWatch oneTime = CreateWatch();
		oneTime.SenderSteamID = 125;
		Check(await service.SendAndWatchAsync(oneTime, () => Task.FromResult(true)).WaitAsync(TimeSpan.FromSeconds(5)), "Other sends must not be blocked.");
		Check(await service.MatchAsync("MAIN", 125, "yes").WaitAsync(TimeSpan.FromSeconds(5)) != null, "One-time replies must not be blocked.");

		Task<MessageWatch?> early = service.MatchAsync("MAIN", 124, "3");
		Check(!early.IsCompleted, "A reply for an in-flight send waits for its result.");
		now = now.AddMinutes(2);
		await service.RunDueAsync(_ => throw new Exception("In-flight sends must not overlap."), _ => { }).WaitAsync(TimeSpan.FromSeconds(5));
		finishSlow.SetResult(WatchSendResult.Sent);
		await batch.WaitAsync(TimeSpan.FromSeconds(5));
		Check(await early.WaitAsync(TimeSpan.FromSeconds(5)) != null, "A reply received before expiry remains valid while its send completes.");
		Check((await service.ListAsync()).Count == 2, "Concurrent sends and matches preserve other persisted watches.");
		await service.CancelAsync(first.Id);
		await service.CancelAsync(slow.Id);

		await service.AddRecurringAsync(slow);
		TaskCompletionSource<bool> failedStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
		TaskCompletionSource<WatchSendResult> finishFailure = new(TaskCreationOptions.RunContinuationsAsynchronously);
		Task failedBatch = service.RunDueAsync(_ => {
			failedStarted.SetResult(true);
			return finishFailure.Task;
		}, _ => { });
		await failedStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
		Task<MessageWatch?> failedReply = service.MatchAsync("MAIN", 124, "3");
		Check(await service.CancelAsync(slow.Id).WaitAsync(TimeSpan.FromSeconds(5)), "Cancellation must not wait for a network send.");
		try {
			await service.AddRecurringAsync(slow);
			throw new Exception("A replacement was accepted while the cancelled send was in flight.");
		} catch (InvalidOperationException) { }
		MessageWatch replacement = CreateWatch();
		replacement.SenderSteamID = 126;
		await service.SendAndWatchAsync(replacement, () => Task.FromResult(true));
		finishFailure.SetResult(WatchSendResult.Failed);
		await failedBatch.WaitAsync(TimeSpan.FromSeconds(5));
		Check(await failedReply.WaitAsync(TimeSpan.FromSeconds(5)) == null, "A failed send cannot trigger a notification.");
		Check((await service.ListAsync()).Single().Id == replacement.Id, "Failed send cleanup must not resurrect a cancelled watch or overwrite unrelated changes.");
		await service.CancelAsync(replacement.Id);
	}

	private static async Task TestRecurringAsync(string path) {
		DateTimeOffset now = DateTimeOffset.UtcNow;
		MessageWatchService service = new(path, () => now);
		MessageWatch watch = new() {
			Id = Guid.NewGuid(), BotName = "MAIN", SenderSteamID = 123, NotifySteamID = 456,
			IntervalMinutes = 60, ReplyTimeoutMinutes = 5, Message = "!checkemoticons",
			Pattern = @"(?<count>[0-9][0-9,]*)\s+you\s+don't\s+own\.", Comparison = "gt", Threshold = 0
		};
		string zero = "Emoticon(s) — 16,128\n └── 0 you don't own. I haven't any emoticon at my inventory you don't own yet.";
		string positive = "Emoticon(s) — 16,131\n └── 3 you don't own. I have 3 Emoticon(s) you don't own yet.";
		int sends = 0;
		int timeouts = 0;
		Task<WatchSendResult> Send(MessageWatch sent) {
			Check(sent.Message == "!checkemoticons", "Scheduled message must persist.");
			sends++;
			return Task.FromResult(WatchSendResult.Sent);
		}
		void Timeout(MessageWatch _) => timeouts++;

		await service.AddRecurringAsync(watch);
		try {
			await service.SendAndWatchAsync(CreateWatch(), () => throw new Exception("Must not send."));
			throw new Exception("A one-time watch overlapped a recurring watch.");
		} catch (InvalidOperationException) { }
		await service.RunDueAsync(Send, Timeout);
		Check(sends == 1, "The first check is due immediately.");
		service = new MessageWatchService(path, () => now);
		await service.RunDueAsync(Send, Timeout);
		Check(sends == 1, "An outstanding check survives restart and cannot overlap.");
		Check(await service.MatchAsync("MAIN", 123, "unrelated") == null, "Unrelated replies must not consume the check.");
		Check(await service.MatchAsync("MAIN", 123, zero) == null, "Zero must not notify despite the larger inventory total.");
		Check(await service.MatchAsync("MAIN", 123, positive) == null, "Only the first matching reply is evaluated per check.");
		await service.RunDueAsync(Send, Timeout);
		Check(sends == 1, "A completed check must wait for the next interval.");

		now = now.AddMinutes(60);
		await service.RunDueAsync(Send, Timeout);
		Check(sends == 2, "A new check runs at the next interval.");
		Check(await service.MatchAsync("MAIN", 123, positive, (uint) now.AddMinutes(-1).ToUnixTimeSeconds()) == null, "Old replies must not trigger a new check.");
		Check(await service.MatchAsync("MAIN", 123, positive) != null, "A positive missing-item count notifies.");
		Check(await service.MatchAsync("MAIN", 123, positive) == null, "A check cannot notify twice.");

		now = now.AddMinutes(60);
		await service.RunDueAsync(Send, Timeout);
		now = now.AddMinutes(5);
		await service.RunDueAsync(Send, Timeout);
		Check(timeouts == 1 && sends == 3, "A timeout is reported without starting another check early.");
		service = new MessageWatchService(path, () => now);
		now = now.AddMinutes(55);
		await service.RunDueAsync(_ => { sends++; return Task.FromResult(WatchSendResult.Failed); }, Timeout);
		Check(sends == 4 && !(await service.ListAsync()).Single().AwaitingReply, "Failed sends leave the schedule but no active reply window.");
		await service.RunDueAsync(Send, Timeout);
		Check(sends == 4, "Failed sends retry at the next interval.");
		now = now.AddMinutes(60);
		await service.RunDueAsync(Send, Timeout);
		Check(await service.MatchAsync("MAIN", 123, "1,234 you don't own.") != null, "Thousands separators are supported.");
		now = now.AddMinutes(60);
		await service.RunDueAsync(_ => { sends++; return Task.FromResult(WatchSendResult.BotUnavailable); }, Timeout);
		now = now.AddMinutes(1);
		await service.RunDueAsync(Send, Timeout);
		Check(await service.MatchAsync("MAIN", 123, positive) != null, "An unavailable bot is retried after one minute.");
		Check(await service.CancelAsync(watch.Id) && (await service.ListAsync()).Count == 0, "Cancelling removes the recurring schedule.");

		foreach ((string comparison, string reply, bool expected) in new[] {
			("gte", "2.5", true), ("eq", "2.5", true), ("ne", "2.5", false),
			("lt", "-1", true), ("lte", "2.5", true)
		}) {
			MessageWatch numeric = new() {
				Id = Guid.NewGuid(), BotName = "MAIN", SenderSteamID = 123, NotifySteamID = 456,
				IntervalMinutes = 1, ReplyTimeoutMinutes = 1, Message = "!checkemoticons",
				Pattern = @"(?<count>[-0-9.]+)", Comparison = comparison, Threshold = 2.5m
			};
			await service.AddRecurringAsync(numeric);
			await service.RunDueAsync(Send, Timeout);
			Check((await service.MatchAsync("MAIN", 123, reply) != null) == expected, $"Comparison {comparison} should evaluate the captured number.");
			await service.CancelAsync(numeric.Id);
		}

		try {
			MessageWatchService.ValidateRule("no-capture", "gt");
			throw new Exception("A pattern without a count capture was accepted.");
		} catch (ArgumentException) { }
		try {
			MessageWatchService.ValidateRule("(?<count>\\d+)", "invalid");
			throw new Exception("An invalid comparison was accepted.");
		} catch (ArgumentException) { }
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
