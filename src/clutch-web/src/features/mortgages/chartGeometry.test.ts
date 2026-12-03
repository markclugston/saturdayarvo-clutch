import { describe, expect, it } from 'vitest'
import {
  areaPath,
  clientXToViewBox,
  LABEL_GAP,
  labelPosition,
  leaderEnd,
  monotonePath,
  nearestIndex,
  overlaps,
  placeBelow,
  placeBetween,
  placeCallouts,
  yAt,
  yearStepIndex,
  type ChartBox,
  type ChartPoint,
} from './chartGeometry'

describe('placeCallouts (043 FR-006)', () => {
  const bounds: ChartBox = { left: 72, top: 2, width: 526, height: 256 }
  const legend: ChartBox = { left: 186, top: 0, width: 414, height: 26 }
  const size = { width: 100, height: 42 }

  function expectReadable(anchors: ChartPoint[], placed: ChartBox[]) {
    expect(placed).toHaveLength(anchors.length)
    placed.forEach((box, index) => {
      expect(box.left).toBeGreaterThanOrEqual(bounds.left)
      expect(box.top).toBeGreaterThanOrEqual(bounds.top)
      expect(box.left + box.width).toBeLessThanOrEqual(bounds.left + bounds.width)
      expect(box.top + box.height).toBeLessThanOrEqual(bounds.top + bounds.height)
      expect(overlaps(box, legend)).toBe(false)
      for (const other of placed.slice(index + 1)) {
        expect(overlaps(box, other)).toBe(false)
      }
      // No label hides a dot.
      for (const anchor of anchors) {
        expect(overlaps(box, { left: anchor.x - 4, top: anchor.y - 4, width: 8, height: 8 })).toBe(false)
      }
    })
  }

  const place = (anchors: ChartPoint[]) =>
    placeCallouts(anchors.map((anchor) => ({ ...anchor, ...size })), bounds, [legend])

  it.each([
    ['the chart\'s four corners', [{ x: 70, y: 30 }, { x: 580, y: 30 }, { x: 70, y: 260 }, { x: 580, y: 260 }]],
    ['points close together', [{ x: 300, y: 150 }, { x: 310, y: 155 }, { x: 320, y: 160 }, { x: 305, y: 145 }]],
    ['one shared point', [{ x: 400, y: 214 }, { x: 400, y: 214 }]],
    ['a negative balance at the bottom of the axis', [{ x: 70, y: 76 }, { x: 78, y: 260 }, { x: 90, y: 258 }, { x: 580, y: 214 }]],
    ['points under the legend', [{ x: 560, y: 30 }, { x: 420, y: 34 }, { x: 300, y: 30 }]],
  ])('keeps labels inside the chart and apart for %s', (_, anchors) => {
    expectReadable(anchors, place(anchors))
  })

  it('keeps off the points it is asked to avoid when it can', () => {
    // A level line to the right of the anchor and above it; below is clear.
    const avoid = Array.from({ length: 60 }, (_, index) => ({ x: 200 + index * 4, y: 150 }))
    const [box] = placeCallouts([{ x: 300, y: 150, ...size }], bounds, [legend], avoid)

    expect(avoid.some((point) => overlaps(box as ChartBox, { left: point.x, top: point.y, width: 0.1, height: 0.1 }))).toBe(false)
  })

  it('keeps the leader line off the obstacles when it can', () => {
    // Beside the dot, above and to the right, so the preferred place would draw the leader across it.
    const annotation: ChartBox = { left: 304, top: 120, width: 80, height: 26 }
    const anchor = { x: 300, y: 150 }
    const [box] = placeCallouts([{ ...anchor, ...size }], bounds, [annotation])
    const end = leaderEnd(anchor, box as ChartBox)

    for (let step = 0; step <= 20; step += 1) {
      const x = anchor.x + ((end.x - anchor.x) * step) / 20
      const y = anchor.y + ((end.y - anchor.y) * step) / 20
      expect(overlaps(annotation, { left: x, top: y, width: 0.1, height: 0.1 })).toBe(false)
    }
  })

  it('stays inside bounds that have no clear room', () => {
    const small: ChartBox = { left: 0, top: 0, width: 110, height: 50 }
    const [first, second] = placeCallouts([{ x: 10, y: 10, ...size }, { x: 20, y: 20, ...size }], small, [])

    for (const box of [first, second]) {
      expect(box?.left).toBeGreaterThanOrEqual(0)
      expect((box?.left ?? 0) + (box?.width ?? 0)).toBeLessThanOrEqual(110)
    }
  })
})

