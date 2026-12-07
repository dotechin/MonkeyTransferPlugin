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

## Commands

Run any plugin command with `--help` to print the full command list with short descriptions.

### `mkt <bot1> <bot2> [modes] [--force]`

Immediately sends trade offers for unique items from `<bot1>` to `<bot2>`, ready for Steam Guard mobile approval when required.
Both bots must be connected and logged on; only tradable items are considered.

Examples:

```text
mkt MAIN DEPOSIT
mkt MAIN DEPOSIT cards,bgs
mkt MAIN DEPOSIT ems
mkt MAIN DEPOSIT boosters
mkt MAIN DEPOSIT bps
mkt MAIN DEPOSIT --force
```

Behavior:

- No mode list means `all` (cards, backgrounds, emoticons, and booster packs)
- `bgs` filters profile backgrounds, `ems` filters emoticons, and `boosters`/`bps` filters booster packs
- Trade offers are sent immediately; approve them in Steam Guard when ASF reports mobile approval is required
- `--force` transfers all eligible source items (still honoring mode filters and whitelist), without checking whether the destination already owns matching items
- Booster packs are transferred without destination ownership checks, including when selected with `all` or another mode; booster packs are not filtered by the whitelist

### `maxedtransfer [BotA] [BotB]`

Sends spare trading cards from badges that are already maxed (level 5) from `BotA` to `BotB` in a single trade offer. If `BotA` is omitted, the bot that received the command is used.

Examples:

```text
maxedtransfer DEPOSIT
maxedtransfer MAIN DEPOSIT
```

Behavior:

- Requires **Master** access
- Only non-foil trading cards are considered; **foil cards are always skipped**
- Only cards whose non-foil badge is at **level 5** are sent; cards from sets that are not maxed stay in the inventory
- Badge levels are read from Steam for `BotA`
- **Botnet only:** both `BotA` and `BotB` must be bots registered in your ASF instance, must be different, and must be connected; arbitrary SteamIDs and external accounts are rejected
- All matching cards are sent in one trade offer (up to 256 cards); if more match, run the command again to send the rest
- If the offer needs mobile confirmation and `BotA` has a MobileAuthenticator, it is confirmed automatically; otherwise approve it manually
- If there are no matching cards, a message is returned and nothing is sent
- Steam rate limits and trade holds apply; failures are reported in the response and nothing is retried automatically

### Whitelist

The whitelist protects matching non-booster items from transfer, even if they match transfer filters. Booster packs are not filtered by the whitelist.

## Documentation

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
