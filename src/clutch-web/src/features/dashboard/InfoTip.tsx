import { Info } from 'lucide-react'
import { Button } from '@/components/ui/button'
import { Tooltip } from '@/components/ui/tooltip'

/** The information icon beside a heading: its tooltip says how the figure is worked out (061 FR-012). */
export function InfoTip({ heading, text }: { heading: string, text: string }) {
  return (
    <Tooltip content={text}>
      {/* 24px, the smallest target WCAG 2.2 AA allows, so it sits in a heading line. */}
      <Button aria-label={`About ${heading}`} className="size-6 text-fg-secondary" size="icon" type="button" variant="tertiary">
        <Info aria-hidden="true" />
      </Button>
    </Tooltip>
  )
}
