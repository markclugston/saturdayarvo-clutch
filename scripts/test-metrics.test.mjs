import assert from 'node:assert/strict'
import { existsSync, mkdtempSync, readFileSync, writeFileSync } from 'node:fs'
import { tmpdir } from 'node:os'
import path from 'node:path'
import { test } from 'node:test'
import {
  appendRecord,
  closePrompt,
  openPrompt,
  parseTestCounts,
  promptTokens,
  readRecords,
  report,
  startRun,
  suiteName,
  verifyChain,
} from './test-metrics.mjs'

const scratch = () => {
  const directory = mkdtempSync(path.join(tmpdir(), 'clutch-metrics-'))
  return {
    metricsFile: path.join(directory, 'test-runs.jsonl'),
    promptFile: path.join(directory, 'prompt.json'),
    transcript: path.join(directory, 'transcript.jsonl'),
  }
}
const step = (id) => ({ id, label: id, command: 'node', args: [] })
const DOTNET = 'Passed!  - Failed:     1, Passed:    99, Skipped:     0, Total:   100, Duration: 9 s'
const VITEST = '      Tests  40 passed (40)'

test('test counts come from vitest, Playwright, dotnet test and node --test output', () => {
  assert.deepEqual(parseTestCounts(' Test Files  3 passed (3)\n      Tests  41 passed | 2 skipped (43)\n'), { tests: 43, passed: 41, failed: 0, skipped: 2 })
  assert.deepEqual(parseTestCounts(' Tests  1 failed | 9 passed (10)'), { tests: 10, passed: 9, failed: 1, skipped: 0 })
  assert.deepEqual(parseTestCounts('  2 failed\n  1 skipped\n  17 passed (42.1s)\n'), { tests: 20, passed: 17, failed: 2, skipped: 1 })
  assert.deepEqual(parseTestCounts('Passed!  - Failed:     0, Passed:   120, Skipped:     3, Total:   123, Duration: 9 s'), { tests: 123, passed: 120, failed: 0, skipped: 3 })
  assert.deepEqual(parseTestCounts('Test summary: total: 50, failed: 1, succeeded: 48, skipped: 1, duration: 4.2s'), { tests: 50, passed: 48, failed: 1, skipped: 1 })
  assert.deepEqual(parseTestCounts('# tests 12\n# suites 0\n# pass 11\n# fail 1\n# skipped 0\n'), { tests: 12, passed: 11, failed: 1, skipped: 0 })
  assert.deepEqual(parseTestCounts('ℹ tests 33\nℹ suites 0\nℹ pass 31\nℹ fail 2\nℹ cancelled 0\nℹ skipped 0\nℹ todo 0\n'), { tests: 33, passed: 31, failed: 2, skipped: 0 })
  assert.equal(parseTestCounts('Build succeeded.\n'), null)
})

test('only test suites are recorded, under readable names; builds, lint and checks are not', () => {
  assert.equal(suiteName('dotnet-test'), 'API tests')
  assert.equal(suiteName('web-unit'), 'UI unit tests')
  assert.equal(suiteName('mocked-e2e'), 'UI browser tests (mocked API)')
  assert.equal(suiteName('integration-e2e'), 'UI browser tests (real API)')
  assert.equal(suiteName('style-guide'), 'Style guide tests')
  assert.equal(suiteName('script-tests'), 'Script tests')
  for (const id of ['web-build', 'web-lint', 'dotnet-build', 'verify-map', 'code-index', 'agent-config', 'spec-artifacts', 'task-evidence', 'npm-audit', 'dotnet-audit']) {
    assert.equal(suiteName(id), null, id)
  }
})

test('a run outside any prompt writes one record holding its test suites', () => {
  const files = scratch()
  const run = startRun(files)
  run.suite({ step: step('web-build'), outcome: 'PASSED', startedAt: '2026-12-19T10:00:00Z', seconds: 30, output: '' })
  run.suite({ step: step('dotnet-test'), outcome: 'FAILED', startedAt: '2026-12-19T10:00:30Z', seconds: 60.04, output: DOTNET })
  run.suite({ step: step('web-unit'), outcome: 'PASSED', startedAt: '2026-12-19T10:01:30Z', seconds: 12.5, output: VITEST })
  run.finish()
  const [record] = readRecords(files.metricsFile)
  assert.match(record.date, /^\d{4}-\d{2}-\d{2}$/)
  assert.match(record.time, /^\d{2}:\d{2}:\d{2}$/)
  const { date, time, suites, prev, hash, ...totals } = record
  assert.deepEqual(totals, { request: null, runs: 1, seconds: 72.5, tests: 140, passed: 139, failed: 1, skipped: 0, tokens: null })
  assert.deepEqual(suites.map(({ time: at, ...rest }) => rest), [
    { suite: 'API tests', outcome: 'FAILED', seconds: 60, tests: 100, passed: 99, failed: 1, skipped: 0 },
    { suite: 'UI unit tests', outcome: 'PASSED', seconds: 12.5, tests: 40, passed: 40, failed: 0, skipped: 0 },
  ])
  assert.match(suites[0].time, /^\d{2}:\d{2}:\d{2}$/)
})

