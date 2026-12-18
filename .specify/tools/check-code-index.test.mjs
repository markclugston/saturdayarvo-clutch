import assert from 'node:assert/strict'
import { test } from 'node:test'
import { indexProblems } from './check-code-index.mjs'

const files = [
  'src/Clutch.API/Application/Budget/AllocationService.cs',
  'src/Clutch.API/Application/Imports/ImportMetrics.cs',
  'src/clutch-web/src/features/budget/BudgetPage.tsx',
  'src/clutch-web/src/test/importDateSamples.json',
  'src/clutch-web/eslint.config.js',
  'README.md',
]
const row = (cell) => `| x | ${cell} |\n`
const allAreas = row('`src/Clutch.API/Application/Budget/`; `src/Clutch.API/Application/Imports/`; `src/clutch-web/src/features/budget/`')

test('an index whose paths exist and that names every area passes', () => {
  const text = allAreas + row('`src/Clutch.API/Application/Imports/ImportMetrics.cs`, `README.md`; `src/clutch-web/src/test/*Samples.json`')
  assert.deepEqual(indexProblems(text, files), [])
})

test('a full path that no longer exists is reported', () => {
  assert.deepEqual(indexProblems(allAreas + row('`src/Clutch.API/Application/Budget/Gone.cs`'), files), [
    '`src/Clutch.API/Application/Budget/Gone.cs` does not exist',
  ])
})

test('a path that does not start at the repository root is reported', () => {
  assert.deepEqual(indexProblems(allAreas + row('`Application/Imports/ImportMetrics.cs`'), files), [
    '`Application/Imports/ImportMetrics.cs` is not a full path from the repository root',
  ])
})

test('a bare file name that matches no file is reported', () => {
  assert.deepEqual(indexProblems(allAreas + row('`BudgetPage.tsx`, `Missing.tsx`'), files), ['`Missing.tsx` matches no file'])
})

test('a glob or <Area> placeholder needs only its folder to exist', () => {
  const text = allAreas + row('`src/Clutch.API/Application/<Area>/`; `src/clutch-web/src/test/*Samples.json`; `src/nowhere/<Area>/`')
  assert.deepEqual(indexProblems(text, files), ['`src/nowhere/<Area>/` does not exist'])
})

test('an area folder the index never points into is reported', () => {
  const text = row('`src/Clutch.API/Application/Imports/ImportMetrics.cs`')
  assert.deepEqual(indexProblems(text, files), [
    'area src/Clutch.API/Application/Budget/ has no entry in the code index',
    'area src/clutch-web/src/features/budget/ has no entry in the code index',
  ])
})

test('routes, lint rule names, code and the .slnx mention are not paths', () => {
  const text = allAreas + row('`GET /api/dashboard/properties`, `/api/budget-review`, `clutch/style-tokens`, `cn`, `Certainty.Of`, the `.slnx` file')
  assert.deepEqual(indexProblems(text, files), [])
})
