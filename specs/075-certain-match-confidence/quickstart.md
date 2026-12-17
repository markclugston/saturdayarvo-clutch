# Quickstart: Validate Certain Matches And Allocation Confidence

Prerequisites: Docker running (SQL Server fixture), repository root as the working directory.

## Selected checks (required before every commit, ENG-001)

```powershell
node scripts/affected-tests.mjs --run
```

## Focused runs while implementing

```powershell
dotnet test tests/Clutch.API.Tests --filter "FullyQualifiedName~Unit.Categorisation"
```

Covers certainty and the 13-month rule (User Story 1 scenarios 1–12, edge cases on direction, equal
dates and old conflicts), pipeline order and pass-on (FR-003, FR-004), step 3 date and history tokens,
leave-one-out history and match weighting (FR-010–FR-012), confidence rounding (FR-021: 0.934 → 93,
0.996 → 99), and the reference-history replay (SC-001–SC-003).

```powershell
dotnet test tests/Clutch.API.Tests --filter "FullyQualifiedName~Integration.Categorisation&Category=SqlServer"
```

Covers against SQL Server: re-evaluation when a key stops or becomes certain (User Story 1 scenario 13),
the daily age rule check (FR-007), confidence stored and updated (FR-023), audit text
([contracts/audit.md](contracts/audit.md)), the release migration work (FR-030, SC-005), and the full
relearn (User Story 4): one run per user, waiting behind an overdue run, other runs waiting behind it,
manual allocation during it, cancel at each phase and mid-batch (SC-007), restart (FR-049), every
non-manual row re-evaluated and no manual row changed (SC-006), and the `relearn` event on the stream.

```powershell
dotnet test tests/Clutch.API.Tests --filter "FullyQualifiedName~MetricDescriptionTests"
```

```powershell
npm --prefix src/clutch-web test -- src/features/budget
```

Covers [contracts/ui.md](contracts/ui.md): each Confidence cell kind, the manual icon's tooltip and
accessible name, Relearn button placement and states, Cancel hidden while cancelling, refetch on a
`relearn` event, and the end toast only for a run the page saw in progress.

```powershell
npm --prefix src/clutch-web run test:e2e:integration -- budget-review.spec.ts
```

Expected: a step 1 allocation shows "100%" and a manual one the icon (User Story 3); pressing Relearn shows
the indicator move through its phases, a second tab shows the same progress, and the button returns with
"Relearn Completed" (User Story 4 scenarios 1–3, 7, 8); a cancelled run shows "Cancelling", then
"Relearn Cancelled".

```powershell
npm --prefix src/clutch-web run test:e2e:style-guide
```

Expected: axe passes on the Budget page with the Confidence column and the relearn indicator, in both
themes.
