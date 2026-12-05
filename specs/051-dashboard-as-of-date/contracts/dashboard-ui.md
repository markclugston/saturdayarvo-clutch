# UI Contract: Dashboard Card Headings (051)

Per currency, in order (unchanged): Net Position, Cash at Bank, Cash at Bank Delta.

| Card | Title (one currency) | Title (several) | Subtitle (when the card has data) |
|------|----------------------|-----------------|-----------------------------------|
| Net Position | `Net Position` | `Net Position (CODE)` | `As of <d MMM yyyy>` from `latest.month` |
| Cash at Bank | `Cash at Bank` | `Cash at Bank (CODE)` | `As of <d MMM yyyy>` from the chart's last month |
| Cash at Bank Delta | `Cash at Bank Delta` | `Cash at Bank Delta (CODE)` | as Cash at Bank |

- Title: `h2` (`CardTitle`). Subtitle: `p` (`CardDescription`), directly after the title, `text-sm text-fg-secondary`, no gap between them.
- `<d MMM yyyy>`: last day of the month, no leading zero, English short month (`2026-11` → `30 Nov 2026`, `2024-02` → `29 Feb 2024`).
- No data (empty state): no subtitle.
