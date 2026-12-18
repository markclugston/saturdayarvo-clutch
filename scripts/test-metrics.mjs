#!/usr/bin/env node
/**
 * Keeps one append-only record of every test request, so the time and token cost of testing can
 * be reviewed across sessions and worktrees.
 *
 *   node scripts/test-metrics.mjs              List each test request and its suites.
 *   node scripts/test-metrics.mjs --verify     Check that no written record was changed or removed.
 *   node scripts/test-metrics.mjs --path       Print where the record is kept.
 *   node scripts/test-metrics.mjs --hook prompt|stop
 *                                              Called by the Claude Code hooks in .claude/settings.json.
 *
 * The record is one file, <git common dir>/clutch-test-runs.jsonl, shared by every worktree of the
 * clone and never committed (CLUTCH_TEST_METRICS overrides the path). It holds one pretty-printed
 * JSON object per test request: a Claude Code prompt that ran tests, or a run made outside one.
 *   { date, time        when the request was made (local time)
 *     request           the slash command that made it, if any
 *     runs, seconds, tests, passed, failed, skipped, tokens
 *                       totals over its test suites; tokens is what the prompt used in the main
 *                       conversation (not subagents), null outside a prompt
 *     suites: [ { suite, time, outcome, seconds, tests, passed, failed, skipped }, ... ] }
 * Only test suites are recorded: builds, lint, audits and repository checks are not.
 *
 * A record is written once, when its prompt ends (or its run, outside a prompt), and never changed:
 * each holds the hash of the record before it and its own hash, so an edit, deletion or reordering
 * breaks the chain there and --verify reports it.
 */
import { spawnSync } from 'node:child_process'
import { createHash } from 'node:crypto'
import { appendFileSync, closeSync, existsSync, openSync, readFileSync, rmSync, statSync, writeFileSync } from 'node:fs'
import path from 'node:path'
import { pathToFileURL } from 'node:url'

/** The steps of scripts/affected-tests.mjs that run tests, by the name they are recorded under. */
const SUITES = {
  'dotnet-test': 'API tests',
  'web-unit': 'UI unit tests',
  'mocked-e2e': 'UI browser tests (mocked API)',
  'integration-e2e': 'UI browser tests (real API)',
  'style-guide': 'Style guide tests',
  'script-tests': 'Script tests',
}
export const suiteName = (stepId) => SUITES[stepId] ?? null

function gitPath(args, cwd) {
  const result = spawnSync('git', ['rev-parse', ...args], { cwd, encoding: 'utf8' })
  if (result.status !== 0) throw new Error(`git rev-parse ${args.join(' ')} failed: ${result.stderr || result.error?.message}`)
  return path.resolve(cwd, result.stdout.trim())
}

/** The shared record, and this worktree's open prompt with the suites it has run so far. */
export const metricsFiles = (cwd = process.cwd()) => ({
  metricsFile: process.env.CLUTCH_TEST_METRICS ?? path.join(gitPath(['--git-common-dir'], cwd), 'clutch-test-runs.jsonl'),
  promptFile: gitPath(['--git-path', 'clutch-test-prompt.json'], cwd),
})

// ---------------------------------------------------------------------------------------------
// Reading runner output and transcripts

const number = (text, pattern) => {
  const match = text.match(pattern)
  return match ? Number(match[1]) : null
}

