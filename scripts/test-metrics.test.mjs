import assert from 'node:assert/strict'
import { mkdtempSync, readFileSync, writeFileSync } from 'node:fs'
import { tmpdir } from 'node:os'
import path from 'node:path'
import { test } from 'node:test'
import {
  appendRecords,
  estimateTokens,
  parseTestCounts,
  promptTokens,
  readPrompt,
  report,
  verifyChain,
} from './test-metrics.mjs'

const scratch = () => mkdtempSync(path.join(tmpdir(), 'clutch-metrics-'))

test('test counts come from vitest, Playwright, dotnet test and node --test output', () => {
  assert.deepEqual(parseTestCounts(' Test Files  3 passed (3)\n      Tests  41 passed | 2 skipped (43)\n'), { total: 43, passed: 41, failed: 0, skipped: 2 })
  assert.deepEqual(parseTestCounts(' Tests  1 failed | 9 passed (10)'), { total: 10, passed: 9, failed: 1, skipped: 0 })
  assert.deepEqual(parseTestCounts('  2 failed\n  1 skipped\n  17 passed (42.1s)\n'), { total: 20, passed: 17, failed: 2, skipped: 1 })
  assert.deepEqual(parseTestCounts('Passed!  - Failed:     0, Passed:   120, Skipped:     3, Total:   123, Duration: 9 s'), { total: 123, passed: 120, failed: 0, skipped: 3 })
  assert.deepEqual(parseTestCounts('Test summary: total: 50, failed: 1, succeeded: 48, skipped: 1, duration: 4.2s'), { total: 50, passed: 48, failed: 1, skipped: 1 })
  assert.deepEqual(parseTestCounts('# tests 12\n# suites 0\n# pass 11\n# fail 1\n# skipped 0\n'), { total: 12, passed: 11, failed: 1, skipped: 0 })
  // node --test's default reporter in a terminal-less run
  assert.deepEqual(parseTestCounts('ℹ tests 33\nℹ suites 0\nℹ pass 31\nℹ fail 2\nℹ cancelled 0\nℹ skipped 0\nℹ todo 0\n'), { total: 33, passed: 31, failed: 2, skipped: 0 })
})

test('a build or lint step has no test count', () => {
  assert.equal(parseTestCounts('Build succeeded.\n    0 Warning(s)\n'), null)
  assert.equal(parseTestCounts(''), null)
})

test('tokens are estimated at four characters each', () => {
  assert.equal(estimateTokens(''), 0)
  assert.equal(estimateTokens('abcde'), 2)
})

test('records are appended as a hash chain that verifies', () => {
  const file = path.join(scratch(), 'metrics.jsonl')
  appendRecords(file, [{ type: 'suite', step: 'web-unit' }, { type: 'run' }])
  appendRecords(file, [{ type: 'suite', step: 'dotnet-test' }])
  const records = readFileSync(file, 'utf8').trim().split('\n').map((line) => JSON.parse(line))
  assert.deepEqual(records.map((record) => record.seq), [1, 2, 3])
  assert.equal(records[0].prev, null)
  assert.equal(records[1].prev, records[0].hash)
  assert.equal(records[2].prev, records[1].hash)
  assert.deepEqual(verifyChain(file), { ok: true, count: 3 })
})

test('editing, deleting or reordering a written record breaks the chain', () => {
  const file = path.join(scratch(), 'metrics.jsonl')
  appendRecords(file, [{ type: 'suite', seconds: 10 }, { type: 'suite', seconds: 20 }, { type: 'suite', seconds: 30 }])
  const original = readFileSync(file, 'utf8')
  const lines = original.trim().split('\n')

  writeFileSync(file, original.replace('"seconds":20', '"seconds":2'))
  assert.equal(verifyChain(file).ok, false)
  assert.equal(verifyChain(file).brokenAt, 2)

  writeFileSync(file, `${[lines[0], lines[2]].join('\n')}\n`)
  assert.equal(verifyChain(file).brokenAt, 2)

  writeFileSync(file, `${[lines[1], lines[0], lines[2]].join('\n')}\n`)
  assert.equal(verifyChain(file).brokenAt, 1)
})

