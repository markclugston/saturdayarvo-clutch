# Contract: Metrics

Meter `Clutch.API.Categorisation`, version `1.0.0`, listed in `TelemetryMeters.Names`. Every instrument has
a plain-English description (constitution, `MetricDescriptionTests`). No tag carries a user, transaction or
other unbounded value (FR-087).

| Instrument | Kind | Unit | Tags | Records |
|---|---|---|---|---|
| `clutch.categorisation.runs.started` | Counter | `{run}` | `trigger` | Each run as it starts (FR-084). |
| `clutch.categorisation.runs.failed` | Counter | `{run}` | `trigger` | Each run that ends with an exception, once (FR-085). |
| `clutch.categorisation.runs.duration` | Histogram | `s` | `trigger`, `furthest_stage`, `outcome` | Start to finish of every run (FR-086); its count by `outcome` gives stopped runs (FR-085). |
| `clutch.categorisation.changes` | Counter | `{transaction}` | `stage`, `change` | Automatic changes (FR-082). |
| `clutch.categorisation.corrections` | Counter | `{transaction}` | `stage` | User changes to automatic categorisations (FR-044). |
| `clutch.categorisation.abstentions` | Counter | `{transaction}` | `reason` | Transactions left Unallocated with evidence present. |
| `clutch.categorisation.training.duration` | Histogram | `s` | `outcome` | ML training runs, calibration included. |
| `clutch.categorisation.batches.failed` | Counter | `{batch}` | `outcome` | Failed batch attempts (FR-064). |
| `clutch.categorisation.event_streams` | UpDownCounter | `{stream}` | — | Budget event streams open on this instance. |
| `clutch.categorisation.revision_poll.duration` | Histogram | `s` | — | Time of each instance-wide revision read for open streams (research R5). |
| `clutch.categorisation.pending_users` | ObservableGauge | `{user}` | — | Users with pending work at this instance's last poll. |

Tag values:

- `trigger`: `manual`, `import`, `delete`, `ml`, `overdue_ml`, `retry`, `resume`, `rules`, `release`.
- `furthest_stage`: `none`, `stage_1`, `stages_1_2`, `stages_1_3` (last stage that evaluated a transaction).
- `outcome` (runs): `succeeded`, `failed`, `stopped`. (training): `usable`, `unusable`, `failed`.
  (batches): `retried`, `skipped`.
- `stage`: `exact`, `merchant`, `ml`. `change`: `applied`, `changed`, `unallocated`.
- `reason`: `ambiguous_description`, `ambiguous_merchant`, `ml_below_threshold`.
