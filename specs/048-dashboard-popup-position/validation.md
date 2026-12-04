# Validation: Dashboard Popup Covers Hovered Point

**Date**: 2026-12-04

## Security Review (T004, SEC-003)

Separate pass over the full diff: placement arithmetic in `CashAtBankBalanceChart.tsx`, its tests, and
refreshed screenshot baselines.

| Check | Result |
|-------|--------|
| OWASP Top 10 | No findings: no new input, request, HTML injection or storage |
| Authentication and authorization | N/A: no endpoint or operation changed |
| Input validation (SEC-004) | N/A: no data entry or trust boundary |
| Secrets (SEC-002) | None added; the dashboard journey reuses the existing test password import |
| Sensitive data (SEC-003) | Panel shows the same amounts as before; nothing logged. Screenshots hold mock data only |
| Dependencies | None added or updated; `npm audit --omit=dev`: 0 vulnerabilities |
| Third-party UI code | None |

## UI Compliance Checklist (T005)

| Item | Result | Evidence |
|------|--------|----------|
| Only tokens used | Pass | Lint; no class changed |
| No borders or divider lines on layout containers | Pass | Lint; no markup changed |
| Transitions and reduced motion | Pass | Lint; no motion added |
| Surface hierarchy | Pass | Panel classes unchanged; style-guide tests |
| Existing primitives, none restyled | Pass | No class changed |
| Floating labels | N/A | No form field |
| Title Case | N/A | No text added |
| %, $ and whole-number fields | N/A | No entry field |
| Numeric right alignment | N/A | No entry control, list or table |
| Navigation behaviour unchanged | Pass | Navigation not touched |
| No pure black or white in dark theme | Pass | Style-guide dashboard states, Dark |
| Both themes verified (screenshots) | Pass | `dashboard-line-hover` and `dashboard-line-large` baselines refreshed and compared by eye (Light 1440, Dark 1024) |
| WCAG 2.2 AA and contrast | Pass | Style-guide dashboard states, both themes. 1.4.13: hoverable (component test), dismissable and persistent (existing tests) |
| Visible focus ring | Pass | Style-guide dashboard states |
| Status not by colour alone | N/A | No status added |
| Lists (four §12 items) | N/A | No list or table |

## Quickstart And Quality Gates (T006)

| Check | Result |
|-------|--------|
| New browser assertions before the change | Failed as expected (point outside panel) |
| `npm run lint` | Pass |
| `npm run test` | Pass: 2148 tests, 89 files |
| `npm run build` (includes `tsc -b`) | Pass; existing chunk-size warning |
| `npm audit --omit=dev` | Pass: 0 vulnerabilities |
| Integration `dashboard.spec.ts` | Pass |
| Style guide `-g dashboard` | Pass: 40 tests |
| Style guide screenshots, `dashboard-line*` | Pass: 12 tests, then 8 hover and large baselines regenerated |
| `navigation.spec.ts -g "lands on Dashboard"` | Pass |

Whole browser suites were not run (`clutch-frontend` test cadence), so quickstart's unfiltered
`test:e2e:style-guide` was replaced by the filtered runs above.
