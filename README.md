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

### Command aliases

Create, list, and remove aliases with **Master** access:

| Command | Description |
|---|---|
| `mktaliasadd <alias> <command> [arguments]` | Save an ASF or plugin command with optional arguments. |
| `mktaliaslist` | List saved aliases. |
| `mktaliasremove <alias>` | Remove an alias. |

```text
mktaliasadd deposit mkt MAIN DEPOSIT cards
deposit --force
mktaliasadd check status MAIN
check
mktaliaslist
mktaliasremove deposit
```

`deposit --force` runs `mkt MAIN DEPOSIT cards --force`; `check` runs ASF's `status MAIN`. Arguments supplied when invoking an alias are appended to its saved arguments, not substituted for them. Aliases can target ASF 7.0.0.11 built-in commands or this plugin's transfer, whitelist and message-watch commands, but not other plugins, another alias, or an alias-management command. Target commands retain their normal access checks and caller identity.

Names are case-insensitive and may contain only ASCII letters, digits, and underscores. ASF and plugin command names are reserved; avoid names used by other plugins, which may handle a command before this plugin sees it. Existing aliases that conflict with ASF commands can still be listed and removed, but ASF may handle those names before this plugin sees them. Existing aliases must be removed before replacing them. ASF commands are parsed by ASF, so their arguments follow ASF's whitespace parsing rules.

Aliases are stored in `command-aliases.json` next to the plugin DLL and persist across restarts. If the file is invalid or unreadable, alias management reports an error and alias lookup logs a warning; correct the file rather than overwriting it.

### Steam message watches

These commands require **Master** access:

```text
monkeywatch <bot> <recipient-steamid64> <notify-steamid64> <minutes> <keyword,keyword> <message...>
monkeywatchrepeat <bot> <recipient-steamid64> <notify-steamid64> <interval-minutes> <timeout-minutes> <pattern> <gt|gte|eq|ne|lt|lte> <number> <message...>
monkeywatchlist
monkeywatchcancel <watch-id>
```

For example, `monkeywatch MAIN 76561198000000001 76561198000000002 60 yes,accepted Hello, are you available?` sends the message from `MAIN` to the first Steam ID and watches that user's private replies for 60 minutes. The first reply containing any keyword (case-insensitive substring match) is logged and forwarded to the second Steam ID. List active watches to find the ID needed to cancel one. Specify a timeout from 1 to 525600 minutes and comma-separated single-token keywords.

Messages sent by watches are plain chat messages: ASF's `SteamMessagePrefix` (`/me ` by default) is not added, so other bots receive the command exactly as written. Messages are limited to 1900 bytes and are not split.

Watches are stored in `message-watches.json` next to the plugin DLL. One-time watches survive restarts until matched, cancelled, or expired. Only one active watch per bot and recipient is allowed. Messages received while ASF is offline cannot be guaranteed; group messages and outgoing echoes do not trigger watches. Older messages are ignored when Steam supplies a timestamp. Steam's friendship, account and messaging restrictions apply. A failed notification is logged, but is not retried; a one-time watch ends on the first match. A partially sent message can still reach the recipient if Steam fails during sending. If ASF stops during sending, the persisted watch may remain even if the message was not delivered. Protect the watch file and ASF logs, as they contain Steam IDs, keywords and potentially message content.

#### Recurring numeric watches

`monkeywatchrepeat` sends the message immediately and repeats it at the specified interval until cancelled. For example:

```text
monkeywatchrepeat MAIN 76561198000000001 76561198000000002 60 5 (?<count>[0-9][0-9,]*)\s+you\sdon't\sown\. gt 0 !checkemoticons
```

