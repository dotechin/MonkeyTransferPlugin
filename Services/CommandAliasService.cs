using System.Text.Json;

namespace UniqueItemTransferPlugin.Services;

internal sealed class CommandAliasService {
	private readonly string path;
	private readonly Func<string, bool> isTargetCommand;
	private readonly Func<string, bool> isReservedCommand;
	private readonly object aliasLock = new();

	internal CommandAliasService(string path, Func<string, bool> isTargetCommand, Func<string, bool> isReservedCommand) {
		this.path = path;
		this.isTargetCommand = isTargetCommand;
		this.isReservedCommand = isReservedCommand;
	}

	internal static bool IsValidName(string name) =>
		!string.IsNullOrEmpty(name) && name.All(static character => char.IsAsciiLetterOrDigit(character) || character == '_');

	internal Dictionary<string, string[]> List() {
		lock (aliasLock) {
			return Load();
		}
	}

	internal bool Add(string name, string[] command) {
		lock (aliasLock) {
			if (!IsValidName(name) || isReservedCommand(name.ToLowerInvariant()) ||
				command.Length == 0 || !isTargetCommand(command[0].ToLowerInvariant()) ||
				command.Any(static token => string.IsNullOrWhiteSpace(token))) {
				throw new ArgumentException("Invalid alias name or target command.");
			}

			Dictionary<string, string[]> aliases = Load();
			if (!aliases.TryAdd(name, command)) {
				return false;
			}

			Save(aliases);
			return true;
		}
	}

	internal bool Remove(string name) {
		lock (aliasLock) {
			Dictionary<string, string[]> aliases = Load();
			if (!aliases.Remove(name)) {
				return false;
			}

			Save(aliases);
			return true;
		}
	}

	internal string[]? Expand(string[] args) {
		lock (aliasLock) {
			Dictionary<string, string[]> aliases = Load();
			return aliases.TryGetValue(args[0], out string[]? command) ? [.. command, .. args.Skip(1)] : null;
		}
	}

	private Dictionary<string, string[]> Load() {
		if (!File.Exists(path)) {
			return new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
		}

		Dictionary<string, string[]?>? stored = JsonSerializer.Deserialize<Dictionary<string, string[]?>>(File.ReadAllText(path));
		if (stored == null) {
			throw new JsonException("Alias configuration must be a JSON object.");
		}

		Dictionary<string, string[]> aliases = new(StringComparer.OrdinalIgnoreCase);
		foreach ((string name, string[]? command) in stored) {
			if (!IsValidName(name) || isReservedCommand(name.ToLowerInvariant()) ||
				command == null || command.Length == 0 || string.IsNullOrWhiteSpace(command[0]) ||
				!isTargetCommand(command[0].ToLowerInvariant()) ||
				command.Any(static token => string.IsNullOrWhiteSpace(token)) ||
				!aliases.TryAdd(name, command)) {
				throw new JsonException($"Invalid or duplicate alias '{name}'.");
			}
		}

		return aliases;
	}

	private void Save(Dictionary<string, string[]> aliases) {
		string temporaryPath = $"{path}.{Guid.NewGuid():N}.tmp";
		try {
			File.WriteAllText(temporaryPath, JsonSerializer.Serialize(aliases, JsonPersistence.JsonOptions));
			File.Move(temporaryPath, path, overwrite: true);
		} finally {
			if (File.Exists(temporaryPath)) {
				File.Delete(temporaryPath);
			}
		}
	}
}
