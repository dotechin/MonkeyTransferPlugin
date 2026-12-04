using ArchiSteamFarm.Steam.Data;

namespace MonkeyItemTransferPlugin.Models;

public sealed class InventorySelectionResult {
	public required IReadOnlyList<Asset> Items { get; init; }
	public required int WhitelistedUniqueItemCount { get; init; }
}
