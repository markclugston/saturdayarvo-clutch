import { ChartColumn, Clock, Coins, type LucideIcon } from 'lucide-react'
import { cn } from '@/lib/utils'
import {
  earlierText,
  monthsText,
  monthYear,
  savedAmountText,
  yearsText,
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
}

function Box({ icon: Icon, tint, label, value, detail, detailClassName }: BoxProps) {
  return (
    // The figures move below the badge where a box is too narrow to hold them beside it.
    <div className="flex min-w-0 flex-wrap items-center gap-4 rounded-card bg-chart-panel p-4" data-slot="payoff-box">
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
        <dd className="text-2xl font-semibold whitespace-nowrap tabular-nums">{value}</dd>
        <dd className={cn('text-xs tabular-nums', detailClassName)}>{detail}</dd>
      </dl>
    </div>
  )
}

/** The three information boxes above the Burndown; every value that cannot be shown is a dash. */
export function PayoffBoxes({ summary }: { summary: PayoffSummary | null }) {
  return (
    <div className="grid gap-3 md:grid-cols-[repeat(3,minmax(0,16rem))] md:justify-between">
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
        detail={monthsText(summary?.monthsSaved)}
        icon={Clock}
        label="Years Saved"
        tint="forecast"
        value={yearsText(summary?.yearsSaved)}
      />
    </div>
  )
}