test('a run with no test suites writes nothing', () => {
  const files = scratch()
  const run = startRun(files)
  run.suite({ step: step('verify-map'), outcome: 'PASSED', startedAt: '2026-12-19T10:00:00Z', seconds: 1, output: '' })
  run.finish()
  assert.equal(existsSync(files.metricsFile), false)
})

test('every run in one prompt lands in one record, with the tokens the prompt used', () => {
  const files = scratch()
  openPrompt(files, { session_id: 'abc', prompt: '/speckit-implement 076', transcript_path: files.transcript })
  const started = JSON.parse(readFileSync(files.promptFile, 'utf8')).startedAt
  for (const [id, output] of [['dotnet-test', DOTNET], ['web-unit', VITEST]]) {
    const run = startRun(files)
    run.suite({ step: step(id), outcome: 'PASSED', startedAt: started, seconds: 10, output })
    run.finish()
  }
  assert.equal(existsSync(files.metricsFile), false, 'nothing is written until the prompt ends')
  const later = new Date(Date.parse(started) + 1000).toISOString()
  writeFileSync(files.transcript, [
    { type: 'assistant', timestamp: '2000-01-01T00:00:00Z', message: { id: 'before', usage: { input_tokens: 999 } } },
    { type: 'assistant', timestamp: later, message: { id: 'a', usage: { input_tokens: 10, output_tokens: 5, cache_read_input_tokens: 85 } } },
  ].map((line) => JSON.stringify(line)).join('\n'))
  closePrompt(files, {})
  const [record] = readRecords(files.metricsFile)
  assert.equal(record.request, '/speckit-implement')
  assert.equal(record.runs, 2)
  assert.equal(record.tokens, 100)
  assert.deepEqual(record.suites.map((suite) => suite.suite), ['API tests', 'UI unit tests'])
})

test('a prompt that ran no tests writes nothing', () => {
  const files = scratch()
  openPrompt(files, { session_id: 'abc', prompt: 'explain this' })
  closePrompt(files, {})
  assert.equal(existsSync(files.metricsFile), false)
})

test('a prompt left open by a session that stopped is written when the next prompt opens', () => {
  const files = scratch()
  openPrompt(files, { session_id: 'abc', prompt: 'run tests' })
  const run = startRun(files)
  run.suite({ step: step('web-unit'), outcome: 'PASSED', startedAt: '2026-12-19T10:00:00Z', seconds: 5, output: VITEST })
  run.finish()
  openPrompt(files, { session_id: 'abc', prompt: 'next' })
  assert.equal(readRecords(files.metricsFile).length, 1)
})

test('prompt tokens add up each assistant message once, from the prompt start on', () => {
  const lines = [
    { type: 'assistant', timestamp: '2026-12-19T10:00:05Z', message: { id: 'a', usage: { input_tokens: 10, output_tokens: 1, cache_read_input_tokens: 100, cache_creation_input_tokens: 50 } } },
    { type: 'assistant', timestamp: '2026-12-19T10:00:06Z', message: { id: 'a', usage: { input_tokens: 10, output_tokens: 40, cache_read_input_tokens: 100, cache_creation_input_tokens: 50 } } },
    { type: 'assistant', timestamp: '2026-12-19T10:01:00Z', message: { id: 'b', usage: { input_tokens: 5, output_tokens: 20, cache_read_input_tokens: 300 } } },
  ]
  assert.equal(promptTokens(`${lines.map((line) => JSON.stringify(line)).join('\n')}\nnot json\n`, '2026-12-19T10:00:00Z'), 525)
})

test('records are chained, and editing, deleting or reordering one breaks the chain', () => {
  const { metricsFile } = scratch()
  for (const seconds of [10, 20, 30]) appendRecord(metricsFile, { date: '2026-12-19', seconds })
  assert.deepEqual(verifyChain(metricsFile), { ok: true, count: 3 })
  const original = readFileSync(metricsFile, 'utf8')
  const records = original.split(/^}$/m).filter((part) => part.trim()).map((part) => `${part.trim()}\n}\n`)

  writeFileSync(metricsFile, original.replace('"seconds": 20', '"seconds": 2'))
  assert.deepEqual(verifyChain(metricsFile), { ok: false, count: 3, brokenAt: 2 })
  writeFileSync(metricsFile, records[0] + records[2])
  assert.equal(verifyChain(metricsFile).brokenAt, 2)
  writeFileSync(metricsFile, records[1] + records[0] + records[2])
  assert.equal(verifyChain(metricsFile).brokenAt, 1)
})

test('the report lists each test request and its suites', () => {
  const files = scratch()
  const run = startRun(files)
  run.suite({ step: step('dotnet-test'), outcome: 'FAILED', startedAt: '2026-12-19T10:00:30Z', seconds: 60, output: DOTNET })
  run.finish()
  const text = report(files.metricsFile)
  assert.match(text, /chain intact, 1 requests/)
  assert.match(text, /\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}\s+1 runs\s+60\.0s\s+100 tests\s+1 failed\s+tokens not recorded/)
  assert.match(text, /API tests\s+FAILED\s+60\.0s\s+100 tests\s+1 failed/)
})
