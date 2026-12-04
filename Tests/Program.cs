using System.Text.Json;
using ArchiSteamFarm.Steam;
using MonkeyItemTransferPlugin.Services;

string directory = Path.Combine(Path.GetTempPath(), $"unique-alias-tests-{Guid.NewGuid():N}");
Directory.CreateDirectory(directory);
string path = Path.Combine(directory, "aliases.json");
bool IsPluginTarget(string command) => command is "unique" or "uniqwlist";
bool IsTarget(string command) => IsPluginTarget(command) || CommandAliasService.IsAsfCommand(command);
bool IsReserved(string command) => IsPluginTarget(command) || command == "uniqaliasadd";
CommandAliasService service = new(path, IsTarget, IsReserved);

try {
	Check(service.Expand(["missing"]) == null, "Unknown alias should not expand.");
	Check(service.Add("Deposit", ["unique", "MAIN", "DEPOSIT", "cards"]), "Alias should be created.");
	Check(!service.Add("deposit", ["unique"]), "Duplicate names should be case-insensitive.");
	Check(service.Expand(["DEPOSIT", "--force"])!.SequenceEqual(["unique", "MAIN", "DEPOSIT", "cards", "--force"]), "Expansion should append arguments.");

	CommandAliasService reloaded = new(path, IsTarget, IsReserved);
	Check(reloaded.List().Count == 1, "Alias should persist.");
	Check(reloaded.Expand(["deposit"])!.SequenceEqual(["unique", "MAIN", "DEPOSIT", "cards"]), "Reloaded alias should expand.");
	Check(reloaded.Remove("dEPosit") && !reloaded.Remove("deposit"), "Removal should be case-insensitive and report missing aliases.");
	Check(service.List().Count == 0, "Removal should persist.");

	Expect<ArgumentException>(() => service.Add("unique", ["unique"]));
	Expect<ArgumentException>(() => service.Add("bad-name", ["unique"]));
	Expect<ArgumentException>(() => service.Add("loop", ["loop"]));
	Expect<ArgumentException>(() => service.Add("bad", ["unique", ""]));
	Expect<ArgumentException>(() => service.Add("STATUS", ["unique"]));
	Check(service.Add("farmstatus", ["StAtUs", "MAIN"]), "ASF command should be a valid target.");
	Check(service.Add("advanced", ["transfer^"]), "ASF command variants should be valid targets.");
	Check(service.Expand(["farmstatus", "OTHER"])!.SequenceEqual(["StAtUs", "MAIN", "OTHER"]), "ASF arguments should be appended.");
	Check(reloaded.Expand(["advanced", "MAIN", "DEST"])!.SequenceEqual(["transfer^", "MAIN", "DEST"]), "ASF aliases should persist.");
	using CancellationTokenSource cancellation = new();
	string? result = await CommandAliasService.DispatchAsfAsync(service.Expand(["farmstatus", "OTHER"])!, EBotUserAccess.Master, 123, cancellation.Token,
		async (access, message, steamID, token) => {
			Check(CommandAliasService.IsAsfDispatchActive, "ASF fallback must not recursively dispatch an alias.");
			Check(access == EBotUserAccess.Master && steamID == 123 && token == cancellation.Token, "Caller context must be preserved.");
			Check(message == "StAtUs MAIN OTHER", "Expanded command must reach ASF.");
			await Task.Yield();
			Check(CommandAliasService.IsAsfDispatchActive, "Recursion guard must survive asynchronous execution.");
			return "ASF response";
		});
	Check(result == "ASF response" && !CommandAliasService.IsAsfDispatchActive, "ASF response and recursion guard must be restored.");
	try {
		await CommandAliasService.DispatchAsfAsync(["status"], EBotUserAccess.None, 0, CancellationToken.None,
			static (_, _, _, _) => throw new InvalidOperationException("Dispatch failed."));
		throw new InvalidOperationException("Expected dispatch failure.");
	} catch (InvalidOperationException exception) when (exception.Message == "Dispatch failed.") {
		Check(!CommandAliasService.IsAsfDispatchActive, "Recursion guard must be restored after failure.");
	}

	File.WriteAllText(path, "{\"STATUS\":[\"unique\"]}");
	Check(service.List().ContainsKey("status"), "Existing aliases that collide with ASF commands must remain manageable.");
	Check(service.Remove("status"), "Existing colliding aliases must be removable.");
	File.WriteAllText(path, "{\"uniqaliasadd\":[\"unique\"]}");
	Check(service.Remove("uniqaliasadd"), "Existing aliases colliding with new plugin commands must remain manageable.");
	Check(service.Add("spaces", ["unique", "Bot Name"]), "Arguments may contain spaces.");
	Check(service.Expand(["spaces"])!.SequenceEqual(["unique", "Bot Name"]), "Arguments should be preserved as tokens.");
	File.WriteAllText(path, "{\"Bad\":[\"unique\"],\"bad\":[\"unique\"]}");
	Expect<JsonException>(() => service.List());
	Expect<JsonException>(() => service.Add("safe", ["unique"]));
	Check(File.ReadAllText(path).Contains("\"Bad\""), "Invalid configuration must not be overwritten.");
	File.WriteAllText(path, "{\"bad\":[\"uniqaliasadd\"]}");
	Expect<JsonException>(() => service.Expand(["bad"]));
	Console.WriteLine("Command alias tests passed.");
	await WatchTests.RunAsync(directory);
} finally {
	File.Delete(path);
	Directory.Delete(directory);
}

static void Check(bool condition, string message) {
	if (!condition) {
		throw new InvalidOperationException(message);
	}
}

static void Expect<T>(Action action) where T : Exception {
	try {
		action();
	} catch (T) {
		return;
	}

	throw new InvalidOperationException($"Expected {typeof(T).Name}.");
}
