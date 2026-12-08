# Maxed transfer

## `maxedtransfer BotA BotB` or `maxedtransfer BotB`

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
