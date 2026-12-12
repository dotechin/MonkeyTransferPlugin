# MonkeyTransferPlugin

MonkeyTransferPlugin is an ArchiSteamFarm plugin that transfers eligible Steam Community items (app **753**, context **6**) from one ASF bot to another.

## Features

- Transfers only items the destination bot does **not** already own for cards, backgrounds, and emoticons
- Transfers booster packs without checking whether the destination bot already owns matching packs
- Filters transfers by Steam game ID and item type
- Optional `--force` or `-f` mode to transfer all eligible source items without checking destination ownership
- Supports item-type filters for:
  - `cards`
  - `backgrounds (bgs)`
  - `emoticons (ems)`
  - `boosters (bps)`
- Splits large transfers into safe batches of **256** items per trade
- Supports a manual whitelist of items that should never be considered for transfer
- Supports persistent shortcuts for ASF and plugin commands and their arguments
- Sends Steam chat messages and watches replies for keywords or recurring numeric checks
- `maxedtransfer` moves spare non-foil trading cards from maxed (level 5) badges to another bot
- Logs inventory and transfer failures through ASF logging

## Commands

All plugin commands require **Master** access.

| Area | Command | Description |
|---|---|---|
| Transfer | `mkt <bot1> <bot2> [gameID] [modes] [--force\|-f]` | Send eligible unique items from one bot to another. |
| Transfer | `maxedtransfer BotA BotB` or `maxedtransfer BotB` | Send non-foil cards from maxed badges; the one-bot form uses the bot receiving the command as the source. |
| Whitelist | `mktwladd <botname> [modes]` | Add matching tradable inventory items to the whitelist. |
| Whitelist | `mktwlist [page]` | Browse whitelist entries; also supports `select <index>` and `inventory <botname> [modes]`. |
| Whitelist | `mktwlist inventory [show\|current\|next\|prev\|apply\|cancel]` | View or manage an active IPC inventory session; `toggle <index>` changes an item's selection. |
| Whitelist | `mktwlremove <index\|classID>` | Remove an entry by its displayed index or ClassID. |
| Whitelist | `mktwlclear [--confirm]` | Clear the whitelist after confirmation. |
| Aliases | `mktaliasadd <alias> <command> [arguments]` | Create a shortcut for a supported ASF or plugin command. |
| Aliases | `mktaliaslist` | List saved shortcuts. |
| Aliases | `mktaliasremove <alias>` | Remove a shortcut. |
| Message watches | `monkeywatch <bot> <recipient-steamid64> <notify-steamid64> <minutes> <keyword,keyword> <message...>` | Send a message and watch for keyword matches. |
| Message watches | `monkeywatchrepeat <bot> <recipient-steamid64> <notify-steamid64> <interval-minutes> <timeout-minutes> <pattern> <gt\|gte\|eq\|ne\|lt\|lte> <number> <message...>` | Send a recurring message and evaluate numeric replies. |
| Message watches | `monkeywatchlist` | List active watches. |
| Message watches | `monkeywatchcancel <watch-id>` | Cancel a watch. |

Use `<command> --help` (or `-h`) for command-specific usage and a compact overview. Help flags are recognized only immediately after the command. See the documentation below for behavior, examples, and constraints.

## Documentation

- [Main commands](docs/main-commands.md)
- [Maxed transfer](docs/maxedtransfer.md)
- [Command aliases](docs/command-aliases.md)
- [Steam message watches](docs/message-watches.md)
- [Whitelist manager](docs/whitelist.md)
- [Migration from UniqueItemTransferPlugin](docs/migration.md)
- [Notes](docs/notes.md)

## Build

Requires the .NET 11 SDK. This version of the plugin is compatible with ASF 7 and is not compatible with ASF 6.

```bash
dotnet restore
dotnet build -c Release
```

Run the focused alias tests with `dotnet run --project Tests/CommandAliases.Tests.csproj -c Release`.

## License

Apache License 2.0
