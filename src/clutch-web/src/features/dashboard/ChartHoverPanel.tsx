import { useEffect, useLayoutEffect, useRef, type ReactNode, type RefObject } from 'react'

/** The month point a panel is open for: its index among the months and its left edge within the chart's frame. */
export type ShownPoint = { index: number, left: number }

type Props = {
  id: string
  /** The element the panel is placed in; it stays inside it. */
  frame: RefObject<HTMLElement | null>
  /** The scrolling row of `[data-part="month"]` columns. */
  scroller: RefObject<HTMLElement | null>
  shown: ShownPoint
  /** The point's height within the frame. */
  y: number
  onDismiss: () => void
  children: ReactNode
}

/** One labelled figure in a panel's list. */
export function PanelRow({ label, value }: { label: string, value: string }) {
  return (
    <div className="flex justify-between gap-4">
      <dt className="text-fg-secondary">{label}</dt>
      <dd>{value}</dd>
    </div>
  )
}

/** The tooltip over one month's point, shared by the dashboard line charts (048). Escape closes it. */
export function ChartHoverPanel({ id, frame, scroller, shown, y, onDismiss, children }: Props) {
  const panel = useRef<HTMLDivElement>(null)

  useEffect(() => {
    const dismiss = (event: KeyboardEvent) => {
      if (event.key === 'Escape') {
        onDismiss()
      }
    }
    document.addEventListener('keydown', dismiss)
    return () => document.removeEventListener('keydown', dismiss)
  }, [onDismiss])

  // Centred over the point, moved inward only as far as keeps it inside the chart.
  useLayoutEffect(() => {
    const element = panel.current
    const box = frame.current
    if (!element || !box) {
      return
    }
    const column = scroller.current?.querySelectorAll<HTMLElement>('[data-part="month"]')[shown.index]
    const left = shown.left + (column?.offsetWidth ?? 0) / 2 - element.offsetWidth / 2
    element.style.left = `${Math.max(0, Math.min(left, box.clientWidth - element.offsetWidth))}px`
    const top = y - element.offsetHeight / 2
    element.style.top = `${Math.max(0, Math.min(top, box.clientHeight - element.offsetHeight))}px`
  }, [frame, scroller, shown, y])

  return (
    <div
      className="absolute top-0 left-0 z-10 w-max max-w-full rounded-control bg-raised px-3 py-2 text-xs text-fg shadow-float"
      id={id}
      ref={panel}
      role="tooltip"
    >
      {children}
    </div>
  )
}