Replace the first Steam ID with the other bot's ID and the second with your own. Every 60 minutes, `MAIN` sends `!checkemoticons` and waits up to 5 minutes for a reply containing a number followed by `you don't own.`. It forwards the reply to you only if that number is greater than zero. This selects the missing-item count, not the total inventory count. It does not purchase or transfer items.

The pattern is a case-insensitive .NET regular expression in a single argument; use `\s` instead of literal spaces. It must include a named `(?<count>...)` capture containing the number to compare. Captured numbers use invariant formatting (for example `1234`, `1,234`, or `12.5`). The operators are `gt` (greater than), `gte`, `eq`, `ne`, `lt`, and `lte`; the threshold uses a decimal point and no thousands separator.

Intervals and timeouts are in minutes, from 1 to 525600; the timeout cannot exceed the interval. Each check evaluates the first reply matching the pattern, even if its number does not meet the comparison. Unrelated replies do not end the check. Schedules survive restarts and are listed and cancelled with `monkeywatchlist` and `monkeywatchcancel`. The scheduler runs approximately every 15 seconds; it does not replay checks missed while ASF was offline. A pending check survives a restart until its timeout. Failed sends and timeouts are logged, and the next check runs at the next interval; if the sending bot is offline, the check is retried in one minute instead. Notifications are not retried.

Only one one-time or recurring watch is allowed per sending bot and recipient. Cancelling removes the watch but cannot recall a message whose send is already in progress; wait for that send to finish before creating another watch for the same bot and recipient. Steam messages have no request identifier: a matching reply from the same recipient during the reply window can satisfy the check even if it was not caused by the command. Delayed or split replies may therefore be missed or attributed to a later check. Choose a distinctive pattern and suitable timeout.

### Migrating from UniqueItemTransferPlugin

Stop ASF, remove the old `UniqueItemTransferPlugin.dll` and its `.deps.json` from the plugin directory, and install `MonkeyTransferPlugin.dll` and its `.deps.json` there. Do not load both versions. Keep `item-whitelist.json` and `command-aliases.json` in that same directory to retain existing data, then restart ASF. Back up these files before moving them to a different directory.

The `unique` command is now `mkt`; `uniqwladd`, `uniqwlist`, `uniqwlremove`, and `uniqwlclear` become `mktwladd`, `mktwlist`, `mktwlremove`, and `mktwlclear`. Alias-management commands similarly use `mktalias` instead of `uniqalias`. The old commands are no longer supported directly. Existing saved aliases targeting the renamed transfer and whitelist commands are translated when loaded and saved in the new form the next time aliases are changed. An existing alias whose name matches a new command is shadowed by that command; list and remove it with the alias manager. `maxedtransfer` is unchanged.

### `mkt <bot1> <bot2> [modes] [--force]`

Immediately sends trade offers for unique items from `<bot1>` to `<bot2>`, ready for Steam Guard mobile approval when required.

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

The whitelist protects matching non-booster items from transfer, even if they match transfer filters. Items listed in `item-whitelist.json` are skipped before transfer batches are built. Booster packs are not filtered by the whitelist.

## Whitelist Manager

All whitelist commands require **Master** access. Use `--help` or `-h` with any command to print the full command list.

### Command reference

#### `mktwladd <botname> [modes]`

Scans a bot's inventory and bulk-adds all matching tradable items to the whitelist, skipping duplicates. Reports added/skipped counts.

```text
mktwladd MAIN
mktwladd MAIN cards,bgs
```

---

#### `mktwlist` — list and manage whitelist entries

Behavior depends on context and arguments:

| Arguments | Context | Behavior |
|---|---|---|
| *(none)* | ASF console (interactive) | Full-screen interactive browser. `↑`/`↓` moves cursor; `Space` selects/deselects; `Enter`/`D`/`Delete` removes selected entries after Y/N prompt; `Esc`/`Q` quits. |
| *(none)* | IPC / Steam chat | Auto-advance paging: each call advances to the next page, wrapping to page 1 after the last. |
| `<page>` | Any | Jump to the specified page number (clamped to last page). |
| `select <index>` | Any | Show full details for the whitelist entry at `<index>`. |
| `inventory <botname> [modes]` | ASF console (interactive) | Interactive inventory-backed checklist. `[x]` = whitelisted; `[ ]` = not whitelisted. `Enter` immediately adds/removes the focused item; `Esc` exits. |
| `inventory <botname> [modes]` | IPC / Steam chat | Starts a per-caller stateful session (5 min inactivity timeout). Replaces any prior session for that caller. Use the session sub-commands below to navigate and commit changes. |
| `inventory show` (or `current`) | IPC (active session) | Re-display the current page of the active inventory session. |
| `inventory next` | IPC (active session) | Advance to the next page. |
| `inventory prev` | IPC (active session) | Go back to the previous page. |
| `inventory toggle <index>` | IPC (active session) | Toggle the whitelist state for the item at `<index>` (global 1-based index shown in session pages). Re-displays the current page. |
| `inventory apply` | IPC (active session) | Write the current selection to `item-whitelist.json`. Reports added/removed counts and re-displays the page. Session remains active for further edits. |
| `inventory cancel` | IPC (active session) | Discard the active session without making any changes. |

#### IPC inventory session workflow

```text
# 1. Start a session — loads inventory, pre-selects items already on the whitelist
mktwlist inventory MAIN cards

