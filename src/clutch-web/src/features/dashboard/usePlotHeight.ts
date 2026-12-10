import { useLayoutEffect, useState, type RefObject } from 'react'
import { PLOT_HEIGHT } from './chartAxis'

/**
 * The plot height that makes the page's content fill the content panel (046 FR-011): the room left
 * under it, or the overflow past it, is shared between the plots. Never below `minimum`, so a short
 * screen or several currencies scroll instead.
 */
export function usePlotHeight(
  content: RefObject<HTMLElement | null>,
  plots: number,
  minimum = PLOT_HEIGHT,
): number {
  const [height, setHeight] = useState(minimum)

  useLayoutEffect(() => {
    const element = content.current
    const panel = element?.closest('main')
    if (!element || !panel || plots === 0 || typeof ResizeObserver === 'undefined') {
      return
    }
    const fit = () => {
      const edge = panel.getBoundingClientRect().top + panel.clientHeight
        - (parseFloat(getComputedStyle(panel).paddingBottom) || 0)
      const spare = edge - (element.getBoundingClientRect().bottom + panel.scrollTop)
      // Rounding down leaves less than a pixel per plot spare, so this settles at once.
      setHeight((current) => Math.max(minimum, Math.floor(current + spare / plots)))
    }
    // Also reports each observed size once at the start.
    const observer = new ResizeObserver(fit)
    observer.observe(panel)
    observer.observe(element)
    return () => observer.disconnect()
  }, [content, plots, minimum])

  return height
}