describe('leaderEnd', () => {
  const box: ChartBox = { left: 100, top: 100, width: 80, height: 40 }

  it('ends at the point of the label nearest the dot', () => {
    expect(leaderEnd({ x: 90, y: 160 }, box)).toEqual({ x: 100, y: 140 })
    expect(leaderEnd({ x: 130, y: 60 }, box)).toEqual({ x: 130, y: 100 })
    expect(leaderEnd({ x: 220, y: 120 }, box)).toEqual({ x: 180, y: 120 })
  })
})

describe('yAt', () => {
  const line: ChartPoint[] = [{ x: 0, y: 0 }, { x: 10, y: 20 }, { x: 30, y: 40 }]

  it('interpolates between points and is null outside them', () => {
    expect(yAt(line, 0)).toBe(0)
    expect(yAt(line, 5)).toBe(10)
    expect(yAt(line, 20)).toBe(30)
    expect(yAt(line, 30)).toBe(40)
    expect(yAt(line, -1)).toBeNull()
    expect(yAt(line, 31)).toBeNull()
    expect(yAt([], 0)).toBeNull()
  })
})

describe('placeBetween (043 FR-007)', () => {
  const size = { width: 80, height: 30 }
  const upper: ChartPoint[] = [{ x: 0, y: 0 }, { x: 400, y: 200 }]
  // Meets the upper line at x 0, falls to y 200 at x 200 and stays there.
  const lower: ChartPoint[] = [{ x: 0, y: 0 }, { x: 200, y: 200 }, { x: 400, y: 200 }]

  it('centres the label where the lines are furthest apart, clear of both', () => {
    const spot = placeBetween(upper, lower, size) as ChartPoint
    for (const x of [spot.x - 40, spot.x, spot.x + 40]) {
      expect(spot.y - 15).toBeGreaterThan(yAt(upper, x) as number)
      expect(spot.y + 15).toBeLessThan(yAt(lower, x) as number)
    }
  })

  it('sits the asked share of the way down the gap', () => {
    const middle = placeBetween(upper, lower, size) as ChartPoint
    const higher = placeBetween(upper, lower, size, [], 0.38) as ChartPoint

    expect(higher.x).toBe(middle.x)
    expect(higher.y).toBeLessThan(middle.y)
  })

  it('moves clear of the obstacles, or keeps the widest gap when nowhere is clear', () => {
    const open = placeBetween(upper, lower, size) as ChartPoint
    const taken: ChartBox = { left: open.x - 5, top: open.y - 5, width: 10, height: 10 }
    const moved = placeBetween(upper, lower, size, [taken]) as ChartPoint

    expect(overlaps({ left: moved.x - 40, top: moved.y - 15, ...size }, taken)).toBe(false)
    expect(placeBetween(upper, lower, size, [{ left: -10, top: -10, width: 500, height: 300 }]))
      .toEqual({ ...open, fits: false })
  })

  it('says whether the label fits: wide enough, tall enough and clear', () => {
    expect(placeBetween(upper, lower, size)?.fits).toBe(true)
    // Shared by too little width.
    expect(placeBetween(upper, [{ x: 0, y: 0 }, { x: 40, y: 200 }], size)?.fits).toBe(false)
    // Too close together all along.
    expect(placeBetween(upper, [{ x: 0, y: 10 }, { x: 400, y: 210 }], size)?.fits).toBe(false)
  })

  it('works whichever line is above', () => {
    expect(placeBetween(lower, upper, size)).toEqual(placeBetween(upper, lower, size))
  })

  it('is still inside the shared range when there is no room, and null without two lines', () => {
    const spot = placeBetween(upper, [{ x: 0, y: 1 }, { x: 40, y: 21 }], size) as ChartPoint
    expect(spot.x).toBeGreaterThanOrEqual(0)
    expect(spot.x).toBeLessThanOrEqual(40)
    expect(placeBetween(upper, [], size)).toBeNull()
  })
})

