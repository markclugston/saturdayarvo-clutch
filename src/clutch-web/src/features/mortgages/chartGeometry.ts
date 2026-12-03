import { daysBetween, daysInMonth } from './repaymentDates'

/** A point in the chart's viewBox units. */
export type ChartPoint = { x: number, y: number }

/** Fritsch–Carlson tangent at a middle point (as d3 curveMonotoneX): 0 at a turn, never steep enough to overshoot. */
function middleTangent(previous: ChartPoint, point: ChartPoint, next: ChartPoint): number {
  const before = point.x - previous.x
  const after = next.x - point.x
  const slopeBefore = (point.y - previous.y) / before
  const slopeAfter = (next.y - point.y) / after
  const weighted = (slopeBefore * after + slopeAfter * before) / (before + after)
  const tangent = (Math.sign(slopeBefore) + Math.sign(slopeAfter))
    * Math.min(Math.abs(slopeBefore), Math.abs(slopeAfter), 0.5 * Math.abs(weighted))
  return Number.isFinite(tangent) ? tangent : 0
}

/** One-sided tangent at an end point from its segment's slope and the neighbouring tangent. */
function endTangent(from: ChartPoint, to: ChartPoint, neighbour: number): number {
  const width = to.x - from.x
  return width ? (3 * (to.y - from.y) / width - neighbour) / 2 : neighbour
}

/**
 * Monotone cubic path through every point (ascending x). Each segment's control points stay within the y range of
 * its two ends, so the line never overshoots or rises between falling points (FR-005).
 */
export function monotonePath(points: ChartPoint[]): string {
  const [first, second] = points
  if (!first) {
    return ''
  }
  if (!second) {
    return `M ${first.x},${first.y}`
  }
  if (points.length === 2) {
    return `M ${first.x},${first.y} L ${second.x},${second.y}`
  }
  const tangents = points.map((point, index) => {
    const previous = points[index - 1]
    const next = points[index + 1]
    return previous && next ? middleTangent(previous, point, next) : 0
  })
  const last = points.length - 1
  tangents[0] = endTangent(first, second, tangents[1] ?? 0)
  const beforeLast = points[last - 1] ?? first
  const lastPoint = points[last] ?? first
  tangents[last] = endTangent(beforeLast, lastPoint, tangents[last - 1] ?? 0)

  const commands = [`M ${first.x},${first.y}`]
  for (let index = 1; index <= last; index += 1) {
    const from = points[index - 1] ?? first
    const to = points[index] ?? first
    const third = (to.x - from.x) / 3
    const start = tangents[index - 1] ?? 0
    const end = tangents[index] ?? 0
    commands.push(`C ${from.x + third},${from.y + third * start} ${to.x - third},${to.y - third * end} ${to.x},${to.y}`)
  }
  return commands.join(' ')
}

/**
 * The area between the monotone line and `zeroY` (y of $0), filling above and below it; '' below two points. A second
 * line, starting where the first ends, carries the same area on, its top edge exactly the two lines.
 */
export function areaPath(points: ChartPoint[], zeroY: number, then: ChartPoint[] = []): string {
  const first = points[0]
  const carried = then.length >= 2
  const last = carried ? then[then.length - 1] : points[points.length - 1]
  if (!first || !last || points.length < 2) {
    return ''
  }
  // The second line without the move to its start, which the first line already reaches.
  const segments = carried ? ` ${monotonePath(then).replace(/^M \S+ /, '')}` : ''
  return `${monotonePath(points)}${segments} L ${last.x},${zeroY} L ${first.x},${zeroY} Z`
}

/** Index of the x nearest `x` in ascending `xs` (binary search); ties go to the earlier; -1 when empty. */
export function nearestIndex(xs: number[], x: number): number {
  if (xs.length === 0) {
    return -1
  }
  let low = 0
  let high = xs.length - 1
  if (x <= (xs[low] ?? x)) {
    return low
  }
  if (x >= (xs[high] ?? x)) {
    return high
  }
  // Invariant: xs[low] <= x < xs[high].
  while (high - low > 1) {
    const middle = (low + high) >> 1
    if ((xs[middle] ?? x) <= x) {
      low = middle
    } else {
      high = middle
    }
  }
  return x - (xs[low] ?? x) <= (xs[high] ?? x) - x ? low : high
}

