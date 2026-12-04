# UI Contract: Hover Panel Position

Behaviour is in [spec.md](../spec.md) (FR-001..FR-005). This file fixes the shape.

## Panel (`CashAtBankBalanceChart`, `role="tooltip"`)

Coordinates are relative to the chart frame (`ref={frame}`, the panel's offset parent), measured when the panel shows and whenever `shown` or the point's `y` changes.

| Value | Source |
|-------|--------|
| Point x | hovered or focused month column's left (`shown.left`) + column `offsetWidth / 2` (the point is `cx="50%"`) |
| Point y | `points[shown.index]` |
| `left` | `clamp(pointX − panel.offsetWidth / 2, 0, frame.clientWidth − panel.offsetWidth)` |
| `top` | `clamp(pointY − panel.offsetHeight / 2, 0, frame.clientHeight − panel.offsetHeight)` |

- The panel is always wider and taller than the point (`r="4"`), and the point always lies inside the frame, so the clamped panel still covers the point (FR-002).
- Pointer events stay enabled on the panel: while the pointer is over it, no month receives `pointerenter`, so the panel holds (FR-003).
- Unchanged: content (month, total), classes, `z-10`, `max-w-full`, `id`, `aria-describedby`, focus, Escape, scroll and pointer-leave closing.
