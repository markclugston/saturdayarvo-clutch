import { ArrowDown, ArrowUp, Minus } from 'lucide-react'
import { StatusChip } from '@/components/ui/status-chip'
import { signedAmount } from './chartAxis'
import { changeStatus, type GoodWhen } from './netPositionChange'

const ICONS = { Increase: ArrowUp, Decrease: ArrowDown, 'No change': Minus }

/** The direction is carried by the icon, the sign and the screen-reader word, not the colour alone. */
export function ChangeBadge({ change, currencyCode, goodWhen }: {
  change: string
  currencyCode: string
  /** The direction that is good news, shown in the success colour. */
  goodWhen: GoodWhen
}) {
  const { status, direction } = changeStatus(change, goodWhen)
  const Icon = ICONS[direction]

  return (
    <StatusChip className="whitespace-nowrap tabular-nums" icon={<Icon className="size-3.5" />} status={status}>
      <span className="sr-only">{direction} </span>
      {signedAmount(change, currencyCode)}
    </StatusChip>
  )
}
