# Contract: Metrics (changes to 074)

Meter `Clutch.API.Categorisation`, version raised to `1.1.0`. Changes to
`specs/074-categorisation-engine/contracts/metrics.md`; everything else there stays. Descriptions are
updated with the tags (constitution, `MetricDescriptionTests`).

| Instrument | Kind | Unit | Tags | Records |
|---|---|---|---|---|
| `clutch.categorisation.relearns` | Counter | `{relearn}` | `outcome` | Each full relearn as it ends: `completed`, `cancelled`, `failed`. |

Tag value changes:

- `trigger`: adds `relearn` (runs of a full relearn) and `age_rule` (FR-007 `Keys` items).
- `reason` (abstentions): `ambiguous_description` and `ambiguous_merchant` are replaced by
  `not_certain_description` and `not_certain_merchant`, recorded when a transaction whose key is not
  certain ends Unallocated because step 3 did not allocate it; `ml_below_threshold` stays.
- `change`: adds `confidence` for confidence-only updates (`clutch.categorisation.changes`, stage `ml`).
