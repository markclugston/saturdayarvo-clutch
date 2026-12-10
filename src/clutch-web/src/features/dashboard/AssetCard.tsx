import { House, TrendingDown, TrendingUp } from 'lucide-react'
import type { ReactNode } from 'react'
import { Card, CardDescription, CardTitle } from '@/components/ui/card'
import { StatusChip } from '@/components/ui/status-chip'
import type { AssetNetPosition } from '@/lib/api/schemas'
import { cn } from '@/lib/utils'
import { assetCardFigures, wholeAmount } from './assetCardFigures'
import { AssetNetPositionChart } from './AssetNetPositionChart'
import { InfoTip } from './InfoTip'
import { monthEndText, monthText } from './monthText'

const NO_VALUATION_TEXT = 'No valuation yet.'
const FIGURE_CLASS = 'text-xl font-semibold break-words tabular-nums'

type Figures = ReturnType<typeof assetCardFigures>

/** One asset: whether the user is better off, the figures behind that and its cash invested by month (061). */
export function AssetCard({ asset, plotHeight }: { asset: AssetNetPosition, plotHeight?: number }) {
  const { name, currencyCode } = asset
  const figures = assetCardFigures(asset)
  const { better, betterOffBy, cashInvested, latestMonth } = figures
  const amount = (value: string) => wholeAmount(value, currencyCode)
  const Trend = better ? TrendingUp : TrendingDown

  return (
    <Card as="section" className="space-y-2 xl:p-3">
      <div className="flex flex-col items-start gap-3 md:flex-row md:items-center md:justify-between">
        <div className="flex min-w-0 items-center gap-3">
          <span className="inline-flex size-8 shrink-0 items-center justify-center rounded-full bg-chart-tint text-chart-navy">
            {/* Solid, as in the screenshot. The door is cut out last, so the filled walls do not cover it. */}
            <House aria-hidden="true" className="size-4 fill-current">
              <rect className="fill-chart-tint stroke-none" height="8" width="5" x="9.5" y="13.5" />
            </House>
          </span>
          <div className="min-w-0">
            <CardTitle as="h2" className="break-words">{name}</CardTitle>
            {latestMonth && <CardDescription>As at {monthEndText(latestMonth)}</CardDescription>}
          </div>
        </div>
        {better !== null && (
          <StatusChip
            data-testid="asset-badge"
            icon={<Trend className="size-3.5" />}
            status={better ? 'success' : 'danger'}
          >
            {better ? 'You Are Better Off' : 'You Are Worse Off'}
          </StatusChip>
        )}
      </div>

      <div className="grid grid-cols-1 gap-3 md:grid-cols-3">
        <Section heading="Total Cash Invested" testId="asset-cash-invested" text="Expenses less income on this asset's accounts, to date.">
          <p className={FIGURE_CLASS}>{amount(cashInvested)}</p>
          <p className="text-fg-secondary">Total contributed to date</p>
        </Section>
        <Section
          divided
          heading={better === false ? 'Worse Off By' : 'Better Off By'}
          testId="asset-better-off"
          text="The valuation less the debt less the total cash invested."
        >
          {betterOffBy === null ? <p className="text-fg-secondary">{NO_VALUATION_TEXT}</p> : (
            <>
              <p className={cn(FIGURE_CLASS, better ? 'text-success' : 'text-danger')}>
                {better ? '+' : '−'}{amount(betterOffBy.replace('-', ''))}
              </p>
              <p className="text-fg-secondary">
                If you sold today (after repaying the loan), you would be {amount(betterOffBy.replace('-', ''))}{' '}
                {better ? 'ahead of' : 'behind'} your total cash invested.
              </p>
            </>
          )}
        </Section>
        <Section divided heading="Ownership Structure" testId="asset-ownership" text="Debt and equity as shares of the latest valuation.">
          <Ownership amount={amount} figures={figures} />
        </Section>
      </div>

      <div className="hairline-t space-y-2 pt-2">
        <div className="flex flex-wrap items-center justify-between gap-2" data-testid="asset-chart-total">
          <Heading heading="Cash Invested Over Time" text="The running total of cash invested, by month." />
          {latestMonth && (
            <p className="text-fg-secondary">
              Total As At {monthText(latestMonth)}:{' '}
              <span className="font-semibold text-fg tabular-nums">{amount(cashInvested)}</span>
            </p>
          )}
        </div>
        <AssetNetPositionChart asset={asset} plotHeight={plotHeight} />
      </div>
    </Card>
  )
}

function Heading({ heading, text }: { heading: string, text: string }) {
  return (
    <div className="flex items-center gap-1">
      <h3 className="text-sm font-semibold">{heading}</h3>
      <InfoTip heading={heading} text={text} />
    </div>
  )
}

/** One of the three columns; `divided` draws the line from the one before it, above when stacked. */
function Section({ heading, text, testId, divided = false, children }: {
  heading: string
  text: string
  testId: string
  divided?: boolean
  children: ReactNode
}) {
  return (
    <div className={cn('min-w-0 space-y-1', divided && 'max-md:hairline-t max-md:pt-4 md:hairline-l md:pl-4')} data-testid={testId}>
      <Heading heading={heading} text={text} />
      {children}
    </div>
  )
}

function Ownership({ figures, amount }: { figures: Figures, amount: (value: string) => string }) {
  const { debtShare, equityShare, debtAmount, equity } = figures
  if (debtShare === null || equityShare === null || equity === null) {
    return <p className="text-fg-secondary">{NO_VALUATION_TEXT}</p>
  }

  return (
    <>
      <div
        aria-label={`Debt ${debtShare}%, Your Equity ${equityShare}%`}
        className="flex h-4 overflow-hidden rounded-chip bg-chart-track"
        role="img"
      >
        <div className="bg-chart-primary" style={{ width: `${debtShare}%` }} />
        <div className="bg-chart-bar" style={{ width: `${equityShare}%` }} />
      </div>
      <div className="flex flex-wrap justify-between gap-3">
        <Share label="Debt" share={debtShare} value={amount(debtAmount)} />
        <Share end label="Your Equity" negative={equity.startsWith('-')} share={equityShare} value={amount(equity)} />
      </div>
    </>
  )
}

function Share({ label, share, value, end = false, negative = false }: {
  label: string
  share: number
  value: string
  end?: boolean
  negative?: boolean
}) {
  return (
    <div className={cn(end && 'text-right')}>
      <p className="text-base font-semibold tabular-nums">{share}%</p>
      <p>{label}</p>
      <p className={cn('tabular-nums', negative ? 'text-danger' : 'text-fg-secondary')}>{value}</p>
    </div>
  )
}
