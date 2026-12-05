# Contract: Import Mapping Panel (Date and Number Format)

Component: `ImportMappingForm.tsx`, fed by `ImportPage.tsx`. States per `data-model.md`.

The file's rows are parsed once when a file is chosen (`parseCsv.ts`); detection reruns on the date column change (dates) and on amount mapping, amount column or balance column change (numbers).

## Date Format (replaces the select of 7 options)

| State | Rendered |
|---|---|
| None (no file rows or empty column) | Read-only field `Date Format`, value `Not Determined Yet`; required error `Select a date format.` on submit as today |
| Determined | Read-only field `Date Format`, value e.g. `Day-Month-Year (DD-MMM-YY)`, description `Determined from the file.` |
| Ambiguous | Select `Date Format`, placeholder `Choose the date format`, one option per offered format: `<label> — <value> reads <d MMMM yyyy>`, e.g. `Day/Month/Year (DD/MM/YYYY) — 03/04/2026 reads 3 April 2026`; description `These dates can be read more than one way.` |
| Unreadable | Field error on the date column: `The dates in this column could not be read. Row <n> fits no date format.` |
| Saved, column unchanged | As Determined, with the stored value (legacy values shown with their own label) |

Never lists all supported formats (FR-007).

## Number Format (the select is removed)

Nothing is shown for the number format.

| State | Panel |
|---|---|
| Determined or none | Nothing |
| Unreadable | Field error on the first failing amount or balance column: `The amounts in this column could not be read. Row <n> fits no number format.`; the review cannot be created |

## Accessibility and style

- Read-only values use the existing `FloatingField` read-only pattern; error and description linked by `aria-describedby`; detection result changes announced through the existing field error/description behaviour.
- Title Case for labels and placeholders; sentence text for descriptions and errors.
