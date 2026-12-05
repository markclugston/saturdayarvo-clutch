import { ChartColumn, CreditCard, Gem, type LucideIcon } from 'lucide-react'
import { Card, CardDescription, CardTitle } from '@/components/ui/card'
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
    Icon: Gem,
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

/** One currency's assets, liabilities and net position at the latest month end (049). */
export function NetPositionCard({ position, title }: { position: NetPosition | undefined, title: string }) {
  return (
    <Card as="section" className="space-y-3" data-testid="net-position-card">
      <div>
        <CardTitle as="h2">{title}</CardTitle>
        {position && <CardDescription>{asOfText(position.latest.month)}</CardDescription>}
      </div>
      {position ? (
        <div className="flex flex-wrap gap-3">
          {BOXES.map((box) => <PositionBox box={box} key={box.testId} position={position} />)}
        </div>
      ) : (
        <p className="text-fg-secondary">There is no month-end data yet.</p>
      )}
    </Card>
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