describe('placeBelow (043 FR-007)', () => {
  const size = { width: 80, height: 30 }
  const floor = { from: 0, to: 400, y: 200 }
  const falling: ChartPoint[] = [{ x: 0, y: 0 }, { x: 400, y: 200 }]
  // Ends half way, below the falling line.
  const short: ChartPoint[] = [{ x: 0, y: 0 }, { x: 200, y: 150 }]

  it('centres the label under every line, inside the range and above the floor', () => {
    const spot = placeBelow([falling, short], floor, size)

    expect(spot?.fits).toBe(true)
    const { x, y } = spot as ChartPoint
    expect(x - 40).toBeGreaterThanOrEqual(0)
    expect(x + 40).toBeLessThanOrEqual(400)
    expect(y + 15).toBeLessThanOrEqual(200)
    for (const at of [x - 40, x, x + 40]) {
      for (const line of [falling, short]) {
        expect(y - 15).toBeGreaterThanOrEqual(yAt(line, at) ?? 0)
      }
    }
  })

  it('moves clear of the obstacles, and says when nowhere holds the label', () => {
    const open = placeBelow([falling], floor, size) as ChartPoint
    const taken: ChartBox = { left: open.x - 5, top: open.y - 5, width: 10, height: 10 }
    const moved = placeBelow([falling], floor, size, [taken])

    expect(moved?.fits).toBe(true)
    expect(overlaps({ left: (moved?.x ?? 0) - 40, top: (moved?.y ?? 0) - 15, ...size }, taken)).toBe(false)
    expect(placeBelow([falling], { ...floor, y: 20 }, size)?.fits).toBe(false)
  })
})

type Segment = { c1: ChartPoint, c2: ChartPoint, end: ChartPoint }

/** Parses `M x,y C x,y x,y x,y …` (and `L x,y`) into the start point and its segments. */
function parse(path: string): { start: ChartPoint, segments: Segment[], rest: string } {
  const tokens = path.trim().split(/\s+/)
  const pair = (token: string | undefined): ChartPoint => {
    const [x, y] = (token ?? '').split(',').map(Number)
    return { x: x ?? Number.NaN, y: y ?? Number.NaN }
  }
  expect(tokens[0]).toBe('M')
  const start = pair(tokens[1])
  const segments: Segment[] = []
  let index = 2
  while (tokens[index] === 'C' || tokens[index] === 'L') {
    if (tokens[index] === 'C') {
      segments.push({ c1: pair(tokens[index + 1]), c2: pair(tokens[index + 2]), end: pair(tokens[index + 3]) })
      index += 4
    } else {
      const end = pair(tokens[index + 1])
      if (tokens[index + 2] === 'Z' || tokens[index + 2] === 'L') {
        break
      }
      segments.push({ c1: end, c2: end, end })
      index += 2
    }
  }
  return { start, segments, rest: tokens.slice(index).join(' ') }
}

const falling: ChartPoint[] = [
  { x: 70, y: 30 }, { x: 100, y: 40 }, { x: 110, y: 120 }, { x: 300, y: 125 }, { x: 320, y: 125 }, { x: 580, y: 260 },
]
const wiggly: ChartPoint[] = [
  { x: 70, y: 100 }, { x: 90, y: 60 }, { x: 130, y: 200 }, { x: 140, y: 190 }, { x: 200, y: 260 }, { x: 260, y: 40 },
]

