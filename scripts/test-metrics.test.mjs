import assert from 'node:assert/strict'
import { spawnSync } from 'node:child_process'
import { existsSync, mkdirSync, mkdtempSync, readFileSync, writeFileSync } from 'node:fs'
import { tmpdir } from 'node:os'
import path from 'node:path'
import { test } from 'node:test'
import { appendRecord, buildRecord, MERGE_DRIVER, mergeRecords, metricsFiles, projectFolder, startRun, suiteKey, testCount, tokensForRun } from './test-metrics.mjs'

const scratch = () => {
  const directory = mkdtempSync(path.join(tmpdir(), 'clutch-metrics-'))
  mkdirSync(path.join(directory, 'transcripts'))
  return {
    metricsFile: path.join(directory, 'test-runs.json'),
    transcriptFolder: path.join(directory, 'transcripts'),
    stateFile: path.join(directory, 'last-run.json'),
  }
}
const step = (id) => ({ id })
const DOTNET = 'Passed!  - Failed:     1, Passed:    99, Skipped:     0, Total:   100, Duration: 9 s'
const VITEST = '      Tests  40 passed (40)'
const read = (file) => JSON.parse(readFileSync(file, 'utf8'))

test('test counts come from vitest, Playwright, dotnet test and node --test output', () => {
  assert.equal(testCount(' Test Files  3 passed (3)\n      Tests  41 passed | 2 skipped (43)\n'), 43)
  assert.equal(testCount('  2 failed\n  1 skipped\n  17 passed (42.1s)\n'), 20)
  assert.equal(testCount(DOTNET), 100)
  assert.equal(testCount('Test summary: total: 50, failed: 1, succeeded: 48, skipped: 1, duration: 4.2s'), 50)
  assert.equal(testCount('# tests 12\n# pass 11\n# fail 1\n'), 12)
  assert.equal(testCount('ℹ tests 33\nℹ pass 31\nℹ fail 2\n'), 33)
  assert.equal(testCount('Build succeeded.\n'), null)
})

test('every step that runs tests has a key; builds, lint, audits and checks do not', () => {
  assert.deepEqual(
    ['dotnet-test', 'web-unit', 'mocked-e2e', 'integration-e2e', 'style-guide', 'script-tests'].map(suiteKey),
    ['api', 'ui', 'ui-browser', 'integration', 'style-guide', 'scripts'],
  )
  for (const id of ['web-build', 'web-lint', 'dotnet-build', 'verify-map', 'code-index', 'agent-config', 'spec-artifacts', 'task-evidence', 'npm-audit', 'dotnet-audit']) {
    assert.equal(suiteKey(id), null, id)
  }
})

test('a record has the date, time, totals and token count, then every suite, zero for those that did not run', () => {
  const record = buildRecord({
    startedAt: '2026-12-19T07:59:11',
    suites: [{ key: 'ui', seconds: 0.36, testCount: 7, tokenCount: 10 }, { key: 'api', seconds: 250.04, testCount: 15, tokenCount: 2400 }],
    tokenCount: 6000,
  })
  assert.deepEqual(record, {
    date: '2026-12-19',
    time: '07:59:11',
    duration: '250.4 seconds',
    testCount: 22,
    tokenCount: 6000,
    api: { duration: '250 seconds', testCount: 15, tokenCount: 2400 },
    ui: { duration: '0.4 seconds', testCount: 7, tokenCount: 10 },
    'ui-browser': { duration: '0 seconds', testCount: 0, tokenCount: 0 },
    integration: { duration: '0 seconds', testCount: 0, tokenCount: 0 },
    'style-guide': { duration: '0 seconds', testCount: 0, tokenCount: 0 },
    scripts: { duration: '0 seconds', testCount: 0, tokenCount: 0 },
  })
  // Always the same suites, in the same order.
  assert.deepEqual(Object.keys(record).slice(5), ['api', 'ui', 'ui-browser', 'integration', 'style-guide', 'scripts'])
})

test('the token count is left out when it is not known', () => {
  const record = buildRecord({ startedAt: '2026-12-19T07:59:11', suites: [{ key: 'api', seconds: 1, testCount: 1 }], tokenCount: null })
  assert.equal('tokenCount' in record, false)
})

