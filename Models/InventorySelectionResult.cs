using ArchiSteamFarm.Steam.Data;

namespace MonkeyTransferPlugin.Models;

public sealed class InventorySelectionResult {
	public required IReadOnlyList<Asset> Items { get; init; }
	public required int WhitelistedUniqueItemCount { get; init; }
}
