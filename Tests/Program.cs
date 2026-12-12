using System.Text.Json;
using System.Text;
using ArchiSteamFarm.Steam;
using MonkeyTransferPlugin.Models;
using MonkeyTransferPlugin.Services;

string directory = Path.Combine(Path.GetTempPath(), $"unique-alias-tests-{Guid.NewGuid():N}");
Directory.CreateDirectory(directory);
string path = Path.Combine(directory, "aliases.json");
bool IsPluginTarget(string command) => command is "mkt" or "mktwladd" or "mktwlist" or "mktwlremove" or "mktwlclear";
bool IsTarget(string command) => IsPluginTarget(command) || CommandAliasService.IsAsfCommand(command);
bool IsReserved(string command) => IsPluginTarget(command) || command == "mktaliasadd";
CommandAliasService service = new(path, IsTarget, IsReserved);

try {
	string[] pinnedAsfCommands = [
		"2FA", "2FANO", "2FAOK", "ADDLICENCE", "ADDLICENSE", "AL", "ALA", "BALANCE", "BGR", "BGRCLEAR",
		"ENCRYPT", "EXIT", "FARM", "FB", "FBADD", "FBRM", "FQ", "FQADD", "FQRM", "HASH", "HELP",
		"INPUT", "INVENTORY", "LEVEL", "LOOT", "LOOT%", "LOOT&", "LOOT@", "LOOT^", "MAB", "MABADD",
		"MABRM", "NICKNAME", "OA", "OWNS", "PAUSE", "PAUSE&", "PAUSE~", "PLAY", "POINTS", "PRIVACY",
		"R", "REDEEM", "REDEEMPOINTS", "REDEEM^", "RESET", "RESTART", "RESUME", "RL", "RMLICENCE",
		"RMLICENSE", "RP", "R^", "SA", "START", "STATS", "STATUS", "STOP", "TB", "TBADD", "TBRM",
		"TRANSFER", "TRANSFER%", "TRANSFER&", "TRANSFER@", "TRANSFER^", "UNPACK", "UPDATE", "UPDATEPLUGINS", "VERSION"
	];
	Check(CommandAliasService.AsfCommandNames.SetEquals(pinnedAsfCommands), "ASF aliases must match the pinned ASF built-in command list.");
	Check(!CommandAliasService.IsAsfCommand("NOTACOMMAND"), "Unsupported ASF commands must not be accepted as built-ins.");
	Check(!CommandAliasService.IsAsfCommand("mkt"), "Plugin commands are not ASF built-ins.");
	Check(CommandHelp.IsHelpRequest(["mkt", "--help"]) && CommandHelp.IsHelpRequest(["mkt", "-H"]), "Help flags in the command-level position should be recognized.");
	Check(!CommandHelp.IsHelpRequest(["mkt", "MAIN", "--help"]) && !CommandHelp.IsHelpRequest(["mkt", "message", "-h"]),
		"Help flags in trailing arguments or message text must not trigger help.");

	string[] pluginCommands = [
		"mkt", "maxedtransfer", "mktwladd", "mktwlist", "mktwlremove", "mktwlclear",
		"mktaliasadd", "mktaliaslist", "mktaliasremove", "monkeywatch", "monkeywatchrepeat",
		"monkeywatchlist", "monkeywatchcancel"
	];
	foreach (string pluginCommand in pluginCommands) {
		string help = CommandHelp.BuildMessage(pluginCommand.ToUpperInvariant());
		Check(help.StartsWith($"Usage: {pluginCommand}", StringComparison.Ordinal), $"Help should start with usage for {pluginCommand}.");
		Check(pluginCommands.All(name => help.Contains($"\n{name} |", StringComparison.Ordinal)),
			$"Help for {pluginCommand} should include the complete command overview.");
		Check(Encoding.UTF8.GetByteCount(help) <= 1500, $"Help for {pluginCommand} should remain compact for Steam chat.");
	}
	Check(CommandHelp.BuildMessage("mktwlist").Contains("toggle <index>|apply|cancel", StringComparison.Ordinal),
		"Whitelist list help should include inventory session operations.");
	Check(CommandHelp.BuildMessage("mkt").Contains("[gameID] [modes] [--force|-f]", StringComparison.Ordinal),
		"mkt help should document game ID filtering and the short force flag.");
	Check(CommandHelp.BuildMessage("maxedtransfer").StartsWith("Usage: maxedtransfer BotA BotB or maxedtransfer BotB", StringComparison.Ordinal),
		"Maxed transfer help should show both accepted argument forms.");
	Check(CommandHelp.BuildMessage("monkeywatchrepeat").Contains("<pattern> <gt|gte|eq|ne|lt|lte> <number>", StringComparison.Ordinal),
		"Recurring watch help should include comparison arguments.");
	Expect<ArgumentOutOfRangeException>(() => CommandHelp.BuildMessage("notacommand"));

	Check(service.Expand(["missing"]) == null, "Unknown alias should not expand.");
	Check(service.Add("Deposit", ["mkt", "MAIN", "DEPOSIT", "cards"]), "Alias should be created.");
	Check(!service.Add("deposit", ["mkt"]), "Duplicate names should be case-insensitive.");
	Check(service.Expand(["DEPOSIT", "--force"])!.SequenceEqual(["mkt", "MAIN", "DEPOSIT", "cards", "--force"]), "Expansion should append arguments.");

	CommandAliasService reloaded = new(path, IsTarget, IsReserved);
	Check(reloaded.List().Count == 1, "Alias should persist.");
	Check(reloaded.Expand(["deposit"])!.SequenceEqual(["mkt", "MAIN", "DEPOSIT", "cards"]), "Reloaded alias should expand.");
	Check(reloaded.Remove("dEPosit") && !reloaded.Remove("deposit"), "Removal should be case-insensitive and report missing aliases.");
	Check(service.List().Count == 0, "Removal should persist.");

	Expect<ArgumentException>(() => service.Add("mkt", ["mkt"]));
	Expect<ArgumentException>(() => service.Add("bad-name", ["mkt"]));
	Expect<ArgumentException>(() => service.Add("loop", ["loop"]));
	Expect<ArgumentException>(() => service.Add("old", ["unique"]));
	Expect<ArgumentException>(() => service.Add("bad", ["mkt", ""]));
	Expect<ArgumentException>(() => service.Add("STATUS", ["mkt"]));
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

	File.WriteAllText(path, "{\"STATUS\":[\"mkt\"]}");
	Check(service.List().ContainsKey("status"), "Existing aliases that collide with ASF commands must remain manageable.");
	Check(service.Remove("status"), "Existing colliding aliases must be removable.");
	File.WriteAllText(path, "{\"mktaliasadd\":[\"mkt\"]}");
	Check(service.Remove("mktaliasadd"), "Existing aliases colliding with new plugin commands must remain manageable.");
	File.WriteAllText(path, """{"transfer":["UnIqUe","MAIN","DEPOSIT"],"add":["uniqwladd","MAIN"],"list":["UNIQWLIST"],"remove":["uniqwlremove","2"],"clear":["uniqwlclear","--confirm"],"asf":["status","MAIN"]}""");
	Check(service.Expand(["transfer", "cards"])!.SequenceEqual(["mkt", "MAIN", "DEPOSIT", "cards"]), "Legacy transfer alias should migrate on load.");
	Check(service.Expand(["add"])!.SequenceEqual(["mktwladd", "MAIN"]), "Legacy add alias should migrate.");
	Check(service.Expand(["list"])!.SequenceEqual(["mktwlist"]), "Legacy list alias should migrate case-insensitively.");
	Check(service.Expand(["remove"])!.SequenceEqual(["mktwlremove", "2"]), "Legacy remove alias should migrate.");
	Check(service.Expand(["clear"])!.SequenceEqual(["mktwlclear", "--confirm"]), "Legacy clear alias should migrate.");
	Check(service.Expand(["asf"])!.SequenceEqual(["status", "MAIN"]), "ASF aliases should remain unchanged.");
	Check(service.Add("newalias", ["mkt"]), "Adding an alias should save migrated aliases.");
	Check(new CommandAliasService(path, IsTarget, IsReserved).Expand(["transfer"])!.SequenceEqual(["mkt", "MAIN", "DEPOSIT"]), "Migration should persist when aliases are updated.");
	Check(service.Add("spaces", ["mkt", "Bot Name"]), "Arguments may contain spaces.");
	Check(service.Expand(["spaces"])!.SequenceEqual(["mkt", "Bot Name"]), "Arguments should be preserved as tokens.");
	File.WriteAllText(path, "{\"Bad\":[\"mkt\"],\"bad\":[\"mkt\"]}");
	Expect<JsonException>(() => service.List());
	Expect<JsonException>(() => service.Add("safe", ["mkt"]));
	Check(File.ReadAllText(path).Contains("\"Bad\""), "Invalid configuration must not be overwritten.");
	File.WriteAllText(path, "{\"bad\":[\"mktaliasadd\"]}");
	Expect<JsonException>(() => service.Expand(["bad"]));

	TestWhitelistPersistence(directory);
	Console.WriteLine("Command alias tests passed.");
	await WatchTests.RunAsync(directory);
} finally {
	Directory.Delete(directory, recursive: true);
}