test('records are appended to a JSON array without changing the ones before', () => {
  const { metricsFile } = scratch()
  appendRecord(metricsFile, { date: '2026-12-19', testCount: 1 })
  const first = readFileSync(metricsFile, 'utf8')
  appendRecord(metricsFile, { date: '2026-12-20', testCount: 2 })
  assert.deepEqual(read(metricsFile), [{ date: '2026-12-19', testCount: 1 }, { date: '2026-12-20', testCount: 2 }])
  assert.ok(readFileSync(metricsFile, 'utf8').startsWith(first.slice(0, first.lastIndexOf(']'))), 'earlier text is kept as written')
})

test('merging keeps every entry from both sides, ours first, in the same layout', () => {
  const { metricsFile } = scratch()
  appendRecord(metricsFile, { run: 'base' })
  const base = readFileSync(metricsFile, 'utf8')
  appendRecord(metricsFile, { run: 'ours' })
  const ours = readFileSync(metricsFile, 'utf8')
  writeFileSync(metricsFile, base)
  appendRecord(metricsFile, { run: 'theirs 1' })
  appendRecord(metricsFile, { run: 'theirs 2' })
  const merged = mergeRecords(base, ours, readFileSync(metricsFile, 'utf8'))
  assert.deepEqual(JSON.parse(merged), [{ run: 'base' }, { run: 'ours' }, { run: 'theirs 1' }, { run: 'theirs 2' }])
  assert.ok(merged.startsWith(ours.slice(0, ours.lastIndexOf(']'))), 'our entries stay exactly as written')
  // A side that added nothing, or a file one side created, merges too.
  assert.equal(mergeRecords(base, ours, base), ours)
  assert.equal(mergeRecords('', '', ours), ours)
})

test('git merges two branches that each recorded runs, through the merge driver', () => {
  const repo = mkdtempSync(path.join(tmpdir(), 'clutch-merge-'))
  const git = (...args) => {
    const result = spawnSync('git', args, { cwd: repo, encoding: 'utf8' })
    assert.equal(result.status, 0, result.stderr)
  }
  const script = path.resolve(import.meta.dirname, 'test-metrics.mjs').replaceAll('\\', '/')
  git('init', '-q', '-b', 'main')
  git('config', 'user.email', 'test@example.com')
  git('config', 'user.name', 'test')
  git('config', 'merge.test-runs.driver', MERGE_DRIVER.replace('scripts/test-metrics.mjs', `"${script}"`))
  mkdirSync(path.join(repo, 'specs'))
  writeFileSync(path.join(repo, '.gitattributes'), 'specs/test-runs.json merge=test-runs\n')
  const file = path.join(repo, 'specs', 'test-runs.json')
  const add = (run) => { appendRecord(file, { run, api: { duration: '0 seconds', testCount: 0 } }); git('commit', '-qam', run) }
  appendRecord(file, { run: 'base', api: { duration: '0 seconds', testCount: 0 } })
  git('add', '.')
  git('commit', '-qm', 'base')
  git('checkout', '-qb', 'feature')
  add('feature')
  git('checkout', '-q', 'main')
  add('main')
  git('merge', '-q', '--no-edit', 'feature')
  assert.deepEqual(read(file).map((entry) => entry.run), ['base', 'main', 'feature'])
})

test('the record is kept in specs/test-runs.json, merged by the test-runs driver', () => {
  const root = path.resolve(import.meta.dirname, '..')
  const before = process.env.CLUTCH_TEST_METRICS
  delete process.env.CLUTCH_TEST_METRICS
  try {
    assert.equal(metricsFiles(root).metricsFile, path.join(root, 'specs', 'test-runs.json'))
  } finally {
    if (before !== undefined) process.env.CLUTCH_TEST_METRICS = before
  }
  assert.match(readFileSync(path.join(root, '.gitattributes'), 'utf8'), /^specs\/test-runs\.json .*merge=test-runs/m)
})