test('a broken chain is reported, and new records still link to the last line written', () => {
  const file = path.join(scratch(), 'metrics.jsonl')
  appendRecords(file, [{ type: 'suite' }])
  writeFileSync(file, readFileSync(file, 'utf8').replace('"suite"', '"edited"'))
  const [added] = appendRecords(file, [{ type: 'suite' }])
  assert.equal(added.seq, 2)
  assert.equal(verifyChain(file).brokenAt, 1)
})

test('prompt tokens add up each assistant message once, from the prompt start on', () => {
  const lines = [
    { type: 'assistant', timestamp: '2026-12-19T09:00:00Z', message: { id: 'old', usage: { input_tokens: 999, output_tokens: 999 } } },
    { type: 'user', timestamp: '2026-12-19T10:00:00Z', message: { role: 'user', content: 'run the tests' } },
    // A streamed message is written more than once with the same id: its last usage counts.
    { type: 'assistant', timestamp: '2026-12-19T10:00:05Z', message: { id: 'a', usage: { input_tokens: 10, output_tokens: 1, cache_read_input_tokens: 100, cache_creation_input_tokens: 50 } } },
    { type: 'assistant', timestamp: '2026-12-19T10:00:06Z', message: { id: 'a', usage: { input_tokens: 10, output_tokens: 40, cache_read_input_tokens: 100, cache_creation_input_tokens: 50 } } },
    { type: 'assistant', timestamp: '2026-12-19T10:01:00Z', message: { id: 'b', usage: { input_tokens: 5, output_tokens: 20, cache_read_input_tokens: 300 } } },
  ]
  const text = `${lines.map((line) => JSON.stringify(line)).join('\n')}\nnot json\n`
  assert.deepEqual(promptTokens(text, '2026-12-19T10:00:00Z'), {
    input: 15, output: 60, cacheRead: 400, cacheWrite: 50, total: 525, messages: 2,
  })
})

test('a prompt that has ended is not the current prompt', () => {
  const file = path.join(scratch(), 'prompt.json')
  assert.equal(readPrompt(file), null)
  writeFileSync(file, JSON.stringify({ promptId: 'p1', sessionId: 's1', startedAt: '2026-12-19T10:00:00Z' }))
  assert.equal(readPrompt(file).promptId, 'p1')
  writeFileSync(file, JSON.stringify({ promptId: 'p1', sessionId: 's1', startedAt: '2026-12-19T10:00:00Z', endedAt: '2026-12-19T10:05:00Z' }))
  assert.equal(readPrompt(file), null)
})

test('the report totals time, tests and tokens per suite and per prompt, and flags prompts running several suites', () => {
  const file = path.join(scratch(), 'metrics.jsonl')
  appendRecords(file, [
    { type: 'suite', promptId: 'p1', runId: 'r1', step: 'web-unit', outcome: 'PASSED', seconds: 12.5, tests: { total: 40, passed: 40, failed: 0, skipped: 0 }, printedTokens: 0 },
    { type: 'suite', promptId: 'p1', runId: 'r1', step: 'dotnet-test', outcome: 'FAILED', seconds: 60, tests: { total: 100, passed: 99, failed: 1, skipped: 0 }, printedTokens: 900 },
    { type: 'run', promptId: 'p1', runId: 'r1', seconds: 73 },
    { type: 'suite', promptId: 'p1', runId: 'r2', step: 'dotnet-test', outcome: 'PASSED', seconds: 58, tests: { total: 100, passed: 100, failed: 0, skipped: 0 }, printedTokens: 0 },
    { type: 'run', promptId: 'p1', runId: 'r2', seconds: 58 },
    { type: 'prompt', promptId: 'p1', command: '/speckit-implement', runs: 2, suites: 3, testSeconds: 130.5, tokens: { total: 250000 } },
  ])
  const text = report(file)
  assert.match(text, /chain intact, 6 records/)
  assert.match(text, /dotnet-test\s+2 runs\s+118\.0s\s+200 tests\s+1 failed/)
  assert.match(text, /web-unit\s+1 runs\s+12\.5s\s+40 tests/)
  assert.match(text, /p1 \/speckit-implement\s+2 runs\s+3 suites\s+130\.5s\s+250000 tokens\s+several suites/)
})
