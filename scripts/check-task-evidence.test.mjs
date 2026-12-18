import assert from 'node:assert/strict'
import { test } from 'node:test'
import { missingTestFiles } from './check-task-evidence.mjs'

const files = ['tests/Clutch.API.Tests/Integration/AgeRuleTests.cs', 'src/clutch-web/e2e/budget.spec.ts']

test('a ticked task whose test file exists passes', () => {
  assert.deepEqual(missingTestFiles('- [X] T014 Tests in `Integration/AgeRuleTests.cs`: x', files), [])
})

test('a ticked task whose test file is missing is reported with its ID', () => {
  assert.deepEqual(
    missingTestFiles('- [X] T046 Tests in `Integration/RelearnCancelTests.cs`: x', files),
    [{ task: 'T046', file: 'Integration/RelearnCancelTests.cs' }],
  )
})

test('an unticked task, and code or prose in backticks, are not checked', () => {
  assert.deepEqual(missingTestFiles('- [ ] T046 Tests in `Missing.test.tsx`\n- [X] T047 Use `Certainty.Of` in `Foo.cs`', files), [])
})