test('a run writes one record of its test suites only', () => {
  const files = scratch()
  const run = startRun(files)
  run.suite({ step: step('web-build'), seconds: 30, output: '' })
  // Each suite's token count is what the run printed for it, at about four characters a token.
  run.suite({ step: step('dotnet-test'), seconds: 60, output: DOTNET, printed: 'x'.repeat(4000) })
  run.suite({ step: step('web-unit'), seconds: 12.5, output: VITEST, printed: 'PASSED   UI unit tests (13s)' })
  run.finish()
  const [record] = read(files.metricsFile)
  assert.match(record.date, /^\d{4}-\d{2}-\d{2}$/)
  assert.match(record.time, /^\d{2}:\d{2}:\d{2}$/)
  assert.equal(record.duration, '72.5 seconds')
  assert.equal(record.testCount, 140)
  assert.deepEqual(record.api, { duration: '60 seconds', testCount: 100, tokenCount: 1000 })
  assert.deepEqual(record.ui, { duration: '12.5 seconds', testCount: 40, tokenCount: 7 })
  assert.deepEqual(record['style-guide'], { duration: '0 seconds', testCount: 0, tokenCount: 0 })
  assert.equal(record['web-build'], undefined)
})

test('a run with no test suites writes nothing', () => {
  const files = scratch()
  const run = startRun(files)
  run.suite({ step: step('verify-map'), seconds: 1, output: '' })
  run.finish()
  assert.equal(existsSync(files.metricsFile), false)
})

const transcript = (lines) => `${lines.map((line) => JSON.stringify(line)).join('\n')}\n`
const assistant = (id, timestamp, usage) => ({ type: 'assistant', timestamp, message: { id, usage } })

test('a run counts the tokens used since the prompt started, each message once', () => {
  const text = transcript([
    assistant('old', '2026-12-19T09:00:00Z', { input_tokens: 999 }),
    { type: 'user', timestamp: '2026-12-19T10:00:00Z', message: { role: 'user', content: 'implement it' } },
    assistant('a', '2026-12-19T10:00:05Z', { input_tokens: 10, output_tokens: 1 }),
    // A streamed message is written more than once under one id: its last usage counts.
    assistant('a', '2026-12-19T10:00:06Z', { input_tokens: 10, output_tokens: 40, cache_read_input_tokens: 100, cache_creation_input_tokens: 50 }),
    { type: 'user', timestamp: '2026-12-19T10:00:07Z', message: { role: 'user', content: [{ type: 'tool_result', content: 'ok' }] } },
    assistant('b', '2026-12-19T10:01:00Z', { input_tokens: 5, output_tokens: 20, cache_read_input_tokens: 300 }),
    'not json',
  ])
  assert.equal(tokensForRun(text, null), 525)
})

test('a second run in the same prompt counts only the tokens since the first run ended', () => {
  const text = transcript([
    { type: 'user', timestamp: '2026-12-19T10:00:00Z', message: { role: 'user', content: 'implement it' } },
    assistant('a', '2026-12-19T10:00:05Z', { input_tokens: 100 }),
    assistant('b', '2026-12-19T10:05:00Z', { input_tokens: 30 }),
  ])
  assert.equal(tokensForRun(text, '2026-12-19T10:01:00Z'), 30)
  // A run that ended before this prompt began does not shorten it.
  assert.equal(tokensForRun(text, '2026-12-19T09:00:00Z'), 130)
})

test('inside Claude Code a run reads the newest transcript of its project folder', () => {
  const files = scratch()
  writeFileSync(path.join(files.transcriptFolder, 'session.jsonl'), transcript([
    { type: 'user', timestamp: '2000-01-01T00:00:00Z', message: { role: 'user', content: 'run the tests' } },
    assistant('a', '2000-01-01T00:00:01Z', { input_tokens: 70, output_tokens: 7 }),
  ]))
  const before = process.env.CLAUDECODE
  process.env.CLAUDECODE = '1'
  try {
    const run = startRun(files)
    run.suite({ step: step('web-unit'), seconds: 1, output: VITEST })
    run.finish()
  } finally {
    if (before === undefined) delete process.env.CLAUDECODE
    else process.env.CLAUDECODE = before
  }
  assert.equal(read(files.metricsFile)[0].tokenCount, 77)
})

test('the project folder is the working folder with every other character made a dash', () => {
  assert.equal(
    path.basename(projectFolder('C:\\Projects\\saturdayarvo-clutch\\.claude\\worktrees\\reverent-bohr-c61c1c')),
    'C--Projects-saturdayarvo-clutch--claude-worktrees-reverent-bohr-c61c1c',
  )
})
