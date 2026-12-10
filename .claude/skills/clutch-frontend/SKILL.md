---
name: "clutch-frontend"
description: "Clutch React/TypeScript rules, frontend tests and quality gates (WEB-001). Use when planning, writing, testing or reviewing clutch-web code."
metadata:
  author: "saturdayarvo-clutch"
  governs: "WEB-001, ENG-001 (frontend)"
---

# Clutch Frontend

For visual design (tokens, layout, forms, themes, UI checklist) also load `clutch-ui-style`.

## Source of truth

The code defines the frontend conventions. Read it rather than restating it here; locations are
in `docs/code-map.md`.

| Concern | Authoritative implementation | Enforced by |
|---|---|---|
| Stack and versions, npm scripts | `src/clutch-web/package.json` | — |
| Compiler strictness | `src/clutch-web/tsconfig*.json` | `build` / `typecheck` scripts |
| `any`, `@ts-ignore`, `@ts-expect-error` without a description | `src/clutch-web/eslint.config.js` (typescript-eslint recommended) | `lint` script |
| Style tokens and class rules | `src/clutch-web/eslint-rules/clutch-style.js` | `lint` script |
| Data fetching and server state, API client, response validation, ProblemDetails handling | `src/clutch-web/src/lib/api/` and a sibling feature's `api.ts` and hooks | Component tests |
| Feature structure (components, `api.ts`, hooks, tests) | a sibling folder in `src/clutch-web/src/features/` | Review |
| UI primitives and variants | `src/clutch-web/src/components/ui/` | Component tests |
| %, $ and whole-number entry fields | `src/clutch-web/src/features/mortgages/FormattedNumberField.tsx` and its tests | Component tests |

Follow the nearest sibling's pattern. If the code and this skill disagree, raise it; do not pick a side.

## Rules no tool enforces (review)

The lint config has no React plugin, so review these:

- Function components and hooks only. Class components are prohibited, except approved error boundaries.
- Do not derive render state through `useEffect`.
- Remote data goes through the established server-state pattern, never ad-hoc fetch-and-store state.
- Stable keys are required for lists.
- `dangerouslySetInnerHTML` with untrusted content is prohibited.
- Validate data crossing trust boundaries at runtime, as the API client does. Generated types do not replace runtime validation.
- Data entry enforces every field rule in the UI and shows field errors, including those the server returns. It never replaces server validation (SEC-004).
- Navigation and file-selection controls are accessible buttons.
- New primitives come from shadcn/ui on Base UI, remapped to the tokens. Third-party UI registries require an independent security review (`clutch-security-review`).
- %, $ and whole-number entry controls reuse `FormattedNumberField` (WEB-001). Their component tests type and paste invalid characters, assert the field excludes them, then blur and assert the formatted text.
- Lists and tables follow `clutch-ui-style` §12 (`references/lists.md`), which names the reference implementation and the tests to add; it replaces the nearest-sibling pattern for lists. Any difference needs the user's explicit approval first (WEB-001).

## Testing

- Unit and component tests are required. Test user-visible behaviour, not implementation details.
- Critical user journeys require browser-level tests.
- Accessibility (WCAG 2.2 AA) is verified with automated checks where possible.

## Test cadence

Run from the frontend folder using the scripts in its `package.json`; read them rather than
assuming names. Add quiet reporter flags (`--reporter=dot` for Vitest, `--reporter=line` for Playwright).

| When | Run |
|---|---|
| After each task | `npx vitest related <changed files> --run --reporter=dot` |
| End of each phase | The typecheck, lint and unit test scripts, once each |
| Completion | All quality gates below, once |

- Before completion, don't rerun a gate unless code it covers changed since it last passed.
- Once the completion gates have run, any change (a gate fix, or the user's feedback after
  implementation) means every completion gate reruns on the final code, with the affected specs
  recomputed over the whole feature diff (ENG-001, `clutch-constitution-check` §4).
- Browser tests, the production build and the dependency audit run at completion, not per task.
- Browser tests are slow. Never run a whole browser suite (`test:e2e`, `test:e2e:integration`,
  `test:e2e:style-guide`). Always pass the spec files the feature changed or whose screens it
  touches (including screens that use a shared component it changed), and for `test:e2e:style-guide` also a `-g` filter on those screens' names. Run a whole suite only when the user asks.
- Choose the config by the spec, not by guess: a spec listed in `playwright.integration.config.ts`
  `testMatch` runs only with that config (Docker, real API); every other journey spec runs with
  `playwright.config.ts`, which ignores the integration specs. Playwright says nothing when a named
  spec is ignored and others still run, so check that every spec you named appears in the output.
  A named spec with no results is a failure, not a pass.
- When a change removes or renames an element, heading, label, landmark or navigation item, or
  moves a screen, search `e2e/` for its selectors (for example `getByRole(... name: 'X')`,
  `main h1`) and add every spec that uses them to the affected specs, whatever screen it is about.
- After a browser test fails and you fix it, rerun the failed tests (`--last-failed`) to confirm
  the fix, then rerun every completion gate as above.

## Quality gates (CI and completion)

Quiet output, failures only:

1. Lint script (typescript-eslint and the `clutch/style-tokens` rule)
2. Unit and component test script
3. Browser tests for the affected specs only (see Test cadence)
4. Build script. If it already runs the TypeScript compiler, skip the separate typecheck.
5. Dependency audit: `npm audit --omit=dev`

Never paste passing test lists or full logs into the chat. After any change once these gates have
run, rerun all of them on the final code, then report every result. Never report a gate as passed when it failed or
could not run.

A browser gate recorded as NOT RUN (for example an integration spec that needs Docker) blocks
completion (ENG-001). Run it, or ask the user; only their waiver, recorded in validation.md with
the spec names, lets the feature complete without it.