# Output: session started, first page shown
# Inventory whitelist sync (MAIN | modes: cards) — page 1/3 — 2 changed
#   [1] [x]* Portal 2 Card    | appid=620  | type=TradingCard | classid=111
#   [2] [ ]  CS2 Card         | appid=730  | type=TradingCard | classid=222
#   ...
# Legend: [x]=will be whitelisted  [ ]=will be removed  *=changed
# Commands: mktwlist inventory show | next | prev | toggle <index> | apply | cancel

# 2. Navigate pages
mktwlist inventory next
mktwlist inventory prev

# 3. Toggle individual items on/off (use the index shown on the left)
mktwlist inventory toggle 2

# 4. Commit changes — writes to item-whitelist.json; session stays open
mktwlist inventory apply

# 5. Or discard all pending changes
mktwlist inventory cancel
```

IPC/headless inventory sessions expire automatically after **5 minutes of inactivity**.

---

#### `mktwlremove <index|classID>`

Remove a whitelist entry by **1-based index** (as shown in `mktwlist`) or by full **64-bit ClassID** (removes all matching entries).

```text
mktwlremove 3
mktwlremove 1234567890
```

---

#### `mktwlclear [--confirm]`

Without `--confirm`: shows the current entry count and asks you to re-run with `--confirm`.  
With `--confirm`: permanently removes all whitelist entries.

---

### Whitelist file format

Entries are stored in `item-whitelist.json` next to the plugin DLL. Each entry matches on `realAppID`, `type`, and `classID`.

```json
{
  "entries": [
    {
      "realAppID": 730,
      "type": "TradingCard",
      "classID": 1234567890,
      "name": "Optional note for humans"
    }
  ]
}
```

When whitelist entries are matched during a transfer, the output includes the number of unique transfer candidates skipped.



## Build

Requires the .NET 11 SDK. This version of the plugin is compatible with ASF 7 and is not compatible with ASF 6.

```bash
dotnet restore
dotnet build -c Release
```

Run the focused alias tests with `dotnet run --project Tests/CommandAliases.Tests.csproj -c Release`.

## Notes

- Both bots must be connected and logged on
- Only tradable items are considered
- Duplicate detection is based on app, type, and class ID
- Whitelist exclusions use the same app, type, and class ID matching as duplicate detection
- Trade offers are sent from the source bot to the destination bot using ASF inventory APIs
- The bundled ASF reference assemblies are from ASF 7.0.0.11, and the plugin targets `net11.0`
- If `item-whitelist.json` is invalid JSON, the plugin keeps a `.corrupt-*` backup and starts with an empty in-memory state

## TODO

- Inventory variant to make an easier and faster trade-matching between accounts

## License

Apache License 2.0