/** `yyyy-MM-dd` moved by whole years, with 29 February becoming 28 February in other years. */
export function addYears(date: string, years: number): string {
  const year = Number(date.slice(0, 4)) + years
  const month = Number(date.slice(5, 7))
  const day = Math.min(Number(date.slice(8, 10)), daysInMonth(year, month))
  return `${String(year).padStart(4, '0')}-${String(month).padStart(2, '0')}-${String(day).padStart(2, '0')}`
}

/**
 * Index of the date (ascending `dates`) nearest one calendar year after (`1`) or before (`-1`) `dates[index]`,
 * moving at least one date and stopping at the first or last.
 */
export function yearStepIndex(dates: string[], index: number, direction: 1 | -1): number {
  const current = dates[index]
  if (current === undefined) {
    return index
  }
  const target = addYears(current, direction)
  let best = index
  let bestDistance = Number.POSITIVE_INFINITY
  dates.forEach((date, candidate) => {
    const distance = Math.abs(daysBetween(target, date))
    if (distance < bestDistance) {
      best = candidate
      bestDistance = distance
    }
  })
  const stepped = best === index ? index + direction : best
  return Math.min(dates.length - 1, Math.max(0, stepped))
}

/** clientX in viewBox units for an SVG drawn with the default `xMidYMid meet`. */
export function clientXToViewBox(
  clientX: number,
  rect: { left: number, width: number, height: number },
  viewBox: { width: number, height: number },
): number {
  const scale = Math.min(rect.width / viewBox.width, rect.height / viewBox.height)
  const offset = (rect.width - viewBox.width * scale) / 2
  return (clientX - rect.left - offset) / scale
}

export type Size = { width: number, height: number }

/** Where the hover label goes: beside the band (right, else left), or over the date when neither side has room. */
export type LabelPlacement = { left: number, top: number, side: 'right' | 'left' | 'over' }

/** A rectangle in viewBox units. */
export type ChartBox = { left: number, top: number, width: number, height: number }

/** True when two rectangles share any area; touching edges do not count. */
export function overlaps(a: ChartBox, b: ChartBox): boolean {
  return a.left < b.left + b.width && b.left < a.left + a.width
    && a.top < b.top + b.height && b.top < a.top + a.height
}

/** A callout's dot and the size of its label. */
export type CalloutRequest = ChartPoint & Size

/** Distances between a dot and its label, nearest first. */
const CALLOUT_GAPS = [10, 20, 34, 50]
/** Which side of the dot the label goes: -1 before it, 0 across it, 1 after it, in x then y; preferred first. */
const CALLOUT_SIDES = [[1, -1], [-1, -1], [0, -1], [1, 0], [-1, 0], [1, 1], [-1, 1], [0, 1]] as const
/** Half the width of the square a dot keeps clear of every label. */
const DOT_CLEARANCE = 5
/** Places checked along each leader line. */
const LEADER_SAMPLES = 12
/** Spacing of the last-resort search. */
const SEARCH_STEP = 4

function boxInside(left: number, top: number, size: Size, bounds: ChartBox): ChartBox {
  return {
    left: clamp(left, bounds.left, bounds.left + bounds.width - size.width),
    top: clamp(top, bounds.top, bounds.top + bounds.height - size.height),
    width: size.width,
    height: size.height,
  }
}

function covered(box: ChartBox, points: readonly ChartPoint[]): number {
  return points.reduce((count, { x, y }) => count
    + (x >= box.left && x <= box.left + box.width && y >= box.top && y <= box.top + box.height ? 1 : 0), 0)
}

function distanceTo(anchor: ChartPoint, box: ChartBox): number {
  const end = leaderEnd(anchor, box)
  return Math.hypot(end.x - anchor.x, end.y - anchor.y)
}

/** The clear box nearest the dot anywhere inside the bounds; undefined when there is none. */
function searchForRoom(request: CalloutRequest, bounds: ChartBox, blocked: ChartBox[]): ChartBox | undefined {
  let best: ChartBox | undefined
  let bestDistance = Number.POSITIVE_INFINITY
  for (let top = bounds.top; top + request.height <= bounds.top + bounds.height; top += SEARCH_STEP) {
    for (let left = bounds.left; left + request.width <= bounds.left + bounds.width; left += SEARCH_STEP) {
      const box = { left, top, width: request.width, height: request.height }
      const distance = distanceTo(request, box)
      if (distance < bestDistance && !blocked.some((other) => overlaps(box, other))) {
        best = box
        bestDistance = distance
      }
    }
  }
  return best
}

