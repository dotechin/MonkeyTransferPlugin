using System.Runtime.CompilerServices;
using ArchiSteamFarm.Steam;
using SteamKit2;

namespace MonkeyTransferPlugin.Services;

// Exposes the bot's SteamClient, which ASF keeps private, so messages can be sent without ASF's message prefix.
internal sealed class RawMessageHandler : ClientMsgHandler {
	private static readonly ConditionalWeakTable<Bot, RawMessageHandler> Handlers = [];

	internal static RawMessageHandler Create(Bot bot) {
		RawMessageHandler handler = new();
		Handlers.AddOrUpdate(bot, handler);
		return handler;
	}

	internal static SteamClient? GetClient(Bot bot) => Handlers.TryGetValue(bot, out RawMessageHandler? handler) ? handler.Client : null;

	public override void HandleMsg(IPacketMsg packetMsg) { }
}
