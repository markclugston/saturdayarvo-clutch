import { Card, CardDescription, CardTitle } from '@/components/ui/card'
import type { NetPosition } from '@/lib/api/schemas'
import { asOfText } from './monthText'
import { PositionBoxes } from './PositionBoxes'

/** One currency's assets, liabilities and net position at the latest month end (049). */
export function NetPositionCard({ position, title }: { position: NetPosition | undefined, title: string }) {
  return (
    <Card as="section" className="space-y-3" data-testid="net-position-card">
      <div>
        <CardTitle as="h2">{title}</CardTitle>
        {position && <CardDescription>{asOfText(position.latest.month)}</CardDescription>}
      </div>
      {position ? (
        <PositionBoxes position={position} />
      ) : (
        <p className="text-fg-secondary">There is no month-end data yet.</p>
      )}
    </Card>
  )
}
