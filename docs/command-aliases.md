# Command aliases

Create, list, and remove aliases with **Master** access:

| Command | Description |
|---|---|
| `mktaliasadd <alias> <command> [arguments]` | Save an ASF or plugin command with optional arguments. |
| `mktaliaslist` | List saved aliases. |
| `mktaliasremove <alias>` | Remove an alias. |

```text
mktaliasadd deposit mkt MAIN DEPOSIT cards
deposit --force
deposit -f
mktaliasadd check status MAIN
check
mktaliaslist
mktaliasremove deposit
```

`deposit --force` runs `mkt MAIN DEPOSIT cards --force`; `deposit -f` runs the same transfer using the short force flag. `check` runs ASF's `status MAIN`. Arguments supplied when invoking an alias are appended to its saved arguments, not substituted for them. Aliases can target ASF 7.0.0.11 built-in commands or this plugin's transfer, whitelist and message-watch commands, but not other plugins, another alias, or an alias-management command. Target commands retain their normal access checks and caller identity.

Names are case-insensitive and may contain only ASCII letters, digits, and underscores. ASF and plugin command names are reserved; avoid names used by other plugins, which may handle a command before this plugin sees it. Existing aliases that conflict with ASF commands can still be listed and removed, but ASF may handle those names before this plugin sees them. Existing aliases must be removed before replacing them. ASF commands are parsed by ASF, so their arguments follow ASF's whitespace parsing rules.

Aliases are stored in `command-aliases.json` next to the plugin DLL and persist across restarts. If the file is invalid or unreadable, alias management reports an error and alias lookup logs a warning; correct the file rather than overwriting it.
