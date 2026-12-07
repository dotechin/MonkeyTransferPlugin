using System.Text.Json;
using System.Text.Json.Serialization;

namespace MonkeyTransferPlugin.Services;

internal static class JsonPersistence {
	internal static readonly JsonSerializerOptions JsonOptions = new() {
		WriteIndented = true,
		Converters = { new JsonStringEnumConverter() }
	};

	internal static readonly JsonSerializerOptions WhitelistJsonOptions = new() {
		PropertyNameCaseInsensitive = true,
		PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
		WriteIndented = true,
		Converters = { new JsonStringEnumConverter() }
	};

	internal static void WriteAtomically(string path, string content) {
		string temporaryPath = $"{path}.{Guid.NewGuid():N}.tmp";
		try {
			File.WriteAllText(temporaryPath, content);
			File.Move(temporaryPath, path, overwrite: true);
		} finally {
			if (File.Exists(temporaryPath)) {
				File.Delete(temporaryPath);
			}
		}
	}

	internal static void BackupCorruptFile(string path) {
		try {
			string backupPath = $"{path}.corrupt-{DateTimeOffset.UtcNow:yyyyMMddHHmmssfff}-{Guid.NewGuid():N}";
			File.Move(path, backupPath);
		} catch (Exception backupException) {
			ArchiSteamFarm.Core.ASF.ArchiLogger.LogGenericWarningException(backupException);
		}
	}
}
