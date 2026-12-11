# Layout and navigation (style guide §2–3)

Implementation: `app-shell.tsx`, `side-nav.tsx`, `content-panel.tsx`, `card.tsx` in
`src/clutch-web/src/components/ui/`. Read sizes, widths, padding and timings there.

## 2. Layout model

- Three nested surfaces: canvas (shell and navigation), content panel, cards; controls sit on `raised`. Each step is one tone change, applied by the primitives.
- Layout containers (navigation, panels, cards, table regions) MUST NOT have borders or divider lines. Exceptions, all inside a card, are the `hairline-t` / `hairline-b` utilities, `hairline-l` as the divider between side-by-side regions (nearest usage: `features/assets/CashFlowRules.tsx`), and focus rings. The `hairline` outline is only for a box that holds controls (`components/ui/tag-field.tsx`).
- Shadows are for floating elements only (popovers, dragged items, dialogs, toasts) and use `shadow-float`. Static panels MUST NOT have shadows.

### Cards (groups)

Every group of content on a page is a card, and every card has the same format. Reference
implementations: `features/dashboard/CashAtBankTab.tsx` (title and subtitle) and
`features/mortgages/LoanPayoffTimeline.tsx` (title, subtitle and a top-right control).

- A card MUST be the `Card` primitive. Never rebuild the surface with `rounded-card bg-card` and
  your own padding: the `clutch/style-tokens` lint rule rejects that outside `components/ui/`.
  Never override the card's padding.
- A titled card MUST head it with `CardHeader`: the title at the card's top edge, an optional
  subtitle directly under it, and any controls at the top right, level with the title's top.
  Never centre a title against a control, and never put a title in a row of its own above its
  subtitle.
- The title is the only heading style for a card (`CardTitle`, applied by `CardHeader`). Never
  enlarge, shrink or restyle it, and never add a decorative icon or badge beside it.
- Sections inside a display card are spaced 12px apart (`space-y-3` or `gap-3`). Form cards use
  `space-y-4`, as the existing form cards do.
- Figure boxes inside a card (a tinted panel with a round icon badge and its figures) use
  `rounded-card px-4 py-2` on their tint, as in `CashAtBankTab.tsx` and `PayoffBoxes.tsx`.

## 3. Navigation

- **Existing expand/collapse behaviour MUST be preserved** (triggers, persisted state, breakpoints, widths) unless an approved spec amends it. Specs 015 and 018 define the current behaviour; `side-nav.tsx` and `e2e/navigation.spec.ts` implement and test it.
- The navigation sits on `canvas`; its boundary with the content panel is the tone change alone.
- The active item uses the `selected` tint with `primary` text and heavier weight, never the solid `primary` fill reserved for primary buttons.
- Hover never expands the rail where it would cover content (WCAG 2.2 SC 1.4.13), and keyboard focus never expands it.
- Icons come from Lucide, in one consistent outline style.
- Group headings are written in Title Case; they may render all caps with the `uppercase` class.