/** Test counts from what the runner printed, or null when it printed none. */
export function parseTestCounts(output) {
  const text = output ?? ''
  const counts = (passed, failed, skipped, tests) => ({ tests: tests ?? passed + failed + skipped, passed, failed, skipped })

  const vstest = text.match(/Failed:\s*(\d+),\s*Passed:\s*(\d+),\s*Skipped:\s*(\d+),\s*Total:\s*(\d+)/)
  if (vstest) return counts(Number(vstest[2]), Number(vstest[1]), Number(vstest[3]), Number(vstest[4]))
  const mtp = text.match(/total:\s*(\d+),\s*failed:\s*(\d+),\s*succeeded:\s*(\d+),\s*skipped:\s*(\d+)/i)
  if (mtp) return counts(Number(mtp[3]), Number(mtp[2]), Number(mtp[4]), Number(mtp[1]))

  const nodeTotal = number(text, /^[#ℹ] tests (\d+)/m)
  if (nodeTotal !== null) {
    return counts(number(text, /^[#ℹ] pass (\d+)/m) ?? 0, number(text, /^[#ℹ] fail (\d+)/m) ?? 0,
      (number(text, /^[#ℹ] skipped (\d+)/m) ?? 0) + (number(text, /^[#ℹ] todo (\d+)/m) ?? 0), nodeTotal)
  }

  const vitest = text.match(/^\s*Tests\s+(.+?)\s+\((\d+)\)\s*$/m)
  if (vitest) {
    const part = (word) => number(vitest[1], new RegExp(`(\\d+) ${word}`)) ?? 0
    return counts(part('passed'), part('failed'), part('skipped') + part('todo'), Number(vitest[2]))
  }

  const playwrightPassed = number(text, /^\s*(\d+) passed \([\d.]+m?s\)/m)
  const playwrightFailed = number(text, /^\s*(\d+) failed\s*$/m)
  if (playwrightPassed !== null || playwrightFailed !== null) {
    return counts(playwrightPassed ?? 0, playwrightFailed ?? 0,
      (number(text, /^\s*(\d+) skipped\s*$/m) ?? 0) + (number(text, /^\s*(\d+) did not run\s*$/m) ?? 0))
  }
  return null
}

/** Tokens the main conversation used from a prompt's start on, from its transcript. */
export function promptTokens(transcript, since) {
  const from = Date.parse(since)
  const usage = new Map()
  for (const line of transcript.split(/\r?\n/)) {
    if (!line.trim()) continue
    let entry
    try { entry = JSON.parse(line) } catch { continue }
    if (entry.type !== 'assistant' || !entry.message?.usage || Date.parse(entry.timestamp) < from) continue
    // A streamed message is written several times under one id; the last usage is the whole.
    usage.set(entry.message.id ?? entry.uuid ?? usage.size, entry.message.usage)
  }
  let total = 0
  for (const item of usage.values()) {
    total += (item.input_tokens ?? 0) + (item.output_tokens ?? 0)
      + (item.cache_read_input_tokens ?? 0) + (item.cache_creation_input_tokens ?? 0)
  }
  return total
}

// ---------------------------------------------------------------------------------------------
// The append-only chain

const hashOf = (body) => createHash('sha256').update(JSON.stringify(body)).digest('hex')

/** Each record is pretty-printed, so it ends with a "}" alone on a line. */
function readParts(file) {
  if (!existsSync(file)) return []
  return readFileSync(file, 'utf8').replace(/\r\n/g, '\n').split(/^}$/m).filter((part) => part.trim()).map((part) => `${part.trim()}\n}`)
}

export const readRecords = (file) => readParts(file).flatMap((part) => {
  try { return [JSON.parse(part)] } catch { return [] }
})

const sleep = (ms) => Atomics.wait(new Int32Array(new SharedArrayBuffer(4)), 0, 0, ms)

/** Holds a lock file while appending, so two worktrees writing at once cannot fork the chain. */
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

/** Appends one record to the chain. Never rewrites what is there. */
export function appendRecord(file, record) {
  return withLock(file, () => {
    const parts = readParts(file)
    let prev = null
    if (parts.length) {
      try { prev = JSON.parse(parts.at(-1)).hash ?? null } catch { prev = createHash('sha256').update(parts.at(-1)).digest('hex') }
    }
    const body = { ...record, prev }
    const full = { ...body, hash: hashOf(body) }
    appendFileSync(file, `${JSON.stringify(full, null, 2)}\n`)
    return full
  })
}

/** Checks every record against the one before it. brokenAt is the 1-based record that fails. */
export function verifyChain(file) {
  const parts = readParts(file)
  let prev = null
  for (let index = 0; index < parts.length; index += 1) {
    let record
    try { record = JSON.parse(parts[index]) } catch { return { ok: false, count: parts.length, brokenAt: index + 1 } }
    const { hash, ...body } = record
    if (record.prev !== prev || hash !== hashOf(body)) return { ok: false, count: parts.length, brokenAt: index + 1 }
    prev = hash
  }
  return { ok: true, count: parts.length }
}

// ---------------------------------------------------------------------------------------------
// Building a record

const pad = (value) => String(value).padStart(2, '0')
const localDate = (iso) => {
  const at = new Date(iso)
  return `${at.getFullYear()}-${pad(at.getMonth() + 1)}-${pad(at.getDate())}`
}
const localTime = (iso) => {
  const at = new Date(iso)
  return `${pad(at.getHours())}:${pad(at.getMinutes())}:${pad(at.getSeconds())}`
}
const tenths = (value) => Math.round(value * 10) / 10

function buildRecord({ startedAt, request, runs, suites, tokens }) {
  const sum = (key) => suites.reduce((total, suite) => total + (suite[key] ?? 0), 0)
  return {
    date: localDate(startedAt),
    time: localTime(startedAt),
    request: request ?? null,
    runs,
    seconds: tenths(sum('seconds')),
    tests: sum('tests'),
    passed: sum('passed'),
    failed: sum('failed'),
    skipped: sum('skipped'),
    tokens: tokens ?? null,
    suites,
  }
}

// ---------------------------------------------------------------------------------------------
// Prompts (Claude Code hooks) and runs (scripts/affected-tests.mjs)

function readPrompt(file) {
  if (!existsSync(file)) return null
  try { return JSON.parse(readFileSync(file, 'utf8')) } catch { return null }
}

function tokensFor(prompt, transcriptPath) {
  const file = transcriptPath ?? prompt.transcriptPath
  return file && existsSync(file) ? promptTokens(readFileSync(file, 'utf8'), prompt.startedAt) : null
}

/** Stop: write the prompt's record if it ran tests, then close it. */
export function closePrompt({ metricsFile, promptFile }, input) {
  const prompt = readPrompt(promptFile)
  if (!prompt) return
  if (prompt.suites?.length) {
    appendRecord(metricsFile, buildRecord({ ...prompt, tokens: tokensFor(prompt, input.transcript_path) }))
  }
  rmSync(promptFile, { force: true })
}

/** UserPromptSubmit: open a prompt, so the runs it starts gather into one record. */
export function openPrompt(files, input) {
  // A session that stopped without its Stop hook leaves its prompt open: write it now.
  closePrompt(files, {})
  const text = typeof input.prompt === 'string' ? input.prompt.trimStart() : ''
  writeFileSync(files.promptFile, JSON.stringify({
    startedAt: new Date().toISOString(),
    request: text.startsWith('/') ? text.split(/\s/)[0] : null,
    transcriptPath: input.transcript_path ?? null,
    runs: 0,
    suites: [],
  }, null, 2))
}

/**
 * Records one run of scripts/affected-tests.mjs. Inside a prompt its suites join the prompt's
 * record; outside one the run is its own record. Recording never fails a run: a problem writing
 * the metrics is printed and the run carries on.
 */
export function startRun(files) {
  const startedAt = new Date().toISOString()
  const suites = []
  const safely = (action) => {
    try { action() } catch (error) { console.error(`Could not record test metrics: ${error.message}`) }
  }
  return {
    suite({ step, outcome, startedAt: suiteStart, seconds, output }) {
      const name = suiteName(step.id)
      if (!name) return
      const counts = parseTestCounts(output) ?? { tests: null, passed: null, failed: null, skipped: null }
      const entry = { suite: name, time: localTime(suiteStart), outcome, seconds: tenths(seconds), ...counts }
      suites.push(entry)
      safely(() => {
        const prompt = readPrompt(files.promptFile)
        if (!prompt) return
        prompt.runs += suites.length === 1 ? 1 : 0
        prompt.suites.push(entry)
        writeFileSync(files.promptFile, JSON.stringify(prompt, null, 2))
      })
    },
    finish() {
      if (suites.length === 0) return
      safely(() => {
        if (!readPrompt(files.promptFile)) appendRecord(files.metricsFile, buildRecord({ startedAt, runs: 1, suites }))
      })
    },
  }
}

// ---------------------------------------------------------------------------------------------
// Report

export function report(file) {
  const chain = verifyChain(file)
  const out = [
    `Test metrics: ${file}`,
    chain.ok ? `chain intact, ${chain.count} requests` : `CHAIN BROKEN at record ${chain.brokenAt} of ${chain.count}: a written record was changed, removed or reordered`,
  ]
  const count = (value, word) => `${value ?? '?'} ${word}`
  for (const record of readRecords(file)) {
    out.push('', `${record.date} ${record.time}${record.request ? ` ${record.request}` : ''}  ${count(record.runs, 'runs')}  ${record.seconds.toFixed(1)}s  ${count(record.tests, 'tests')}  ${count(record.failed, 'failed')}  ${record.tokens === null ? 'tokens not recorded' : `${record.tokens} tokens`}`)
    for (const suite of record.suites) {
      out.push(`  ${suite.time}  ${suite.suite.padEnd(30)} ${suite.outcome.padEnd(7)} ${suite.seconds.toFixed(1).padStart(7)}s  ${count(suite.tests, 'tests')}  ${count(suite.failed, 'failed')}`)
    }
  }
  return out.join('\n')
}

// ---------------------------------------------------------------------------------------------
// Entry

function main(argv) {
  if (argv[0] === '--hook') {
    // A hook must never get in the way of the session.
    try {
      let input = {}
      try { input = JSON.parse(readFileSync(0, 'utf8') || '{}') } catch { /* no input */ }
      const files = metricsFiles(input.cwd && existsSync(input.cwd) ? input.cwd : process.cwd())
      if (argv[1] === 'prompt') openPrompt(files, input)
      else if (argv[1] === 'stop') closePrompt(files, input)
    } catch (error) {
      console.error(`test-metrics hook: ${error.message}`)
    }
    return 0
  }
  const { metricsFile } = metricsFiles()
  if (argv[0] === '--path') {
    console.log(metricsFile)
    return 0
  }
  if (argv[0] === '--verify') {
    const chain = verifyChain(metricsFile)
    console.log(chain.ok ? `${metricsFile}: chain intact, ${chain.count} requests.` : `${metricsFile}: chain broken at record ${chain.brokenAt} of ${chain.count}.`)
    return chain.ok ? 0 : 1
  }
  console.log(report(metricsFile))
  return 0
}

if (process.argv[1] && import.meta.url === pathToFileURL(path.resolve(process.argv[1])).href) {
  process.exitCode = main(process.argv.slice(2))
}
