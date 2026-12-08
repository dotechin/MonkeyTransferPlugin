# Whitelist Manager

The whitelist protects matching non-booster items from transfer, even if they match transfer filters. Items listed in `item-whitelist.json` are skipped before transfer batches are built. Booster packs are not filtered by the whitelist.

All whitelist commands require **Master** access. Use `--help` or `-h` immediately after a command to see its usage and a compact command overview.

## Command reference

### `mktwladd <botname> [modes]`

Scans a bot's inventory and bulk-adds all matching tradable items to the whitelist, skipping duplicates. Reports added/skipped counts.

```text
mktwladd MAIN
mktwladd MAIN cards,bgs
```

### `mktwlist` — list and manage whitelist entries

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

### `mktwlremove <index|classID>`

Remove a whitelist entry by **1-based index** (as shown in `mktwlist`) or by full **64-bit ClassID** (removes all matching entries).

```text
mktwlremove 3
mktwlremove 1234567890
```

### `mktwlclear [--confirm]`

Without `--confirm`: shows the current entry count and asks you to re-run with `--confirm`.

With `--confirm`: permanently removes all whitelist entries.

## Whitelist file format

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
