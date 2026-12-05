# Form controls and components (style guide §4–5)

Implementation: `src/clutch-web/src/components/ui/` (fields, buttons, chips, dialog, toast) and
the feature folders that use them. Read sizes, classes and variants there; reuse the nearest
existing usage as the pattern.

## 4. Form controls

- Text inputs, selects and textareas use `FloatingField` (in-field floating label). An external label needs documented justification in the plan.
- **Tag fields** (a list of typed entries) use `TagField` (`components/ui/tag-field.tsx`): chips and the text input share one `hairline` box under a visible external label.
- Every field has `id`/`htmlFor`, plus `aria-invalid` and `aria-describedby` when in error. Errors use `ErrorMessage`.
- **Percentage (%) and currency ($) fields (WEB-001):** build them on `FormattedNumberField` and its `formatCurrency` / `formatPercent` helpers (`src/features/mortgages/FormattedNumberField.tsx`). Do not hand-roll filtering or formatting. Each field's decimal places and range come from its spec. A value outside the allowed range shows the standard error state. Display-only amounts use `src/lib/formatCurrencyAmount.ts`.
- **Whole-number fields (WEB-001):** the same component with its `formatWholeNumber` helper, no decimal places and a numeric keypad; no `type="number"` input. Nearest usage: `src/features/admin/ImportLimitsPage.tsx`.

## 5. Components

- **Buttons:** use a `Button` variant. The primary variant is for a page's main action. Use the neutral variant for a standard grey action that is neither primary nor its companion secondary action.
- **Status:** use `StatusChip`. Status MUST NOT rely on colour alone; include text or an icon.
- **Charts:** `primary` is the dominant series, `primary-tint` the overlay series, `accent-navy` the contrast series (the `chart-*` tokens in `index.css`). No boxed gridlines; faint horizontal guides only.
  - **Mortgage Burndown** (`BurnDownChart.tsx`, `PayoffBoxes.tsx`, `PayoffTimeline.tsx`; `specs/043-amortization-burndown-redesign/`) is the exception. Series colours are single tokens, one per series: `chart-schedule` (slate grey), `chart-actual` (green) and `chart-forecast` (blue), with area strength from `--chart-area-opacity`; read values from `index.css`, both themes.
    - **Lines and areas:** Bank Schedule a solid slate-grey line over a grey-blue area; Actual Balance a solid green line over a green area; Forecast Balance a dashed blue line continuing from the last Actual Balance. The two share one green area, drawn as a single fill so no step or seam shows where the lines meet. Every area is semi-transparent and fades towards $0 (`--chart-area-fade-opacity`). When ahead of schedule, a green tint runs across the Bank Schedule area as far as the Forecast Payoff, then fades out. No hatching. Lines are drawn above the areas, with no outline.
    - **Guides and axes:** solid axis lines on the left and at $0, and light dashed guides horizontally at each balance tick and vertically at each year label; no boxed frame. Balance ticks are equal round steps; year labels are equal steps from the Disbursal Date. Axis titles "Balance ($)" and "Year". The chart fills the card's width at a fixed 300-unit viewBox height, never narrower than 2:1, and is taller on wide screens.
    - **Legend:** top right, one sample per present series; the Forecast Balance sample is dashed.
    - **Points and callouts:** a dot ringed in the card colour at the start, Today, Forecast Payoff and Bank Payoff, each joined by a short leader line to a small label tinted `--chart-panel` (Today: the green tint), with a faint edge in the series colour and the float shadow (`drop-float` inside the SVG). Text is left aligned: the figure or date bold, the naming line in the series colour for Today and Forecast Payoff. Callouts never overlap each other, the legend or the chart edge.
    - **Annotation:** the interest saved amount and "Interest Saved" in bold green, in the area between the Bank Schedule and the Actual and Forecast lines, clear of the callouts; a dash when behind schedule. Where those lines are too short or too close together to hold it, it sits under them.
    - **Payoff timeline:** one time scale from the Disbursal Date; a grey track for Bank Schedule and a green gradient bar for Your Forecast, each ending in a dot followed by its month and year; the "N years earlier" difference in green on the forecast row between its date and the later end, framed by thin lines and dashed uprights.
    - **Contrast:** every series line, dot and annotation colour keeps 3:1 against the card and its text 4.5:1 (checked in `e2e/style-guide.spec.ts`); areas, track and bar are decorative. Accepted permanent exception for this chart only, not to be raised in reviews (`specs/027-forecast-balance/plan.md`, `specs/043-amortization-burndown-redesign/plan.md`, Complexity Tracking): lines need not reach 3:1 against the areas behind them, the Actual Balance colour may match `success`, and the year guides are vertical as well as horizontal.
    - **Alignment:** box and callout figures are left aligned, as in the 043 reference image (displayed values, WEB-001).

    Other charts keep `primary`/`primary-tint`/`accent-navy` and horizontal guides only.
- **Stat cards (information boxes):** follow `PayoffBoxes.tsx` (`features/mortgages/`): on the `chart-panel` tone with the card radius, no border: a round icon badge tinted in the figure's colour, then a small label, a large number (`text-2xl`, semibold) and a smaller secondary line (a coloured delta such as "N years earlier", or context such as "vs. Bank Schedule"). A delta is not colour-only: it carries words. Where a box holds two figures of equal weight (Forecast Assumptions: rate and repayment), both take one size (`text-lg`, semibold), and in columns the box widens as needed to keep them beside the badge. A value that cannot be shown is a dash (-). Boxes sit in one row on wide screens and stack on narrow ones, the figures move below the badge where a box is too narrow, and each box exposes label and value as a `dl`.
- **Selection** (row, column, day, tab) uses the `selected` tint, never an outline or border.
- Touch targets are at least 40x40px.
- **Tab strips** (e.g. `MortgageTabs.tsx`) are a `nav` list of buttons with `aria-current`, not ARIA tabs. They scroll within themselves, so the page never scrolls sideways.
- **Toasts** use `toast.tsx`. **Dialogs** use `dialog.tsx`. Confirmations use `show`. `showPersistent` is only for a notice the user must not miss (for example, an expired edit): it stays until dismissed, in its own stack below the regular toasts. A notice that names user data is cleared when the sign-in ends (`clearPersistent`).

## Patterns not yet in code

No implementation exists yet, so this guidance stays here. The first feature that builds one adds
a primitive, and that primitive then replaces the guidance.

- **Multi-select fields:** selections render as removable chips (with an x) inside the field, plus a ghost "+ Add" chip.
- **Non-working or disabled regions** (e.g. weekends in a timeline or calendar): a subtle diagonal hatch in `raised`.
