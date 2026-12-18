#!/usr/bin/env node
/**
 * Keeps one append-only record of every test run, so the time and token cost of testing can be
 * reviewed across sessions and worktrees.
 *
 *   node scripts/test-metrics.mjs              Summarise the record: per suite and per prompt.
 *   node scripts/test-metrics.mjs --verify     Check that no written record was changed or removed.
 *   node scripts/test-metrics.mjs --path       Print where the record is kept.
 *   node scripts/test-metrics.mjs --hook prompt|stop
 *                                              Called by the Claude Code hooks in .claude/settings.json.
 *
 * The record is one file, <git common dir>/clutch-test-metrics.jsonl, shared by every worktree of
 * the clone and never committed (CLUTCH_TEST_METRICS overrides the path). One JSON object a line:
 * - suite:  one step of scripts/affected-tests.mjs that ran: when, how long, its outcome, the test
 *           counts its runner printed, and the tokens its printed output costs an agent to read.
 * - run:    one invocation: its suites, and the steps it waived, found blocked or carried over.
 * - prompt: one Claude Code prompt that ran tests: its runs and suites, and the tokens the main
 *           conversation used while answering it (subagents' own tokens are not included).
 * Suites and runs carry the promptId of the prompt they ran under, so several suites run for one
 * prompt (an implement, say) group together.
 *
 * Written records are immutable: each holds a seq number, the hash of the record before it and its
 * own hash, so an edit, deletion or reordering breaks the chain at that record and --verify reports
 * it. Nothing here rewrites the file; it is only ever appended to.
 */
import { spawnSync } from 'node:child_process'
import { createHash, randomUUID } from 'node:crypto'
import { appendFileSync, closeSync, existsSync, openSync, readFileSync, rmSync, statSync, writeFileSync } from 'node:fs'
import path from 'node:path'
import { pathToFileURL } from 'node:url'

const FILE_NAME = 'clutch-test-metrics.jsonl'
const PROMPT_FILE = 'clutch-prompt.json'

function gitPath(args, cwd) {
  const result = spawnSync('git', ['rev-parse', ...args], { cwd, encoding: 'utf8' })
  if (result.status !== 0) throw new Error(`git rev-parse ${args.join(' ')} failed: ${result.stderr || result.error?.message}`)
  return path.resolve(cwd, result.stdout.trim())
}

/** The one metrics file, shared by every worktree of the clone. */
export const metricsPath = (cwd = process.cwd()) => process.env.CLUTCH_TEST_METRICS
  ?? path.join(gitPath(['--git-common-dir'], cwd), FILE_NAME)

/** The prompt being answered in this worktree, as the hooks last wrote it. */
export const promptPath = (cwd = process.cwd()) => gitPath(['--git-path', PROMPT_FILE], cwd)

// ---------------------------------------------------------------------------------------------
// Parsing

const number = (text, pattern) => {
  const match = text.match(pattern)
  return match ? Number(match[1]) : null
}