/** How many places along the leader line from the dot to its label lie on one of the boxes. */
function crossings(anchor: ChartPoint, box: ChartBox, boxes: readonly ChartBox[]): number {
  const end = leaderEnd(anchor, box)
  const along = Array.from({ length: LEADER_SAMPLES }, (_, index) => {
    const share = (index + 1) / LEADER_SAMPLES
    return { x: anchor.x + (end.x - anchor.x) * share, y: anchor.y + (end.y - anchor.y) * share }
  })
  return boxes.reduce((count, other) => count + covered(other, along), 0)
}

/**
 * Places each callout label near its dot, inside `bounds` and clear of the obstacles, every dot and the labels
 * placed before it (043 FR-006). Among the nearby places, one whose leader line crosses no obstacle or label
 * wins, then the one covering the fewest `avoid` points. The boxes are in request order.
 */
export function placeCallouts(
  requests: readonly CalloutRequest[],
  bounds: ChartBox,
  obstacles: readonly ChartBox[],
  avoid: readonly ChartPoint[] = [],
): ChartBox[] {
  const dots = requests.map(({ x, y }) => ({
    left: x - DOT_CLEARANCE,
    top: y - DOT_CLEARANCE,
    width: 2 * DOT_CLEARANCE,
    height: 2 * DOT_CLEARANCE,
  }))
  const placed: ChartBox[] = []
  for (const request of requests) {
    const blocked = [...obstacles, ...placed, ...dots]
    const place = (side: number, before: number, across: number, after: number) =>
      (side < 0 ? before : side > 0 ? after : across)
    let best: ChartBox | undefined
    let bestScore = Number.POSITIVE_INFINITY
    for (const gap of CALLOUT_GAPS) {
      for (const [horizontal, vertical] of CALLOUT_SIDES) {
        const box = boxInside(
          place(horizontal, request.x - gap - request.width, request.x - request.width / 2, request.x + gap),
          place(vertical, request.y - gap - request.height, request.y - request.height / 2, request.y + gap),
          request,
          bounds,
        )
        if (blocked.some((other) => overlaps(box, other))) {
          continue
        }
        // A crossed label matters more than any number of covered line points.
        const score = crossings(request, box, [...obstacles, ...placed]) * (avoid.length + 1) + covered(box, avoid)
        if (score < bestScore) {
          best = box
          bestScore = score
        }
      }
    }
    placed.push(best
      ?? searchForRoom(request, bounds, blocked)
      ?? boxInside(request.x + DOT_CLEARANCE, request.y - request.height, request, bounds))
  }
  return placed
}

/** Where the leader line from a dot meets its label: the label's nearest point. */
export function leaderEnd(anchor: ChartPoint, box: ChartBox): ChartPoint {
  return {
    x: clamp(anchor.x, box.left, box.left + box.width),
    y: clamp(anchor.y, box.top, box.top + box.height),
  }
}

/** The y of the straight segments through ascending `points` at `x`; null outside them. */
export function yAt(points: readonly ChartPoint[], x: number): number | null {
  const first = points[0]
  const last = points[points.length - 1]
  if (!first || !last || x < first.x || x > last.x) {
    return null
  }
  let low = 0
  let high = points.length - 1
  while (high - low > 1) {
    const middle = (low + high) >> 1
    if ((points[middle]?.x ?? x) <= x) {
      low = middle
    } else {
      high = middle
    }
  }
  const from = points[low] ?? first
  const to = points[high] ?? last
  return to.x === from.x ? from.y : from.y + ((to.y - from.y) * (x - from.x)) / (to.x - from.x)
}

/** A label's centre, and whether it fits there: wholly within its area and clear of the obstacles. */
export type Placement = ChartPoint & { fits: boolean }

/** The y of the top and bottom edges of an area at `x`. */
type Edges = (x: number) => readonly [number, number]