describe('monotonePath', () => {
  it('passes through every point, in order', () => {
    for (const points of [falling, wiggly]) {
      const { start, segments } = parse(monotonePath(points))
      expect([start, ...segments.map((segment) => segment.end)]).toEqual(points)
    }
  })

  it('never places a control point outside the y range of its two neighbouring points (FR-005)', () => {
    for (const points of [falling, wiggly]) {
      const { segments } = parse(monotonePath(points))
      segments.forEach((segment, index) => {
        const from = points[index] ?? { x: 0, y: 0 }
        const to = points[index + 1] ?? { x: 0, y: 0 }
        const low = Math.min(from.y, to.y) - 1e-9
        const high = Math.max(from.y, to.y) + 1e-9
        for (const control of [segment.c1, segment.c2]) {
          expect(control.y).toBeGreaterThanOrEqual(low)
          expect(control.y).toBeLessThanOrEqual(high)
          expect(control.x).toBeGreaterThanOrEqual(from.x - 1e-9)
          expect(control.x).toBeLessThanOrEqual(to.x + 1e-9)
        }
      })
    }
  })

  it('is flat between two equal balances', () => {
    const { segments } = parse(monotonePath(falling))
    expect(segments[3]?.c1.y).toBe(125)
    expect(segments[3]?.c2.y).toBe(125)
  })

  it('draws a move for one point and a straight line for two', () => {
    expect(monotonePath([{ x: 70, y: 30 }])).toBe('M 70,30')
    expect(monotonePath([{ x: 70, y: 30 }, { x: 580, y: 260 }])).toBe('M 70,30 L 580,260')
    expect(monotonePath([])).toBe('')
  })
})

describe('areaPath', () => {
  it('closes the line down to y($0) and back to the start', () => {
    const line = monotonePath(falling)
    expect(areaPath(falling, 260)).toBe(`${line} L 580,260 L 70,260 Z`)
  })

  it('carries on along a second line from where the first ends, as one area', () => {
    const first = falling.slice(0, 3)
    const second = falling.slice(2)
    const secondSegments = monotonePath(second).replace(/^M \S+ /, '')

    expect(areaPath(first, 260, second)).toBe(`${monotonePath(first)} ${secondSegments} L 580,260 L 70,260 Z`)
    // A second line of one point or none adds nothing.
    expect(areaPath(first, 260, [])).toBe(areaPath(first, 260))
    expect(areaPath(first, 260, [first[2] as ChartPoint])).toBe(areaPath(first, 260))
  })

  it('fills above and below $0 for negative balances', () => {
    const points = [{ x: 70, y: 100 }, { x: 200, y: 240 }, { x: 300, y: 250 }]
    const area = areaPath(points, 220)
    const { start, segments, rest } = parse(area)
    expect(start).toEqual(points[0])
    expect(segments.map((segment) => segment.end)).toEqual(points.slice(1))
    expect(rest).toBe('L 300,220 L 70,220 Z')
  })

  it('is empty for fewer than two points', () => {
    expect(areaPath([{ x: 70, y: 30 }], 260)).toBe('')
  })
})

describe('nearestIndex', () => {
  const xs = [70, 100, 130, 200, 580]

  it('finds the nearest x by binary search', () => {
    expect(nearestIndex(xs, 70)).toBe(0)
    expect(nearestIndex(xs, 84)).toBe(0)
    expect(nearestIndex(xs, 86)).toBe(1)
    expect(nearestIndex(xs, 170)).toBe(3)
    expect(nearestIndex(xs, 579)).toBe(4)
  })

  it('gives ties to the earlier date', () => {
    expect(nearestIndex(xs, 85)).toBe(0)
    expect(nearestIndex(xs, 165)).toBe(2)
  })

  it('clamps outside the plot', () => {
    expect(nearestIndex(xs, -50)).toBe(0)
    expect(nearestIndex(xs, 900)).toBe(4)
    expect(nearestIndex([], 100)).toBe(-1)
  })
})