/** Test counts from what the runner printed, or null for a step that runs no tests. */
export function parseTestCounts(output) {
  const text = output ?? ''
  const counts = (passed, failed, skipped, total) => ({
    total: total ?? passed + failed + skipped, passed, failed, skipped,
  })

  // dotnet test (VSTest), then the Microsoft.Testing.Platform summary.
  const vstest = text.match(/Failed:\s*(\d+),\s*Passed:\s*(\d+),\s*Skipped:\s*(\d+),\s*Total:\s*(\d+)/)
  if (vstest) return counts(Number(vstest[2]), Number(vstest[1]), Number(vstest[3]), Number(vstest[4]))
  const mtp = text.match(/total:\s*(\d+),\s*failed:\s*(\d+),\s*succeeded:\s*(\d+),\s*skipped:\s*(\d+)/i)
  if (mtp) return counts(Number(mtp[3]), Number(mtp[2]), Number(mtp[4]), Number(mtp[1]))

  // node --test
  const nodeTotal = number(text, /^[#ℹ] tests (\d+)/m)
  if (nodeTotal !== null) {
    return counts(number(text, /^[#ℹ] pass (\d+)/m) ?? 0, number(text, /^[#ℹ] fail (\d+)/m) ?? 0,
      (number(text, /^[#ℹ] skipped (\d+)/m) ?? 0) + (number(text, /^[#ℹ] todo (\d+)/m) ?? 0), nodeTotal)
  }

  // vitest: "Tests  41 passed | 2 skipped (43)"
  const vitest = text.match(/^\s*Tests\s+(.+?)\s+\((\d+)\)\s*$/m)
  if (vitest) {
    const part = (word) => number(vitest[1], new RegExp(`(\\d+) ${word}`)) ?? 0
    return counts(part('passed'), part('failed'), part('skipped') + part('todo'), Number(vitest[2]))
  }

  // Playwright line reporter: "17 passed (42.1s)", with "2 failed" and "1 skipped" lines above.
  const playwrightPassed = number(text, /^\s*(\d+) passed \([\d.]+m?s\)/m)
  const playwrightFailed = number(text, /^\s*(\d+) failed\s*$/m)
  if (playwrightPassed !== null || playwrightFailed !== null) {
    return counts(playwrightPassed ?? 0, playwrightFailed ?? 0,
      (number(text, /^\s*(\d+) skipped\s*$/m) ?? 0) + (number(text, /^\s*(\d+) did not run\s*$/m) ?? 0))
  }
  return null
}

/** Tokens an agent spends reading this text: about four characters a token. */
export const estimateTokens = (text) => Math.ceil((text ?? '').length / 4)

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
  const sum = { input: 0, output: 0, cacheRead: 0, cacheWrite: 0, total: 0, messages: usage.size }
  for (const item of usage.values()) {
    sum.input += item.input_tokens ?? 0
    sum.output += item.output_tokens ?? 0
    sum.cacheRead += item.cache_read_input_tokens ?? 0
    sum.cacheWrite += item.cache_creation_input_tokens ?? 0
  }
  sum.total = sum.input + sum.output + sum.cacheRead + sum.cacheWrite
  return sum
}

// ---------------------------------------------------------------------------------------------
// The append-only chain

const hashOf = (record) => createHash('sha256').update(JSON.stringify(record)).digest('hex')

function readLines(file) {
  return existsSync(file) ? readFileSync(file, 'utf8').split('\n').filter((line) => line.trim()) : []
}

const sleep = (ms) => Atomics.wait(new Int32Array(new SharedArrayBuffer(4)), 0, 0, ms)

/** Holds a lock file while appending, so two worktrees running tests at once cannot fork the chain. */
function withLock(file, action) {
  const lock = `${file}.lock`
  for (let attempt = 0; ; attempt += 1) {
    try {
      closeSync(openSync(lock, 'wx'))
      break
    } catch (error) {
      if (error.code !== 'EEXIST') throw error
      // A lock left by a killed process is cleared after 30 seconds.
      try { if (Date.now() - statSync(lock).mtimeMs > 30_000) rmSync(lock, { force: true }) } catch { /* gone */ }
      if (attempt > 200) throw new Error(`Could not lock ${file}`)
      sleep(50)
    }
  }
  try { return action() } finally { rmSync(lock, { force: true }) }
}

/** Appends records to the chain and returns them as written. Never rewrites what is there. */
export function appendRecords(file, records) {
  return withLock(file, () => {
    const lines = readLines(file)
    let last = null
    if (lines.length) {
      try { last = JSON.parse(lines.at(-1)) } catch { last = { seq: lines.length, hash: createHash('sha256').update(lines.at(-1)).digest('hex') } }
    }
    let seq = last?.seq ?? 0
    let prev = last?.hash ?? null
    const written = records.map((record) => {
      const body = { seq: (seq += 1), at: new Date().toISOString(), ...record, prev }
      const full = { ...body, hash: hashOf(body) }
      prev = full.hash
      return full
    })
    appendFileSync(file, written.map((record) => `${JSON.stringify(record)}\n`).join(''))
    return written
  })
}

/** Checks every record against the one before it. brokenAt is the 1-based line that fails. */
export function verifyChain(file) {
  const lines = readLines(file)
  let prev = null
  for (let index = 0; index < lines.length; index += 1) {
    let record
    try { record = JSON.parse(lines[index]) } catch { return { ok: false, count: lines.length, brokenAt: index + 1 } }
    const { hash, ...body } = record
    if (record.seq !== index + 1 || record.prev !== prev || hash !== hashOf(body)) {
      return { ok: false, count: lines.length, brokenAt: index + 1 }
    }
    prev = hash
  }
  return { ok: true, count: lines.length }
}

const readRecords = (file) => readLines(file).flatMap((line) => {
  try { return [JSON.parse(line)] } catch { return [] }
})

// ---------------------------------------------------------------------------------------------
// Recording runs (called by scripts/affected-tests.mjs)

/** The prompt being answered, or null once it has ended or when no hook wrote one. */
export function readPrompt(file) {
  if (!existsSync(file)) return null
  try {
    const prompt = JSON.parse(readFileSync(file, 'utf8'))
    return prompt.endedAt ? null : prompt
  } catch {
    return null
  }
}

/**
 * Starts recording one invocation. Recording must never fail a test run: a problem writing the
 * metrics is printed and the run carries on.
 */
export function startRun({ root, source, base, head, tree }) {
  const context = { runId: randomUUID(), promptId: null, sessionId: null, source, base, head, tree, worktree: root, agent: process.env.CLAUDECODE === '1' ? 'claude' : null }
  let file = null
  try {
    file = metricsPath(root)
    const prompt = readPrompt(promptPath(root))
    if (prompt) Object.assign(context, { promptId: prompt.promptId, sessionId: prompt.sessionId })
  } catch (error) {
    console.error(`Test metrics are off for this run: ${error.message}`)
  }
  const started = performance.now()
  const startedAt = new Date().toISOString()
  const suites = []
  const write = (records) => {
    if (!file) return
    try { appendRecords(file, records) } catch (error) { console.error(`Could not record test metrics: ${error.message}`) }
  }
  const shared = () => ({ runId: context.runId, promptId: context.promptId, sessionId: context.sessionId })
  return {
    context,
    suite({ step, outcome, startedAt: suiteStart, seconds, output, printed }) {
      const record = {
        type: 'suite', ...shared(), step: step.id, label: step.label,
        command: `${path.basename(step.command)} ${(step.args ?? []).join(' ')}`.slice(0, 400),
        startedAt: suiteStart, seconds: Math.round(seconds * 10) / 10, outcome,
        tests: parseTestCounts(output), outputBytes: Buffer.byteLength(output ?? ''),
        printedTokens: estimateTokens(printed),
      }
      suites.push(record)
      write([record])
    },
    finish({ results, outcome }) {
      const ids = (wanted) => results.filter((result) => result.outcome === wanted && !result.carried).map((result) => result.step.id)
      write([{
        type: 'run', ...shared(), source: context.source, agent: context.agent, worktree: context.worktree,
        base: context.base, head: context.head, tree: context.tree, startedAt,
        seconds: Math.round((performance.now() - started) / 100) / 10, outcome,
        suites: suites.length, tests: suites.reduce((sum, suite) => sum + (suite.tests?.total ?? 0), 0),
        printedTokens: suites.reduce((sum, suite) => sum + suite.printedTokens, 0),
        waived: ids('WAIVED'), blocked: ids('BLOCKED'),
        carried: results.filter((result) => result.carried).map((result) => result.step.id),
      }])
    },
  }
}

// ---------------------------------------------------------------------------------------------
// Claude Code hooks

function readStdin() {
  try { return JSON.parse(readFileSync(0, 'utf8') || '{}') } catch { return {} }
}

/** The folder the hook runs for: the one it names, if this process can use it. */
const hookCwd = (input) => (input.cwd && existsSync(input.cwd) ? input.cwd : process.cwd())

/** UserPromptSubmit: note the prompt, so the runs it starts carry its id. */
function promptHook(input) {
  const cwd = hookCwd(input)
  const command = typeof input.prompt === 'string' && input.prompt.trimStart().startsWith('/')
    ? input.prompt.trimStart().split(/\s/)[0] : null
  writeFileSync(promptPath(cwd), JSON.stringify({
    promptId: `${String(input.session_id ?? 'session').slice(0, 8)}-${Date.now().toString(36)}`,
    sessionId: input.session_id ?? null,
    command,
    transcriptPath: input.transcript_path ?? null,
    startedAt: new Date().toISOString(),
  }, null, 2))
}

/** Stop: if the prompt ran tests, record its runs, suites and token use; then close it. */
function stopHook(input) {
  const cwd = hookCwd(input)
  const file = promptPath(cwd)
  const prompt = readPrompt(file)
  if (!prompt) return
  const endedAt = new Date().toISOString()
  const metrics = metricsPath(cwd)
  const suites = readRecords(metrics).filter((record) => record.type === 'suite' && record.promptId === prompt.promptId)
  if (suites.length > 0) {
    const transcriptPath = input.transcript_path ?? prompt.transcriptPath
    const tokens = transcriptPath && existsSync(transcriptPath)
      ? promptTokens(readFileSync(transcriptPath, 'utf8'), prompt.startedAt)
      : null
    appendRecords(metrics, [{
      type: 'prompt', promptId: prompt.promptId, sessionId: prompt.sessionId, command: prompt.command,
      worktree: cwd, startedAt: prompt.startedAt, endedAt,
      seconds: Math.round((Date.parse(endedAt) - Date.parse(prompt.startedAt)) / 100) / 10,
      runs: new Set(suites.map((suite) => suite.runId)).size, suites: suites.length,
      testSeconds: Math.round(suites.reduce((sum, suite) => sum + suite.seconds, 0) * 10) / 10,
      tests: suites.reduce((sum, suite) => sum + (suite.tests?.total ?? 0), 0),
      tokens,
    }])
  }
  writeFileSync(file, JSON.stringify({ ...prompt, endedAt }, null, 2))
}

// ---------------------------------------------------------------------------------------------
// Report

const seconds = (value) => `${value.toFixed(1)}s`

export function report(file) {
  const chain = verifyChain(file)
  const records = readRecords(file)
  const out = [
    `Test metrics: ${file}`,
    chain.ok ? `chain intact, ${chain.count} records` : `CHAIN BROKEN at line ${chain.brokenAt} of ${chain.count}: a written record was changed, removed or reordered`,
  ]
  const suites = records.filter((record) => record.type === 'suite')

  const bySuite = new Map()
  for (const suite of suites) {
    const row = bySuite.get(suite.step) ?? { runs: 0, seconds: 0, tests: 0, failed: 0, printedTokens: 0 }
    row.runs += 1
    row.seconds += suite.seconds ?? 0
    row.tests += suite.tests?.total ?? 0
    row.failed += suite.tests?.failed ?? (suite.outcome === 'FAILED' ? 1 : 0)
    row.printedTokens += suite.printedTokens ?? 0
    bySuite.set(suite.step, row)
  }
  out.push('', 'By suite (slowest first):')
  for (const [step, row] of [...bySuite].sort((a, b) => b[1].seconds - a[1].seconds)) {
    out.push(`  ${step.padEnd(18)} ${row.runs} runs  ${seconds(row.seconds).padStart(8)}  ${row.tests} tests  ${row.failed} failed  ${row.printedTokens} printed tokens`)
  }

  const prompts = new Map(records.filter((record) => record.type === 'prompt').map((record) => [record.promptId, record]))
  const byPrompt = new Map()
  for (const suite of suites.filter((record) => record.promptId)) {
    const row = byPrompt.get(suite.promptId) ?? { runs: new Set(), suites: 0, seconds: 0 }
    row.runs.add(suite.runId)
    row.suites += 1
    row.seconds += suite.seconds ?? 0
    byPrompt.set(suite.promptId, row)
  }
  out.push('', 'By prompt (most recent last):')
  for (const [promptId, row] of byPrompt) {
    const prompt = prompts.get(promptId)
    const tokens = prompt?.tokens?.total
    out.push(`  ${promptId}${prompt?.command ? ` ${prompt.command}` : ''}  ${row.runs.size} runs  ${row.suites} suites  ${seconds(row.seconds)}  ${tokens === undefined || tokens === null ? 'tokens not recorded' : `${tokens} tokens`}${row.suites > 1 ? '  several suites' : ''}`)
  }
  const outside = suites.filter((record) => !record.promptId)
  if (outside.length) out.push(`  (no prompt) ${outside.length} suites  ${seconds(outside.reduce((sum, suite) => sum + (suite.seconds ?? 0), 0))}`)
  return out.join('\n')
}

// ---------------------------------------------------------------------------------------------
// Entry

function main(argv) {
  if (argv[0] === '--hook') {
    // A hook must never get in the way of the session.
    try {
      const input = readStdin()
      if (argv[1] === 'prompt') promptHook(input)
      else if (argv[1] === 'stop') stopHook(input)
    } catch (error) {
      console.error(`test-metrics hook: ${error.message}`)
    }
    return 0
  }
  const file = metricsPath()
  if (argv[0] === '--path') {
    console.log(file)
    return 0
  }
  if (argv[0] === '--verify') {
    const chain = verifyChain(file)
    console.log(chain.ok ? `${file}: chain intact, ${chain.count} records.` : `${file}: chain broken at line ${chain.brokenAt} of ${chain.count}.`)
    return chain.ok ? 0 : 1
  }
  console.log(report(file))
  return 0
}

if (process.argv[1] && import.meta.url === pathToFileURL(path.resolve(process.argv[1])).href) {
  process.exitCode = main(process.argv.slice(2))
}
