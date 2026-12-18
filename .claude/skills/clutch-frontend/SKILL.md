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
in `.specify/docs/code-index.md`.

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

Test first (ENG-001): for each task, write its tests and see them fail before writing the code, then
run the affected tests until they pass. A task is done only when the tests it names exist.

Run from the frontend folder using the scripts in its `package.json`; read them rather than
assuming names. Add quiet reporter flags (`--reporter=dot` for Vitest, `--reporter=line` for Playwright).

| When | Run |
|---|---|
| After each task | `npx vitest related <changed files> --run --reporter=dot` |
| End of each phase | `node scripts/affected-tests.mjs` (from the repository root) to see the plan; run its typecheck, lint and unit steps |
| Completion, and before every commit | `node scripts/affected-tests.mjs --run`, once, after the last change |

- The selector (ENG-001, `.specify/docs/code-index.md`) decides which browser specs and style-guide tests
  cover the functionality you changed, from the import graph and `scripts/affected-tests.json`. Don't
  pick specs by hand, and never drop one it plans. Add specs it cannot see (below), never fewer.
- A shared component, style, config, dependency or test helper change plans a startup check, not every
  screen using it: CI runs every suite on push. Don't widen it unless the user asks. After pushing such
  a change, check the CI run and fix what it finds.
- Read its "Why" lines. A plan that misses a screen your change affects means the map is wrong:
  fix `scripts/affected-tests.json` in the same change, don't just run the spec once.
- Its run records the exact tree it verified; the pre-commit hook refuses a commit of anything
  else. Any change after a run (a gate fix, the user's feedback) means running it again; it repeats
  only what that change can affect. `--full` repeats everything, only when the user asks.
- Change only layout or comments and it plans the build and lint alone. Don't add tests to that.
- A BLOCKED step (Docker down, port 5173 or 7180 taken by a dev server) is not a pass. Ask the user
  to free it, or for their explicit approval to `--waive <step>` for this commit, and report it.
- A new spec, feature folder or API area adds its entry to `scripts/affected-tests.json` in the
  same change (`--verify-map` fails otherwise, in CI too).
- When a change removes or renames an element, heading, label, landmark or navigation item, or
  changes where a screen opens (a default tab, a landing page), search `e2e/` for its selectors (for
  example `getByRole(... name: 'X')`, `main h1`, a bare `table`) and check every spec that uses
  them is in the plan; if one is not, add it to the map.
- A browser test that fails once and passes on retry is a defect: find the state it raced (a theme,
  a layout still settling) and make the test wait for it. Never ship past a flaky failure.
- After a browser test fails and you fix it, rerun the failed tests (`--last-failed`) to confirm
  the fix, then run the selector again.
- Never run a whole browser suite (`test:e2e`, `test:e2e:integration`, `test:e2e:style-guide`)
  unless the user asks: CI runs them.

## Quality gates (CI and completion)

Quiet output, failures only:

1. Lint script (typescript-eslint and the `clutch/style-tokens` rule)
2. Unit and component test script
3. Browser tests: the specs and style-guide tests the selector plans (see Test cadence)
4. Build script. If it already runs the TypeScript compiler, skip the separate typecheck.
5. Dependency audit: `npm audit --omit=dev`

Never paste passing test lists or full logs into the chat. After a change once these gates have
run, rerun the selector on the final code and the audit only if packages changed, then report the results. Never report a gate as passed when it failed or
could not run.

A browser gate recorded as NOT RUN (for example an integration spec that needs Docker) blocks
completion (ENG-001). Run it, or ask the user; only their waiver, recorded in validation.md with
the spec names, lets the feature complete without it.
