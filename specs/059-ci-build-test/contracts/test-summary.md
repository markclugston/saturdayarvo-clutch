# Contract: Test Summary

## Command

`node .github/scripts/test-summary.mjs <suite-name> <format> <result-file>`

- `format`: `trx` or `junit`.
- Writes Markdown to stdout; the workflow appends it to `$GITHUB_STEP_SUMMARY` and echoes nothing else.
- Exit code 0 whenever it wrote a summary, including for failed tests and Not Run; non-zero only if it could not write one (bad arguments). Test outcome is reported by the suite's own step.
- Result file missing → Not Run section. Present but unreadable → a section saying the results could not be read, with the suite's step outcome as the authority.

## Output per suite

```text
## <suite-name> — <icon> <Passed | Failed | Not Run>
| Passed | Failed | Skipped | Total |
<counts>

<details><summary>Failed (n)</summary>   ← open by default, omitted when n = 0
  per failed test: <details><summary>❌ <test name></summary> message and stack trace in a fenced block </details>
</details>
<details><summary>All tests (n)</summary>
  table: Test | Status   (✅ Passed, ❌ Failed, ⏭️ Skipped), grouped by class or file
</details>
```

- Not Run: heading and the line "Did not run: an earlier step failed." No table.
- Test name: TRX `testName`; JUnit `classname › name`.
- Failure detail: TRX `ErrorInfo/Message` + `StackTrace`; JUnit `<failure>`/`<error>` `message` attribute + text.
- Counts come from the test entries, not the file's totals attribute, so they match what is listed (SC-005).

## Escaping

- Names and messages are untrusted text: `|`, `<`, `>`, `&` and backticks are escaped in table cells and summaries; failure detail goes in a fence longer than any backtick run it contains.
- Output above 900 KiB truncates the All Tests table with a line saying how many rows were left out; failed tests are never truncated.
