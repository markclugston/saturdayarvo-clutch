# UI compliance checklist (style guide §11)

The gate for any UI work: plans reference this file, and the completion review records a result
for every item in the feature's `validation.md`. The
*Check* column says what validates each item: **Lint** (`npm run lint`), **Browser**
(`e2e/style-guide.spec.ts` and affected journey specs), **Component** (component tests) or
**Review** (no tool enforces it; record the evidence).

| Item | Check |
|---|---|
| [ ] Only tokens used: no raw colours, default palette, non-token radius, extra ring or shadow, or `dark:` colour | Lint |
| [ ] No borders or divider lines on layout containers (hairline utilities only); shadows only on floating elements, as `shadow-float` (§2) | Lint, Review |
| [ ] Transitions, durations and easing within the allowed set; `prefers-reduced-motion` respected | Lint, Browser |
| [ ] Surface hierarchy follows canvas, content, card, raised | Browser, Review |
| [ ] Built from existing primitives and variants; none restyled ad hoc | Review |
| [ ] Cards: built on `Card` with its own padding, headed by `CardHeader` (title at the top edge, subtitle under it, controls top right), no icon beside the title, sections 12px apart (§2) | Lint, Component, Review |
| [ ] Selection (row, column, day, tab) uses the `selected` tint, never an outline or border; the active navigation item is the `selected` tint, not the primary fill (§3, §5) | Review |
| [ ] Tab strips are a `nav` list of buttons with `aria-current` that scroll within themselves, so the page never scrolls sideways (§5) | Browser, Review |
| [ ] Charts: series use the `chart-*` token roles, faint horizontal guides and no boxed gridlines; series keep 3:1 and their text 4.5:1 against the card (§5) | Browser, Review |
| [ ] Stat cards (information boxes) follow `PayoffBoxes.tsx` (§5) | Review |
| [ ] Form fields use floating labels | Review |
| [ ] Labels, headings and button text use Title Case; helper, error and body text use sentence case | Review |
| [ ] %, $ and whole-number fields use the shared formatted field (invalid characters never displayed, formatted on blur) | Component |
| [ ] Numeric entry controls, and list and table numbers and currency amounts with their column headers, are right aligned (`text-right`, `tabular-nums`); other displayed values may be left aligned | Lint, Component, Review |
| [ ] Navigation expand/collapse behaviour unchanged unless an approved spec amends it | Browser |
| [ ] Dark theme has no pure black surface or pure white text | Browser |
| [ ] Both themes verified (screenshots) | Browser |
| [ ] WCAG 2.2 AA (axe) and contrast pass in both themes | Browser |
| [ ] Visible focus ring on every interactive element | Browser |
| [ ] Status not conveyed by colour alone | Review |
| [ ] `fg-muted` only for disabled text and decorative icons (§8) | Review |
| [ ] Accessibility needs no automated check covers are stated in the plan, with an added automated test where possible (§9) | Review |
| [ ] Lists: structure, column header, row lines, cells and footer match the Assets list (§12) | Component, Review |
| [ ] Lists: scroll through `usePinnedList`, header held, footers reached at the end (§12) | Component, Browser |
| [ ] Lists: edit and remove buttons, delete confirmation, and loading, error and empty states match (§12) | Component, Review |
| [ ] Lists: every difference from §12 has the user's explicit approval recorded in the plan | Review |

Any deviation requires an explicit justification in the plan and is rejected at review otherwise.
A list deviation also requires the user's explicit approval; justification alone is not enough.
