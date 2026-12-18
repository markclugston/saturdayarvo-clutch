# Quickstart: CI Build And Test

Prerequisites: Node 24, `gh` signed in to the repository, branch pushed to `origin`.

## 1. Summary script tests (local)

```powershell
node --test .github/scripts/test-summary.test.mjs
```

Expected: all pass; fixtures cover passed, failed (message and stack), skipped, missing file (Not Run), malformed file, and names with `|`, `<` and backticks.

## 2. Green run

```powershell
git push origin 059-ci-build-test
```

```powershell
gh run watch --exit-status (gh run list --branch 059-ci-build-test --limit 1 --json databaseId --jq '.[0].databaseId')
```

Expected: exit 0; exactly one run for the commit (`gh run list --commit <sha>` shows one); both jobs green.

```powershell
gh run view --log (gh run list --branch 059-ci-build-test --limit 1 --json databaseId --jq '.[0].databaseId') | Select-String 'Cleanup'
```

Expected: the cleanup step ran in both jobs. `gh run view <id> --json` shows no artifacts and `gh api repos/{owner}/{repo}/actions/runs/<id>/artifacts --jq .total_count` is 0 (SC-003).

## 3. Failure runs (on a throwaway branch, deleted afterwards)

- One deliberately failing test per suite → run fails; every suite still runs; the summary page lists each failure with message and stack trace (SC-002, SC-005); cleanup ran.
- A compile error in `Clutch.API` → run fails at the build step; API and real-API suites show Not Run; cleanup ran (FR-010, edge case).

Check with `gh run view <id> --log-failed` for failing step and test names (SC-004), and open the run's summary page from the pull request's checks (FR-009).
