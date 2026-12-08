# Main commands

Run any plugin command with `--help` or `-h` immediately after its name to see its usage and a compact command overview.

## `mkt <bot1> <bot2> [modes] [--force]`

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

See [Maxed transfer](maxedtransfer.md) for the `maxedtransfer` command.
