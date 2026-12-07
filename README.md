# MonkeyTransferPlugin

MonkeyTransferPlugin is an ArchiSteamFarm plugin that transfers eligible Steam Community items (app **753**, context **6**) from one ASF bot to another.

## Features

- Transfers only items the destination bot does **not** already own for cards, backgrounds, and emoticons
- Transfers booster packs without checking whether the destination bot already owns matching packs
- Optional `--force` mode to transfer all eligible source items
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
