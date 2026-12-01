# Research: Amortization Burndown Redesign

## R1 Interest On Periods With A Blank Actual Balance

- **Decision**: For FR-003, each period's estimated interest is charged on the latest known balance before it: the previous non-blank Actual Balance, or the Opening Balance before the first one. Forecast periods use the previous Forecast Balance (or the last Actual Balance for the first), matching `forecastBalances.ts`.
- **Rationale**: `actualBalances.ts` allows null cells; `forecastBalances.ts` already treats the last non-blank balance as the balance carried forward.
- **Alternatives**: Skip blank periods (understates interest, overstates savings); interpolate (invents balances).

## R2 Units Of Actual And Bank Schedule Amounts

- **Decision**: Actual and Forecast Balances (decimal strings, `BalancePoint.amount`) are converted to cents by `roundHalfAwayFromZero(Number(amount) * 100)`; interest is rounded per period with `roundHalfAwayFromZero` as in `scheduleCalculation.ts`; the result is shown in whole dollars by rounding half away from zero.
- **Rationale**: The Bank Schedule is in cents (`ScheduledPeriod.interestCents`); one rounding rule keeps SC-004 hand calculations reproducible.
- **Alternatives**: Floating-point dollars throughout (drift against hand calculations).
