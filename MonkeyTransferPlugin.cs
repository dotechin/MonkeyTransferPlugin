using System.ComponentModel;
using System.Composition;
using System.Text.Json.Serialization;
using ArchiSteamFarm.Core;
using ArchiSteamFarm.Plugins.Interfaces;
using ArchiSteamFarm.Steam;
using MonkeyTransferPlugin.Services;
using SteamKit2;
using SteamKit2.Internal;

namespace MonkeyTransferPlugin;

[Export(typeof(IPlugin))]
public sealed class MonkeyTransferPlugin : IPlugin, IBotCommand, IBotSteamClient {
	[JsonInclude]
	public string Name => nameof(MonkeyTransferPlugin);

	[JsonInclude]
	public Version Version => typeof(MonkeyTransferPlugin).Assembly.GetName().Version ?? new Version(0, 0, 0, 9);

	public Task OnLoaded(CancellationToken cancellationToken = default) {
		ASF.ArchiLogger.LogGenericInfo($"{nameof(MonkeyTransferPlugin)} v{Version} loaded.");
		TransferService.Instance.StartWatchScheduler();

		return Task.CompletedTask;
	}

	public Task<string?> OnBotCommand(Bot bot, EBotUserAccess access, string message, string[] args, ulong steamID = 0, CancellationToken cancellationToken = default) {
		ArgumentNullException.ThrowIfNull(bot);

		if (!Enum.IsDefined(access)) {
			throw new InvalidEnumArgumentException(nameof(access), (int) access, typeof(EBotUserAccess));
		}

		return TransferService.Instance.OnBotCommandAsync(bot, access, args, steamID, cancellationToken);
	}

	public Task<IReadOnlyCollection<ClientMsgHandler>?> OnBotSteamHandlersInit(Bot bot, CancellationToken cancellationToken = default) =>
		Task.FromResult<IReadOnlyCollection<ClientMsgHandler>?>([RawMessageHandler.Create(bot)]);

	public Task OnBotSteamCallbacksInit(Bot bot, CallbackManager callbackManager, CancellationToken cancellationToken = default) {
		callbackManager.SubscribeServiceNotification<FriendMessagesClient, CFriendMessages_IncomingMessage_Notification>(notification => {
			if (notification.Body.local_echo || (EChatEntryType) notification.Body.chat_entry_type != EChatEntryType.ChatMsg ||
				notification.Body.steamid_friend == 0) {
				return;
			}

			string message = !string.IsNullOrEmpty(notification.Body.message_no_bbcode)
				? notification.Body.message_no_bbcode
				: notification.Body.message;
			if (!string.IsNullOrEmpty(message)) {
				_ = TransferService.Instance.HandleWatchedMessageAsync(bot, notification.Body.steamid_friend, message, notification.Body.rtime32_server_timestamp);
			}
		});
		return Task.CompletedTask;
	}
}
