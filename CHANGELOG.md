# Changelog

All notable changes to MonkeyTransferPlugin will be documented here.

## Unreleased

### Added
- Added Master-only Steam message watches with keyword matching, persistent timeouts, cancellation, console logging and Steam notifications.
- Added an optional Steam game ID filter to `mkt` and the `-f` shortcut for `--force`.

### Changed
- Renamed the repository and plugin identity from UniqueItemTransferPlugin to MonkeyTransferPlugin. Replace the old DLL when upgrading; existing whitelist and alias files remain compatible.
- Replaced `unique` with `mkt` and the `uniq` command prefix with `mkt`. Existing saved aliases to renamed transfer and whitelist commands are translated on load; old command names no longer work directly.

## [3.1.0] — 2026-12-03

### Added
- Added Master-only `uniqaliasadd`, `uniqaliaslist`, and `uniqaliasremove` commands for persistent shortcuts to plugin and ASF built-in commands.
- Saved and invocation-time arguments are combined when an alias runs; target commands retain their normal access checks.
- Aliases persist in `command-aliases.json` next to the plugin DLL. Alias chains and targets from other plugins are not supported.

## [2.0.0] — 2026-12-03

### Breaking changes
- Updated the plugin for ASF 7. This version is not compatible with ASF 6.
- The plugin now requires .NET 11.

### Changed
- Updated the bundled ASF reference assemblies to ASF 7.0.0.11.
- Updated the plugin command and access APIs for ASF 7.

## [1.4.0] — 2026-10-23

### Added
- Added `maxedtransfer [BotA] BotB` to send non-foil trading cards from level 5 badges to another ASF bot in one trade offer.

## [1.3.0] — 2026-10-16

### Added
- Added booster-pack transfers via `boosters` and `bps` modes; booster packs are included in `all`.

### Changed
- Booster packs transfer without checking destination ownership and are not filtered by the whitelist.

## [1.2.10] — 2026-09-11

### Changed
- Restored `--force` support for `unique`; accepted syntax is `unique <bot1> <bot2> [modes] [--force]`.
- `--force` transfers all eligible source items without checking destination ownership.

## [1.2.9] — 2026-09-11

### Changed
- Removed `--force` from the `unique` command; supported syntax is now `unique <bot1> <bot2> [modes]`.
- `unique` now always transfers only items the destination bot does not already own.

## [1.2.8] — 2026-09-04

### Changed
- `unique` now sends trade offers immediately; `--dryrun`, `--confirm`, and `uniqconfirm` have been removed.
- Shortened item modes from `backgrounds` and `emoticons` to `bgs` and `ems`.
- Removed `uniqhistory` and transfer-history persistence.

## [1.2.7] — 2026-09-01

### Changed
- Simplified interactive `uniqwlist inventory` controls: `Enter` immediately adds or removes the focused item, and `Esc` exits.

## [1.2.6] — 2026-08-25

### Changed
- Expanded in-code `--help` output with full per-context sub-command descriptions for all whitelist manager commands.
- Overhauled README Whitelist Manager section: added comprehensive command reference table (console vs IPC context), step-by-step IPC inventory session workflow, and complete `[x]`/`[ ]`/`*` legend.
- Documented the standalone-repository assessment for the whitelist manager.

## [1.2.5] — 2026-08-24

### Added
- Added `uniqwlist inventory <botname> [modes]` interactive mode to scan Steam inventory entries and toggle whitelist inclusion with `Space`.

### Changed
- `uniqwlist` can now apply inventory-driven whitelist sync updates (add/remove) to `item-whitelist.json` after `Y/N` confirmation.
- Updated help text and README whitelist documentation for inventory-backed toggle/sync workflow.

## [1.2.4] — 2026-08-23

### Changed
- Refined whitelist-manager UX around `uniqwlist`, including clearer paging continuation messages and help text.
- Added checkbox-style interactive `uniqwlist` selection with `Space` to toggle entries before the existing `Y/N` removal confirmation.
- Standardized whitelist command response wording for `uniqwladd`, `uniqwlremove`, and `uniqwlclear`.
- Updated README whitelist documentation with explicit paging and quick-browse behavior.

## [1.2.3] — 2026-08-22

### Added
- `unique <bot1> <bot2>` command: transfers only items the destination bot does not already own
- `--force` mode to transfer all eligible source items regardless of destination ownership
- Item-type filters: `cards`, `backgrounds`, `emoticons` (defaults to all)
- `--dryrun` flag to preview transfer batches without sending trade offers
- Confirmation workflow: without `--confirm`, a pending transfer ID is returned and must be confirmed with `uniqconfirm <transferId>` within 5 minutes
- `uniqconfirm <transferId>` command to confirm a pending transfer
- `uniqhistory` command to view the latest completed, failed, and dry-run transfer records (capped at 100 entries, stored in `transfer-history.json`)
- Safe batching: large transfers are split into batches of 256 items per trade offer
- Whitelist support via `item-whitelist.json` — items listed there are skipped before transfer batches are built
- `uniqwladd <botname> [modes]` — scans a bot's inventory and adds all matching items to the whitelist
- `uniqwlremove <index|classid>` — removes a whitelist entry by 1-based index or ClassID
- `uniqwlist [page]` — lists current whitelist entries with index, name, RealAppID, type, and ClassID
- `uniqwlclear` — clears the entire whitelist with a confirmation step
- Corrupt-file resilience: if `transfer-history.json` or `item-whitelist.json` is invalid JSON, the plugin keeps a `.corrupt-*` backup and starts with an empty in-memory state
- All commands support `--help` to print descriptions
- Targets ASF 6.3.8.4 / .NET 10