describe('yearStepIndex', () => {
  const monthly = Array.from({ length: 37 }, (_, index) => {
    const month = 10 + index
    return `${2023 + Math.floor(month / 12)}-${String((month % 12) + 1).padStart(2, '0')}-29`
  })

  it('moves to the plotted date nearest one calendar year later or earlier', () => {
    expect(monthly[0]).toBe('2023-11-29')
    expect(monthly[yearStepIndex(monthly, 0, 1)]).toBe('2024-11-29')
    expect(monthly[yearStepIndex(monthly, 14, -1)]).toBe('2024-01-29')
  })

  it('moves at least one date when dates are more than a year apart', () => {
    const sparse = ['2020-01-01', '2023-01-01', '2026-01-01']
    expect(yearStepIndex(sparse, 0, 1)).toBe(1)
    expect(yearStepIndex(sparse, 2, -1)).toBe(1)
  })

  it('stops at the first and last dates', () => {
    expect(yearStepIndex(monthly, 30, 1)).toBe(36)
    expect(yearStepIndex(monthly, 36, 1)).toBe(36)
    expect(yearStepIndex(monthly, 5, -1)).toBe(0)
    expect(yearStepIndex(monthly, 0, -1)).toBe(0)
  })

  it('handles 29 February', () => {
    const dates = ['2024-02-29', '2024-08-29', '2025-02-28', '2025-03-01']
    expect(yearStepIndex(dates, 0, 1)).toBe(2)
  })
})

describe('clientXToViewBox', () => {
  const viewBox = { width: 600, height: 300 }

  it('scales clientX into viewBox units', () => {
    const rect = { left: 100, width: 1200, height: 600 }
    expect(clientXToViewBox(100, rect, viewBox)).toBe(0)
    expect(clientXToViewBox(700, rect, viewBox)).toBe(300)
    expect(clientXToViewBox(1300, rect, viewBox)).toBe(600)
  })

  it('accounts for xMidYMid meet letterboxing when the box is wider than the viewBox', () => {
    // Height limits the scale to 1; 200px of empty space sits either side.
    const rect = { left: 0, width: 1000, height: 300 }
    expect(clientXToViewBox(200, rect, viewBox)).toBe(0)
    expect(clientXToViewBox(800, rect, viewBox)).toBe(600)
  })

  it('accounts for a box taller than the viewBox', () => {
    const rect = { left: 10, width: 300, height: 600 }
    expect(clientXToViewBox(160, rect, viewBox)).toBe(300)
  })
})

describe('labelPosition', () => {
  const container = { width: 600, height: 300 }
  const label = { width: 180, height: 60 }

  it('sits to the right of the date, centred on the rings', () => {
    expect(labelPosition(container, label, 100, [80, 160])).toEqual({ left: 112, top: 90, side: 'right' })
  })

  it('moves to the left of the date when the right has no room', () => {
    expect(labelPosition(container, label, 500, [150])).toEqual({ left: 308, top: 120, side: 'left' })
  })

  it('follows the date at every x, never jumping to the far side', () => {
    for (let x = 0; x <= 600; x += 10) {
      const { left, side } = labelPosition(container, label, x, [150])
      const gap = side === 'right' ? left - x : x - (left + label.width)
      expect(gap).toBe(LABEL_GAP)
    }
  })

  it('stays inside the container vertically', () => {
    expect(labelPosition(container, label, 100, [5]).top).toBe(0)
    expect(labelPosition(container, label, 100, [298]).top).toBe(240)
  })

  it('overlaps the date above the rings when neither side has room', () => {
    const narrow = { width: 280, height: 300 }
    expect(labelPosition(narrow, label, 140, [200, 220])).toEqual({ left: 50, top: 128, side: 'over' })
  })

  it('overlaps the date below the rings when there is no room above', () => {
    const narrow = { width: 280, height: 300 }
    expect(labelPosition(narrow, label, 140, [30, 40])).toEqual({ left: 50, top: 52, side: 'over' })
  })
})