/**
 * The centre for a label of `size` in the area between two edges from `from` to `to`: where the room across its whole
 * width is largest and clear of the obstacles, `share` of the way down that room. Where nowhere is clear, the largest
 * room wins. Null for an empty range.
 */
function placeWithin(
  from: number,
  to: number,
  edges: Edges,
  size: Size,
  obstacles: readonly ChartBox[],
  share: number,
): Placement | null {
  if (!(from <= to)) {
    return null
  }
  const half = Math.min(size.width, to - from) / 2
  let best: ChartPoint | null = null
  let bestRoom = Number.NEGATIVE_INFINITY
  let bestClear = false
  for (let x = from + half; x <= to - half + 1e-6; x += SEARCH_STEP) {
    const samples = [-1, -0.5, 0, 0.5, 1].map((step) => edges(clamp(x + step * half, from, to)))
    const top = Math.max(...samples.map(([upper]) => upper))
    const bottom = Math.min(...samples.map(([, lower]) => lower))
    const room = bottom - top
    const y = room >= size.height
      ? clamp(top + room * share, top + size.height / 2, bottom - size.height / 2)
      : (top + bottom) / 2
    const box = { left: x - size.width / 2, top: y - size.height / 2, width: size.width, height: size.height }
    const clear = !obstacles.some((other) => overlaps(box, other))
    if ((clear && !bestClear) || (clear === bestClear && room > bestRoom)) {
      best = { x, y }
      bestRoom = room
      bestClear = clear
    }
  }
  return best && { ...best, fits: bestClear && bestRoom >= size.height && to - from >= size.width }
}

/** A label's place in the area between two lines, over the x range they share; null when they share none. */
export function placeBetween(
  a: readonly ChartPoint[],
  b: readonly ChartPoint[],
  size: Size,
  obstacles: readonly ChartBox[] = [],
  share = 0.5,
): Placement | null {
  const from = Math.max(a[0]?.x ?? Number.NaN, b[0]?.x ?? Number.NaN)
  const to = Math.min(a[a.length - 1]?.x ?? Number.NaN, b[b.length - 1]?.x ?? Number.NaN)
  const edges: Edges = (x) => {
    const first = yAt(a, x) ?? 0
    const second = yAt(b, x) ?? 0
    return [Math.min(first, second), Math.max(first, second)]
  }
  return placeWithin(from, to, edges, size, obstacles, share)
}

/** A label's place under every line, down to the level floor and within its x range. A line counts where it runs. */
export function placeBelow(
  lines: readonly (readonly ChartPoint[])[],
  floor: { from: number, to: number, y: number },
  size: Size,
  obstacles: readonly ChartBox[] = [],
  share = 0.5,
): Placement | null {
  const edges: Edges = (x) => [Math.max(...lines.map((line) => yAt(line, x) ?? 0)), floor.y]
  return placeWithin(floor.from, floor.to, edges, size, obstacles, share)
}

/** Gap between the hovered date (or its rings) and the label, in pixels. */
export const LABEL_GAP = 12

function clamp(value: number, low: number, high: number): number {
  return Math.min(Math.max(value, low), Math.max(low, high))
}

/**
 * Places the hover label so it follows the hovered date (FR-010): beside the band at the height of the rings, kept
 * inside the container. `x` and `ys` are the hovered date and its ring centres in container pixels.
 */
export function labelPosition(container: Size, label: Size, x: number, ys: number[]): LabelPlacement {
  const highest = ys.length > 0 ? Math.min(...ys) : container.height / 2
  const lowest = ys.length > 0 ? Math.max(...ys) : container.height / 2
  const maxTop = container.height - label.height
  const top = clamp((highest + lowest) / 2 - label.height / 2, 0, maxTop)
  if (x + LABEL_GAP + label.width <= container.width) {
    return { left: x + LABEL_GAP, top, side: 'right' }
  }
  if (x - LABEL_GAP - label.width >= 0) {
    return { left: x - LABEL_GAP - label.width, top, side: 'left' }
  }
  const left = clamp(x - label.width / 2, 0, container.width - label.width)
  const above = highest - LABEL_GAP - label.height
  return { left, top: above >= 0 ? above : clamp(lowest + LABEL_GAP, 0, maxTop), side: 'over' }
}
