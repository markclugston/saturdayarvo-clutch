import { useQuery } from '@tanstack/react-query'
import { useMemo } from 'react'
import { getAccounts } from '@/features/accounts/api'
import { usePeriodBalances, type PeriodBalanceRequest } from './api'
import { forecastBalances, forecastTerms, type ForecastTerms } from './forecastBalances'
import type { PaymentFrequency } from './repaymentDates'
import type { ScheduleInputs, ScheduledPeriod } from './scheduleCalculation'

/** One plotted Actual or Forecast Balance: a non-blank balance at its schedule row's date. */
export type BalancePoint = {
  /** yyyy-MM-dd of the schedule row. */
  date: string
  /** The balance as the server sent it; formatted for text. */
  amount: string
  /** The balance in dollars; positions the point. */
  value: number
}

/** One point per non-blank balance that has a schedule row; never one at the Disbursal Date. */
export function balancePoints(
  balances: readonly (string | null | undefined)[],
  schedule: readonly ScheduledPeriod[],
): BalancePoint[] {
  const points: BalancePoint[] = []
  for (let index = 0; index < balances.length; index += 1) {
    const amount = balances[index]
    const period = schedule[index]
    if (amount !== null && amount !== undefined && period) {
      points.push({ date: period.date, amount, value: Number(amount) })
    }
  }
  return points
}

export type ActualBalances = {
  /** `none`: no account selected, or the account is missing from the accounts list. */
  status: 'none' | 'loading' | 'failed' | 'ready'
  /** Index i is period i + 1; null or missing is a blank cell. Empty unless ready. */
  balances: (string | null)[]
  /** Forecast Balance cells, indexed like `balances`. Empty unless ready with complete Details and rate changes. */
  forecast: (string | null)[]
  /** The rate and payment the forecast starts with; absent or null without a forecast. */
  terms?: ForecastTerms | null
  currencyCode?: string
  /** Monthly fallback row count (the table only). */
  periodCount?: number
  /** Loads the balances again after a failure. */
  retry: () => void
}

/** What is known with no account selected. */
export const NO_BALANCES: ActualBalances = { status: 'none', balances: [], forecast: [], retry: () => {} }

type ScheduleParams = {
  duration?: number
  disbursalDate?: string
  paymentFrequency?: PaymentFrequency
  /** The mortgage's interest rate changes, for the forecast. */
  rateChanges?: ScheduleInputs['rateChanges']
}

/** The Mortgage Account's balances through the request the schedule table uses, so both views share one query. */
export function useActualBalances(accountId: string | undefined, params: ScheduleParams): ActualBalances {
  const accountsQuery = useQuery({ queryKey: ['accounts'], queryFn: getAccounts })
  // An account missing from the list (deleted elsewhere) behaves as none.
  const account = accountId === undefined ? undefined : accountsQuery.data?.find((item) => item.id === accountId)
  const { duration, disbursalDate, paymentFrequency, rateChanges } = params
  const complete = duration !== undefined && disbursalDate !== undefined && paymentFrequency !== undefined
  const request: PeriodBalanceRequest | null = account && accountId !== undefined
    ? {
        accountId,
        schedule: complete ? { disbursalDate, frequency: paymentFrequency, duration } : undefined,
      }
    : null
  const balances = usePeriodBalances(request)
  const values = balances.data?.balances
  const payments = balances.data?.payments
  // Both views read this one calculation, so they cannot disagree.
  const { forecast, terms } = useMemo(
    () => values === undefined || payments === undefined || duration === undefined || disbursalDate === undefined
      || paymentFrequency === undefined || rateChanges === undefined
      ? { forecast: [], terms: null }
      : {
          forecast: forecastBalances(values, payments, paymentFrequency, duration, disbursalDate, rateChanges),
          terms: forecastTerms(values, payments, paymentFrequency, duration, disbursalDate, rateChanges),
        },
    [values, payments, duration, disbursalDate, paymentFrequency, rateChanges],
  )

  const retry = () => void balances.refetch()

  if (!account) {
    return { status: 'none', balances: [], forecast: [], retry }
  }
  if (balances.isPending) {
    return { status: 'loading', balances: [], forecast: [], currencyCode: account.currencyCode, retry }
  }
  if (balances.isError) {
    return { status: 'failed', balances: [], forecast: [], currencyCode: account.currencyCode, retry }
  }
  return {
    retry,
    status: 'ready',
    balances: balances.data.balances,
    forecast,
    terms,
    currencyCode: balances.data.currencyCode,
    periodCount: balances.data.periodCount,
  }
}
