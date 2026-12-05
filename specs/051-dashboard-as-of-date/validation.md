# Validation: Dashboard "As Of" Dates (051)

Date: 2026-12-05

## Quality Gates (ENG-001)

| Gate | Result |
|------|--------|
| `npm run lint` | Pass |
| `npm run typecheck` / `npm run build` | Pass |
| `npm run test` (93 files, 2225 tests) | Pass (before FR-006/FR-007; dashboard tests rerun after: Pass) |
| `test:e2e:style-guide -g dashboard` (64) | Pass; Net Position states rerun after FR-006/FR-007 (32): Pass |
| `test:e2e:integration e2e/dashboard.spec.ts` | Pass (rerun once port 7180 was free) |
| `npm audit --omit=dev` | 0 vulnerabilities |

## UI Compliance Checklist (WEB-001)

| Item | Result |
|------|--------|
| Only tokens used | Pass (lint) |
| No borders or dividers on layout containers | Pass (lint; none added) |
| Transitions within allowed set | Pass (none added) |
| Surface hierarchy | Pass (unchanged cards) |
| Built from primitives; none restyled ad hoc | Pass: new `CardDescription` primitive, `Card`/`CardTitle` reused |
| Floating labels | N/A (no fields) |
| Title Case headings; sentence case body | Pass: "Net Position", "Cash at Bank", "Cash at Bank Delta"; subtitle is description text |
| Formatted %/$ fields | N/A |
| Numeric alignment | N/A (no entry controls or lists) |
| Navigation behaviour unchanged | Pass |
| Dark theme: no pure black / white | Pass (browser) |
| Both themes verified | Pass (style-guide states Light and Dark) |
| WCAG 2.2 AA (axe) and contrast | Pass in both themes, subtitle asserted present (SC-003) |
| Focus ring | N/A (nothing interactive added) |
| Status not by colour alone | Pass (subtitle is neutral `fg-secondary`, no status colour) |
| Lists (§12), four items | N/A (no list changed) |

## ARC-001

Only the requested titles, subtitles, removal of the box month, padding and icon changed. No server change.
