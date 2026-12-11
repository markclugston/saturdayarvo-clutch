import { ChartColumn, CreditCard, TrendingUp, type LucideIcon } from 'lucide-react'
import type { NetPosition } from '@/lib/api/schemas'
import { formatCurrencyAmount } from '@/lib/formatCurrencyAmount'
import { ChangeBadge } from './ChangeBadge'
import { asOfText, monthText } from './monthText'
import { netPositionChange, type GoodWhen } from './netPositionChange'

type Box = {
  amount: 'totalAssets' | 'totalLiabilities' | 'netPosition'
  label: string
  Icon: LucideIcon
  tint: string
  iconTone: string
  goodWhen: GoodWhen
  testId: string
}

const BOXES: Box[] = [
  {
    amount: 'totalAssets',
    label: 'Total Assets',
    Icon: TrendingUp,
    tint: 'bg-chart-forecast-tint',
    iconTone: 'text-chart-forecast',
    goodWhen: 'up',
    testId: 'net-total-assets',
  },
  {
    amount: 'totalLiabilities',
    label: 'Total Liabilities',
    Icon: CreditCard,
    tint: 'bg-danger-bg',
    iconTone: 'text-danger',
    goodWhen: 'down',
    testId: 'net-total-liabilities',
  },
  {
    amount: 'netPosition',
    label: 'Net Position',
    Icon: ChartColumn,
    tint: 'bg-chart-actual-tint',
    iconTone: 'text-chart-actual',
    goodWhen: 'up',
    testId: 'net-position',
  },
]

/** The Total Assets, Total Liabilities and Net Position boxes, shared by the Dashboard card and the Balance Sheet (049, 064). */
export function PositionBoxes({ position }: { position: NetPosition }) {
  return (
    <div className="flex flex-wrap gap-3">
      {BOXES.map((box) => <PositionBox box={box} key={box.testId} position={position} />)}
    </div>
  )
}

function PositionBox({ box, position }: { box: Box, position: NetPosition }) {
  const { currencyCode, latest, prior } = position
  const movement = prior && netPositionChange(latest[box.amount], prior[box.amount])

  return (
    <div className={`flex min-w-0 flex-wrap items-center gap-4 rounded-card px-4 py-3 ${box.tint}`} data-testid={box.testId}>
      <span aria-hidden="true" className={`flex size-11 shrink-0 items-center justify-center rounded-full bg-card ${box.iconTone}`}>
        <box.Icon className="size-6" />
      </span>
      <dl className="flex min-w-0 flex-wrap items-center gap-x-4 gap-y-1">
        <div className="min-w-0">
          <dt className="text-xs font-medium">{box.label}</dt>
          <dd className="text-2xl font-semibold break-words tabular-nums">{formatCurrencyAmount(latest[box.amount], currencyCode)}</dd>
          {/* Full text colour: secondary text is under 4.5:1 on the Dark Net Position tint. */}
          <dd className="text-xs">{asOfText(latest.month)}</dd>
        </div>
        {prior && movement && (
          <div>
            <dt className="sr-only">Change</dt>
            <dd className="flex flex-col items-start gap-1" data-testid="month-change">
              <ChangeBadge change={movement.change} currencyCode={currencyCode} goodWhen={box.goodWhen} />
              <span className="text-xs tabular-nums">
                {movement.percentage && `${movement.percentage} `}vs {monthText(prior.month)}
              </span>
            </dd>
          </div>
        )}
      </dl>
    </div>
  )
}
