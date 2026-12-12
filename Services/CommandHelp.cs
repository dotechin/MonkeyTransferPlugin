namespace MonkeyTransferPlugin.Services;

internal static class CommandHelp {
	internal static bool IsHelpRequest(IReadOnlyList<string> args) =>
		(args.Count == 2) &&
		(args[1].Equals("--help", StringComparison.OrdinalIgnoreCase) || args[1].Equals("-h", StringComparison.OrdinalIgnoreCase));

	internal static string BuildMessage(string command) {
		string details = command.ToLowerInvariant() switch {
			"mkt" => """
				Usage: mkt <bot1> <bot2> [gameID] [modes] [--force|-f]
				Send unique items between connected ASF bots. Modes: all (default), cards, bgs, ems, boosters (bps).
				gameID filters items by their Steam game ID; modes can be combined with commas.
				--force or -f skips the destination ownership check. Booster packs always skip it and the whitelist.
				""",
			"maxedtransfer" => """
				Usage: maxedtransfer BotA BotB or maxedtransfer BotB
				Send non-foil cards from level 5 badges to another ASF bot, up to 256 per offer. BotA defaults to the bot receiving the command.
				""",
			"mktwladd" => """
				Usage: mktwladd <botname> [modes]
				Add matching tradable inventory items to the whitelist. Modes: all (default), cards, bgs, ems, boosters (bps).
				""",
			"mktwlist" => """
				Usage: mktwlist [page]
				mktwlist select <index> | inventory <botname> [modes]
				Inventory session: mktwlist inventory [show|current|next|prev|toggle <index>|apply|cancel]
				Interactive browsing in the console; paging and inventory sessions in IPC/chat. Sessions expire after 5 minutes of inactivity.
				""",
			"mktwlremove" => """
				Usage: mktwlremove <index|classID>
				Remove an entry by its displayed 1-based index, or all entries matching a ClassID.
				""",
			"mktwlclear" => """
				Usage: mktwlclear [--confirm]
				Show the entry count, or permanently clear the whitelist with --confirm.
				""",
			"mktaliasadd" => """
				Usage: mktaliasadd <alias> <command> [arguments]
				Create a shortcut for a supported ASF or plugin command. Invocation arguments are appended.
				""",
			"mktaliaslist" => """
				Usage: mktaliaslist
				List saved command aliases.
				""",
			"mktaliasremove" => """
				Usage: mktaliasremove <alias>
				Remove a saved command alias.
				""",
			"monkeywatch" => """
				Usage: monkeywatch <bot> <recipient-steamid64> <notify-steamid64> <minutes> <keyword,keyword> <message...>
				Send a message and watch for keyword matches in private replies.
				""",
			"monkeywatchrepeat" => """
				Usage: monkeywatchrepeat <bot> <recipient-steamid64> <notify-steamid64> <interval-minutes> <timeout-minutes> <pattern> <gt|gte|eq|ne|lt|lte> <number> <message...>
				Send recurring messages and compare a named count capture in matching replies.
				""",
			"monkeywatchlist" => """
				Usage: monkeywatchlist
				List active message watches.
				""",
			"monkeywatchcancel" => """
				Usage: monkeywatchcancel <watch-id>
				Cancel an active message watch.
				""",
			_ => throw new ArgumentOutOfRangeException(nameof(command), command, "Unknown plugin command.")
		};

		return details + """


			Commands (Master access):
			mkt | Transfer unique items
			maxedtransfer | Transfer maxed-badge cards
			mktwladd | Add whitelist items
			mktwlist | Browse/manage whitelist
			mktwlremove | Remove whitelist items
			mktwlclear | Clear whitelist
			mktaliasadd | Create alias
			mktaliaslist | List aliases
			mktaliasremove | Remove alias
			monkeywatch | Watch replies
			monkeywatchrepeat | Watch numeric replies
			monkeywatchlist | List watches
			monkeywatchcancel | Cancel watch

			Use <command> --help for details.
			""";
	}
}