static void TestWhitelistPersistence(string directory) {
	string whitelistPath = Path.Combine(directory, "item-whitelist.json");
	List<Exception> loggedExceptions = [];
	WhitelistService service = new(whitelistPath, loggedExceptions.Add);
	File.WriteAllText(whitelistPath, """
		{
		  "entries": [
		    { "realAppID": 730, "type": "TradingCard", "classID": 1234567890, "name": "documented" }
		  ]
		}
		""");
	WhitelistEntry lowerCamelEntry = service.Load().Entries.Single();
	Check(lowerCamelEntry.RealAppID == 730 && lowerCamelEntry.ClassID == 1234567890 && lowerCamelEntry.Name == "documented",
		"Documented lower-camel-case whitelist JSON should load.");

	File.WriteAllText(whitelistPath, """
		{
		  "Entries": [
		    { "RealAppID": 753, "Type": "TradingCard", "ClassID": 9876543210, "Name": "legacy" }
		  ]
		}
		""");
	WhitelistEntry pascalCaseEntry = service.Load().Entries.Single();
	Check(pascalCaseEntry.RealAppID == 753 && pascalCaseEntry.ClassID == 9876543210 && pascalCaseEntry.Name == "legacy",
		"Existing PascalCase whitelist JSON should remain compatible.");
	service.Save(new WhitelistConfiguration { Entries = [pascalCaseEntry] });
	string savedJson = File.ReadAllText(whitelistPath);
	Check(savedJson.Contains("\"entries\"") && savedJson.Contains("\"realAppID\"") && savedJson.Contains("\"classID\"") &&
		service.Load().Entries.Single().ClassID == 9876543210,
		"Whitelist saves should use the documented format and preserve entries.");

	File.WriteAllText(whitelistPath, """{"Entries":null}""");
	Check(service.Load().Entries.Count == 0, "A null whitelist entries list should load as an empty configuration.");
	Check(Directory.GetFiles(directory, "item-whitelist.json.corrupt-*").Length == 1, "A null entries list should be backed up as corrupt.");
	Check(loggedExceptions.Count == 1 && loggedExceptions[0] is JsonException, "A null entries list should be logged as corrupt JSON.");
	File.WriteAllText(whitelistPath, """{"entries":[null]}""");
	Check(service.Load().Entries.Count == 0, "Null whitelist entries should load as an empty configuration.");
	Check(Directory.GetFiles(directory, "item-whitelist.json.corrupt-*").Length == 2, "A null list element should be backed up as corrupt.");
	Check(loggedExceptions.Count == 2 && loggedExceptions[1] is JsonException, "A null list element should be logged as invalid JSON.");

	File.WriteAllText(whitelistPath, """{"entries":[]}""");
	Check(service.Load().Entries.Count == 0, "A valid empty whitelist should remain valid.");
	service.Save(new WhitelistConfiguration {
		Entries = [new WhitelistEntry { RealAppID = 440, Type = ArchiSteamFarm.Steam.Data.EAssetType.TradingCard, ClassID = 42 }]
	});
	Check(service.RemoveByIndex(1)?.ClassID == 42 && service.Load().Entries.Count == 0,
		"Whitelist mutations should persist through the atomic write path.");

	string longPath = Path.Combine(directory, new string('w', 230));
	File.WriteAllText(longPath, "existing whitelist");
	WhitelistService failingService = new(longPath, loggedExceptions.Add);
	Expect<IOException>(() => failingService.Save(new WhitelistConfiguration()));
	Check(File.ReadAllText(longPath) == "existing whitelist", "A failed atomic write must leave the existing whitelist intact.");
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
