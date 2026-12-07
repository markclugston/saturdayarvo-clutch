# Validation: Pin Name Key Casing

## Stored keys (T007, FR-004, SC-003)

- `nameKeyCapitals.json` was generated on Windows from the pre-change `NameKey.For` over every code point: 1,448 pairs. The pre-change browser `nameKey` matched it at every code point (0 differences).
- `Name_key_of_any_character_is_its_pinned_capital_or_itself` passes with the new `NameKey.For`, so the new key equals the pre-change Windows key for every code point. No stored key changes; no data fix needed.

## Test-first note (ENG-001)

The new tests passed before the code change on Windows, as they must: the table is this host's pre-change output. The failing case is the Linux CI runner, where the pre-change code raised U+019B and failed `Name_key_agrees_with_the_shared_samples`. The new code uses no host casing, so that difference cannot occur; it is confirmed on Linux by T011.

## Local gates (2026-12-07)

| Gate | Result |
|---|---|
| `NameKeyTests` | Pass, 20/20 |
| Server tests using the key (`AssetValidatorTests`, `CategoryNodeTests`, `CategoryNameKeyTests`, `NameKeysMigrationTests`, `CsvFileConfigurationsTests`, SQL Server fixture) | Pass, 202/202 |
| API build (warnings as errors) | Pass |
| `nameKey.test.ts` | Pass, 32/32 |
| Web tests of key callers (assets, CSV file configuration, mortgages, categories) | Pass, 1,114/1,114 |
| `npm run lint`, `npm run typecheck`, `npm run build` | Pass. The existing chunk-size warning remains (main chunk 811 KB; the table adds about 18 KB raw) |

## Security review (T009, SEC-004)

Pass, no findings (reviewed in the implementing session, not by a separate reviewer). The same rule now runs on server and browser from one table; the server still enforces it. The table is a build-time embedded resource, not input. Key length is preserved and lone surrogates are kept as they are (per-character tests). No endpoint, auth, logging or data change.

## Linux CI run (T011, SC-004)

Not done: needs 059's workflow pushed.
