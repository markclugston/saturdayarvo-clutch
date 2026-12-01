# Form controls and components (style guide §4–5)

Implementation: `src/clutch-web/src/components/ui/` (fields, buttons, chips, dialog, toast) and
the feature folders that use them. Read sizes, classes and variants there; reuse the nearest
existing usage as the pattern.

## 4. Form controls

- Text inputs, selects and textareas use `FloatingField` (in-field floating label). An external label needs documented justification in the plan.
- Every field has `id`/`htmlFor`, plus `aria-invalid` and `aria-describedby` when in error. Errors use `ErrorMessage`.
- **Percentage (%) and currency ($) fields (WEB-001):** build them on `FormattedNumberField` and its `formatCurrency` / `formatPercent` helpers (`src/features/mortgages/FormattedNumberField.tsx`). Do not hand-roll filtering or formatting. Each field's decimal places and range come from its spec. A value outside the allowed range shows the standard error state. Display-only amounts use `src/lib/formatCurrencyAmount.ts`.
- **Whole-number fields (WEB-001):** the same component with its `formatWholeNumber` helper, no decimal places and a numeric keypad; no `type="number"` input. Nearest usage: `src/features/admin/ImportLimitsPage.tsx`.

## 5. Components

- **Buttons:** use a `Button` variant. The primary variant is for a page's main action. Use the neutral variant for a standard grey action that is neither primary nor its companion secondary action.
- **Status:** use `StatusChip`. Status MUST NOT rely on colour alone; include text or an icon.
- **Charts:** `primary` is the dominant series, `primary-tint` the overlay series, `accent-navy` the contrast series (the `chart-*` tokens in `index.css`). No boxed gridlines; faint horizontal guides only.
  - **Mortgage Burndown** (`BurnDownChart.tsx`, `PayoffBoxes.tsx`, `PayoffTimeline.tsx`; `specs/043-amortization-burndown-redesign/`) is the exception. Series colours are single tokens, one per series: `chart-schedule` (slate grey), `chart-actual` (green) and `chart-forecast` (blue), with area strength from `--chart-area-opacity` and the fainter `--chart-forecast-area-opacity`; read values from `index.css`, both themes.
    - **Lines and areas:** Bank Schedule a solid slate-grey line over a grey-blue area; Actual Balance a solid green line over a green area; Forecast Balance a dashed blue line continuing from the last Actual Balance over a fainter continuation of the green area, with no gap where the two areas meet. Every area is semi-transparent and fades towards $0. No hatching. Lines are drawn above the areas, with no outline.
    - **Guides and axes:** light dashed guides horizontally at each balance tick and vertically at each year label; no boxed frame. Axis titles "Balance ($)" and "Year". The chart fills the card's width at a fixed 300-unit viewBox height, never narrower than 2:1.
    - **Legend:** top right, one sample per present series; the Forecast Balance sample is dashed.
    - **Points and callouts:** a dot in the series colour at the start, Today, Forecast Payoff and Bank Payoff, each joined by a short leader line to a small raised label (`raised` surface, `shadow-float`) coloured as its series. Callouts never overlap each other, the legend or the chart edge.
    - **Annotation:** the interest saved amount and "interest saved" in green, in the area between the Bank Schedule and the Actual and Forecast lines; a dash when unavailable or behind schedule.
    - **Payoff timeline:** one time scale from the Disbursal Date; a grey track for Bank Schedule and a green gradient bar for Your Forecast, each ending in a dot in its colour with a month-year label; the "N years earlier" difference in green between the two ends, framed by thin lines.
    - **Contrast:** every series line, dot and annotation colour keeps 3:1 against the card (checked in `e2e/style-guide.spec.ts`); areas are decorative. Accepted permanent exception for this chart only, not to be raised in reviews (`specs/027-forecast-balance/plan.md`, `specs/043-amortization-burndown-redesign/plan.md`, Complexity Tracking): lines need not reach 3:1 against the areas behind them, the Actual Balance colour may match `success`, and the year guides are vertical as well as horizontal.

    Other charts keep `primary`/`primary-tint`/`accent-navy` and horizontal guides only.
- **Selection** (row, column, day, tab) uses the `selected` tint, never an outline or border.
- Touch targets are at least 40x40px.
- **Tab strips** (e.g. `MortgageTabs.tsx`) are a `nav` list of buttons with `aria-current`, not ARIA tabs. They scroll within themselves, so the page never scrolls sideways.
- **Toasts** use `toast.tsx`. **Dialogs** use `dialog.tsx`. Confirmations use `show`. `showPersistent` is only for a notice the user must not miss (for example, an expired edit): it stays until dismissed, in its own stack below the regular toasts. A notice that names user data is cleared when the sign-in ends (`clearPersistent`).

## Patterns not yet in code

No implementation exists yet, so this guidance stays here. The first feature that builds one adds
a primitive, and that primitive then replaces the guidance.

- **Multi-select and tag fields:** selections render as removable chips (with an x) inside the field, plus a ghost "+ Add" chip.
- **Stat cards (information boxes):** on a `raised` tone with the card radius, no border: a round icon badge tinted in the figure's colour, a small label in `fg-secondary`, a large number (28-32px, semibold), and a smaller secondary line (a coloured delta such as "N years earlier", or context such as "vs. Bank Schedule"). A delta is not colour-only: it carries words. A value that cannot be shown is a dash (-). Boxes sit in one row on wide screens and stack on narrow ones, and expose label and value as a `dl` pair. First built by `PayoffBoxes.tsx` (043), which then replaces this guidance.
- **Non-working or disabled regions** (e.g. weekends in a timeline or calendar): a subtle diagonal hatch in `raised`.
