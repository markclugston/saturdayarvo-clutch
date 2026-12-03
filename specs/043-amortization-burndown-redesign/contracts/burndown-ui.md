# UI Contract: Burndown View

Behaviour is in [spec.md](spec.md); values in [data-model.md](data-model.md). This file fixes the component shapes, accessible names and test hooks.

## Components

| Component | Props | Notes |
|-----------|-------|-------|
| `LoanPayoffTimeline` | existing + `currentRate?: string` | Rate string from `currentInterestRate` (`loanDraft.ts`); calls `useActualBalances` once and passes the result down. |
| `PayoffBoxes` | `summary: PayoffSummary \| null`, `terms: ForecastTerms \| null`, `currencyCode?: string` | `terms` (`forecastBalances.ts`) is the forecast's first-period rate and its repayment; the card passes null when paid off. A value without its input is a dash. |
| `BurnDownChart` | existing + `summary`, `currentRate`, `balances: ActualBalances` | Replaces its own balances query. |
| `PayoffTimeline` | `summary: PayoffSummary \| null`, `disbursalDate?: string` | One time scale from the Disbursal Date to the later of the two payoff dates. |

## Structure And Accessible Names

```text
section  aria-labelledby → h2 "Amortization Schedule"
  p      "Your Mortgage Balance Over Time"
  dl     (one per box)  dt label / dd value + secondary line
         "Forecast Payoff"            "Aug 2032"   "N years earlier" | "-"
         "Estimated Interest Saved"   "$123,456"   "vs. Bank Schedule"   | "-"
         "Forecast Assumptions"       "6.10% p.a." "$2,500.00 Repayment" | "-" for each
         each dd value and secondary line left aligned, tabular-nums (displayed values, WEB-001)
  group  "Burndown Values" > svg role=img (text alternative adds payoff dates and savings, FR-013)
  figure aria-label "Payoff Timeline"
         row "Bank Schedule"  end label month-year
         row "Your Forecast"  end label month-year | "-"
                              second dd "N years earlier" | "-", beside the date, else below it
```

Labels and headings are Title Case (FR-012); value lines ("N years earlier", "N months") are values, not labels, and keep the spec's wording.

## SVG Test Hooks

Existing `data-part` / `data-series` hooks stay. Added:

| `data-part` | `data-series` | Element |
|-------------|---------------|---------|
| `point` | `start`, `today`, `forecast-payoff`, `bank-payoff` | Callout dot |
| `callout` | same as above | Callout label group (with leader line) |
| `interest-saved` | — | Annotation text group |
| `guide` | `x` / `y` | Dashed guides |
| `axis` | `x` / `y` | Solid axis lines at $0 and on the left |
| `area` | `actual` | One green area under the Actual and Forecast lines; there is no `forecast` area |
| `area` | `savings` | Green tint under the Bank Schedule to the Forecast Payoff, when ahead |
| `axis-title` | `x` / `y` | "Year", "Balance ($)" |

Removed: the hatch pattern and mask (`ids.hatch`, `ids.hatchMask`) and the `--chart-hatch-*` tokens.

## Tokens

`index.css`, both themes: one line colour per series (`--chart-schedule`, `--chart-actual`, `--chart-forecast`), the darker dot and green text colours (`--chart-schedule-strong`, `--chart-actual-text`), the Bank Schedule area colour (`--chart-schedule-area`), area opacity tokens (`--chart-area-opacity`, `--chart-area-fade-opacity`), badge tints, the box and callout surface (`--chart-panel`) and the timeline track and bar (`--chart-track`, `--chart-bar`). The three-stop `--chart-*-start/mid/end` tokens are replaced. Values are sampled from [reference.png](../reference.png) (light), darkened where text needs contrast, with contrast-matched equivalents for Soft Dark.
