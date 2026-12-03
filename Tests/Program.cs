using System.Text.Json;
using UniqueItemTransferPlugin.Services;

string directory = Path.Combine(Path.GetTempPath(), $"unique-alias-tests-{Guid.NewGuid():N}");
Directory.CreateDirectory(directory);
string path = Path.Combine(directory, "aliases.json");
bool IsTarget(string command) => command is "unique" or "uniqwlist";
bool IsReserved(string command) => IsTarget(command) || command == "uniqaliasadd";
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
	Check(service.Add("spaces", ["unique", "Bot Name"]), "Arguments may contain spaces.");
	Check(service.Expand(["spaces"])!.SequenceEqual(["unique", "Bot Name"]), "Arguments should be preserved as tokens.");
	File.WriteAllText(path, "{\"Bad\":[\"unique\"],\"bad\":[\"unique\"]}");
	Expect<JsonException>(() => service.List());
	Expect<JsonException>(() => service.Add("safe", ["unique"]));
	Check(File.ReadAllText(path).Contains("\"Bad\""), "Invalid configuration must not be overwritten.");
	File.WriteAllText(path, "{\"bad\":[\"uniqaliasadd\"]}");
	Expect<JsonException>(() => service.Expand(["bad"]));
	Console.WriteLine("Command alias tests passed.");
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
