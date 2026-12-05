# UI Contract: Assets List Name Column

- Name column: as wide as the longest name needs and no wider. It stops growing only when the description is down to its minimum width.
- Name: one line, ellipsis when it does not fit, full text in `title`; at least 14rem (today's cap) is available to a name that long.
- System "System" label: beside the name, never shrinks or wraps.
- Description column: takes the spare width, never less than 12rem; description text keeps today's cap (18rem).
- Valuation and actions columns: keep about the width they had (at least 18% and 9% of the list), so spare width does not leave them squeezed (user direction, 2026-12-06).
- Totals footer: unchanged.
- Narrow windows: the card scrolls sideways as today.
