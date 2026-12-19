#!/usr/bin/env node
/**
 * Records the time, test count and token cost of every test run, so the cost of testing can be
 * reviewed across sessions and worktrees.
 *
 *   node scripts/test-metrics.mjs              Print where the record is kept.
 *
 * scripts/affected-tests.mjs calls startRun() for each run. A run that executes at least one test
 * suite adds one entry to <git common dir>/clutch-test-runs.json, a JSON array shared by every
 * worktree of the clone and never committed (CLUTCH_TEST_METRICS overrides the path):
 *   { "date", "time"      when the run started (local time)
 *     "duration"          total time of its test suites, e.g. "250 seconds"
 *     "testCount"         total tests across its suites
 *     "tokenCount"        tokens the Claude Code session used for this run: from the start of the
 *                         prompt (or the end of the previous run in it) to the end of this run;
 *                         left out when the run is not made from Claude Code
 *     "<suite>": { "duration", "testCount", "tokenCount" }
 *                         for every suite in SUITES, in that order; a suite that did not run shows
 *                         "0 seconds" and 0. Its tokenCount estimates (four characters a token) what
 *                         the run printed for it: what that suite puts in front of Claude }
 * Builds, lint, audits and repository checks are not test suites and are not recorded.
 *
 * Entries are only ever added: an entry, once written, is never changed or removed.
 */
import { spawnSync } from 'node:child_process'
import { closeSync, existsSync, openSync, readdirSync, readFileSync, rmSync, statSync, truncateSync, appendFileSync, writeFileSync } from 'node:fs'
import os from 'node:os'
import path from 'node:path'
import { pathToFileURL } from 'node:url'

/** The steps of scripts/affected-tests.mjs that run tests, by the key they are recorded under. */
const SUITES = {
  'dotnet-test': 'api',
  'web-unit': 'ui',
  'mocked-e2e': 'ui-browser',
  'integration-e2e': 'integration',
  'style-guide': 'style-guide',
  'script-tests': 'scripts',
}
export const suiteKey = (stepId) => SUITES[stepId] ?? null

function gitPath(args, cwd) {
  const result = spawnSync('git', ['rev-parse', ...args], { cwd, encoding: 'utf8' })
  if (result.status !== 0) throw new Error(`git rev-parse ${args.join(' ')} failed: ${result.stderr || result.error?.message}`)
  return path.resolve(cwd, result.stdout.trim())
}

/** Where Claude Code keeps the session transcripts of a working folder. */
export const projectFolder = (root) => path.join(
  process.env.CLAUDE_CONFIG_DIR ?? path.join(os.homedir(), '.claude'), 'projects', root.replace(/[^a-zA-Z0-9]/g, '-'),
)

/** The shared record; this worktree's transcripts; when this worktree's last run ended. */
export const metricsFiles = (root) => ({
  metricsFile: process.env.CLUTCH_TEST_METRICS ?? path.join(gitPath(['--git-common-dir'], root), 'clutch-test-runs.json'),
  transcriptFolder: projectFolder(root),
  stateFile: gitPath(['--git-path', 'clutch-test-last-run.json'], root),
})

// ---------------------------------------------------------------------------------------------
// Test counts

const number = (text, pattern) => {
  const match = text.match(pattern)
  return match ? Number(match[1]) : null
}

