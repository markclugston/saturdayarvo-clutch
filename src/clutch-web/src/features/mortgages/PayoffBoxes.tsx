import { ChartColumn, ChartLine, Coins, type LucideIcon } from 'lucide-react'
import { formatCurrencyAmount } from '@/lib/formatCurrencyAmount'
import { cn } from '@/lib/utils'
import { formatPercent } from './FormattedNumberField'
import type { ForecastTerms } from './forecastBalances'
import {
  earlierText,
  monthYear,
  NOT_AVAILABLE,
  savedAmountText,
  type PayoffSummary,
} from './payoffSummary'

const BADGE_CLASSES = {
  actual: 'bg-chart-actual-tint text-chart-actual',
  forecast: 'bg-chart-forecast-tint text-chart-forecast',
}

type BoxProps = {
  icon: LucideIcon
  tint: keyof typeof BADGE_CLASSES
  label: string
  value: string
  detail: string
  detailClassName?: string
  valueClassName?: string
  className?: string
}

function Box({ icon: Icon, tint, label, value, detail, detailClassName, valueClassName, className }: BoxProps) {
  return (
    // The figures move below the badge where a box is too narrow to hold them beside it.
    <div className={cn('flex min-w-0 flex-wrap items-center gap-4 rounded-card bg-chart-panel p-4', className)} data-slot="payoff-box">
      <span
        aria-hidden="true"
        className={cn('flex size-11 shrink-0 items-center justify-center rounded-full', BADGE_CLASSES[tint])}
        data-slot="payoff-badge"
      >
        <Icon className="size-6" />
      </span>
      {/* Left aligned as in the 043 reference image; displayed values may be (WEB-001). */}
      <dl>
        <dt className="text-xs font-medium">{label}</dt>
        <dd className={cn('text-2xl font-semibold whitespace-nowrap tabular-nums', valueClassName)}>{value}</dd>
        <dd className={cn('text-xs tabular-nums', detailClassName)}>{detail}</dd>
      </dl>
    </div>
  )
}

type PayoffBoxesProps = {
  summary: PayoffSummary | null
  /** The forecast's rate and payment; null without a forecast. */
  terms: ForecastTerms | null
  currencyCode?: string
}

/** The three information boxes above the Burndown; every value that cannot be shown is a dash. */
export function PayoffBoxes({ summary, terms, currencyCode }: PayoffBoxesProps) {
  const payment = terms && currencyCode ? `${formatCurrencyAmount(terms.payment, currencyCode)} Repayment` : NOT_AVAILABLE
  return (
    <div className="grid gap-3 md:grid-cols-[minmax(0,16rem)_minmax(0,16rem)_auto] md:justify-between">
      <Box
        detail={earlierText(summary)}
        detailClassName="font-semibold text-chart-actual-text"
        icon={ChartColumn}
        label="Forecast Payoff"
        tint="actual"
        value={monthYear(summary?.forecastPayoffDate)}
      />
      <Box
        detail="vs. Bank Schedule"
        icon={Coins}
        label="Estimated Interest Saved"
        tint="forecast"
        value={savedAmountText(summary?.interestSavedCents)}
      />
      <Box
        // In columns it is wider than the others where needed, so the icon stays beside the figures. Stacked on a
        // narrow screen, the figures wrap below the icon as in the other boxes.
        className="md:flex-nowrap"
        detail={payment}
        // The rate and the payment are equally important, so they share one size.
        detailClassName="text-lg font-semibold md:whitespace-nowrap"
        valueClassName="text-lg"
        icon={ChartLine}
        label="Forecast Assumptions"
        tint="forecast"
        value={terms ? `${formatPercent(String(terms.annualRatePercent))} p.a.` : NOT_AVAILABLE}
      />
    </div>
  )
}