/** How many tests the runner reported, or null when it reported none. */
export function testCount(output) {
  const text = output ?? ''
  const vstest = number(text, /Failed:\s*\d+,\s*Passed:\s*\d+,\s*Skipped:\s*\d+,\s*Total:\s*(\d+)/)
  if (vstest !== null) return vstest
  const mtp = number(text, /total:\s*(\d+),\s*failed:\s*\d+,\s*succeeded:\s*\d+,\s*skipped:\s*\d+/i)
  if (mtp !== null) return mtp
  const node = number(text, /^[#ℹ] tests (\d+)/m)
  if (node !== null) return node
  const vitest = number(text, /^\s*Tests\s+.+?\s+\((\d+)\)\s*$/m)
  if (vitest !== null) return vitest
  // Playwright line reporter: "17 passed (42.1s)", with "2 failed" and "1 skipped" lines above.
  const passed = number(text, /^\s*(\d+) passed \([\d.]+m?s\)/m)
  const failed = number(text, /^\s*(\d+) failed\s*$/m)
  if (passed === null && failed === null) return null
  return (passed ?? 0) + (failed ?? 0) + (number(text, /^\s*(\d+) skipped\s*$/m) ?? 0)
    + (number(text, /^\s*(\d+) did not run\s*$/m) ?? 0)
}

// ---------------------------------------------------------------------------------------------
// Tokens

const isPrompt = (entry) => {
  if (entry.type !== 'user' || entry.isMeta || entry.message?.role !== 'user') return false
  const content = entry.message.content
  return typeof content === 'string' || (Array.isArray(content) && content.some((part) => part.type === 'text'))
}

/**
 * Tokens the session used for a run: every assistant message from the latest prompt, or from the
 * end of the previous run if that is later, to now. A message streamed in parts counts once.
 */
export function tokensForRun(transcript, previousRunEnded) {
  const entries = transcript.split(/\r?\n/).flatMap((line) => {
    try { return line.trim() ? [JSON.parse(line)] : [] } catch { return [] }
  })
  const promptAt = entries.filter(isPrompt).map((entry) => Date.parse(entry.timestamp)).at(-1) ?? 0
  const from = Math.max(promptAt, previousRunEnded ? Date.parse(previousRunEnded) : 0)
  const usage = new Map()
  for (const entry of entries) {
    if (entry.type === 'assistant' && entry.message?.usage && Date.parse(entry.timestamp) >= from) {
      usage.set(entry.message.id ?? entry.uuid ?? usage.size, entry.message.usage)
    }
  }
  let total = 0
  for (const item of usage.values()) {
    total += (item.input_tokens ?? 0) + (item.output_tokens ?? 0)
      + (item.cache_read_input_tokens ?? 0) + (item.cache_creation_input_tokens ?? 0)
  }
  return total
}

function newestTranscript(folder) {
  if (!existsSync(folder)) return null
  const newest = readdirSync(folder)
    .filter((name) => name.endsWith('.jsonl'))
    .map((name) => ({ file: path.join(folder, name), changed: statSync(path.join(folder, name)).mtimeMs }))
    .sort((a, b) => b.changed - a.changed)[0]
  return newest?.file ?? null
}

// ---------------------------------------------------------------------------------------------
// Entries

const pad = (value) => String(value).padStart(2, '0')
const seconds = (value) => `${Math.round(value * 10) / 10} seconds`

export function buildRecord({ startedAt, suites, tokenCount }) {
  const at = new Date(startedAt)
  const record = {
    date: `${at.getFullYear()}-${pad(at.getMonth() + 1)}-${pad(at.getDate())}`,
    time: `${pad(at.getHours())}:${pad(at.getMinutes())}:${pad(at.getSeconds())}`,
    duration: seconds(suites.reduce((total, suite) => total + suite.seconds, 0)),
    testCount: suites.reduce((total, suite) => total + (suite.testCount ?? 0), 0),
  }
  if (tokenCount !== null && tokenCount !== undefined) record.tokenCount = tokenCount
  // Every suite, always in the same order; one that did not run shows zero.
  for (const key of Object.values(SUITES)) {
    const ran = suites.find((suite) => suite.key === key)
    record[key] = { duration: seconds(ran?.seconds ?? 0), testCount: ran ? ran.testCount : 0, tokenCount: ran?.tokenCount ?? 0 }
  }
  return record
}

const sleep = (ms) => Atomics.wait(new Int32Array(new SharedArrayBuffer(4)), 0, 0, ms)

/** Holds a lock file while appending, so two worktrees finishing at once cannot interleave. */
function withLock(file, action) {
  const lock = `${file}.lock`
  for (let attempt = 0; ; attempt += 1) {
    try {
      closeSync(openSync(lock, 'wx'))
      break
    } catch (error) {
      if (error.code !== 'EEXIST') throw error
      try { if (Date.now() - statSync(lock).mtimeMs > 30_000) rmSync(lock, { force: true }) } catch { /* gone */ }
      if (attempt > 200) throw new Error(`Could not lock ${file}`)
      sleep(50)
    }
  }
  try { return action() } finally { rmSync(lock, { force: true }) }
}

/** Adds an entry to the end of the array. Only the closing bracket is moved; entries stay as written. */
export function appendRecord(file, record) {
  const entry = JSON.stringify(record, null, 2)
  withLock(file, () => {
    const text = existsSync(file) ? readFileSync(file, 'utf8') : ''
    const close = text.lastIndexOf(']')
    const last = close === -1 ? -1 : text.lastIndexOf('}', close)
    if (last === -1) {
      writeFileSync(file, `[\n${entry}\n]\n`)
      return
    }
    truncateSync(file, Buffer.byteLength(text.slice(0, last + 1)))
    appendFileSync(file, `,\n${entry}\n]\n`)
  })
}

/**
 * Records one run of scripts/affected-tests.mjs. Recording never fails a run: a problem writing
 * the metrics is printed and the run carries on.
 */
export function startRun({ metricsFile, transcriptFolder, stateFile }) {
  const startedAt = new Date().toISOString()
  const suites = []
  return {
    suite({ step, seconds: taken, output, printed }) {
      const key = suiteKey(step.id)
      if (key) suites.push({ key, seconds: taken, testCount: testCount(output), tokenCount: Math.ceil((printed ?? '').length / 4) })
    },
    finish() {
      if (suites.length === 0) return
      try {
        let tokenCount = null
        const transcript = process.env.CLAUDECODE === '1' ? newestTranscript(transcriptFolder) : null
        if (transcript) {
          const state = existsSync(stateFile) ? JSON.parse(readFileSync(stateFile, 'utf8')) : {}
          tokenCount = tokensForRun(readFileSync(transcript, 'utf8'), state.transcript === transcript ? state.endedAt : null)
          writeFileSync(stateFile, JSON.stringify({ transcript, endedAt: new Date().toISOString() }))
        }
        appendRecord(metricsFile, buildRecord({ startedAt, suites, tokenCount }))
      } catch (error) {
        console.error(`Could not record test metrics: ${error.message}`)
      }
    },
  }
}

if (process.argv[1] && import.meta.url === pathToFileURL(path.resolve(process.argv[1])).href) {
  console.log(metricsFiles(process.cwd()).metricsFile)
}
