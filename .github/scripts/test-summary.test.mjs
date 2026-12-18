import assert from 'node:assert/strict'
import { spawnSync } from 'node:child_process'
import { mkdtempSync, rmSync, writeFileSync } from 'node:fs'
import os from 'node:os'
import path from 'node:path'
import { test } from 'node:test'
import { fileURLToPath } from 'node:url'

const here = path.dirname(fileURLToPath(import.meta.url))
const script = path.join(here, 'test-summary.mjs')
const fixture = (name) => path.join(here, 'fixtures', name)

function run(...args) {
  return spawnSync(process.execPath, [script, ...args], { encoding: 'utf8', maxBuffer: 16 * 1024 * 1024 })
}

function summarise(format, file, suite = 'Sample') {
  const result = run(suite, format, file)
  assert.equal(result.status, 0, result.stderr)
  return result.stdout
}

function summariseText(format, text) {
  const directory = mkdtempSync(path.join(os.tmpdir(), 'test-summary-'))
  try {
    const file = path.join(directory, 'results.xml')
    writeFileSync(file, text)
    return summarise(format, file)
  } finally {
    rmSync(directory, { recursive: true, force: true })
  }
}

const counts = (passed, failed, skipped, total) =>
  `| Passed | Failed | Skipped | Total |\n| --- | --- | --- | --- |\n| ${passed} | ${failed} | ${skipped} | ${total} |`

test('TRX: heading, counts from entries and every test grouped by class', () => {
  const output = summarise('trx', fixture('sample.trx'))

  assert.match(output, /^## Sample — ❌ Failed\n/)
  assert.ok(output.includes(counts(2, 1, 1, 4)), output)
  assert.ok(output.includes('<summary>All tests (4)</summary>'))
  assert.ok(output.includes('| **Sample.Tests.MathTests** | |'))
  assert.ok(output.includes('| Sample.Tests.MathTests.Adds | ✅ Passed |'))
  assert.ok(output.includes('| Sample.Tests.MathTests.Divides | ❌ Failed |'))
  assert.ok(output.includes('| Sample.Tests.TextTests.Later | ⏭️ Skipped |'))
})

test('TRX: a failed test expands to its message and stack trace', () => {
  const output = summarise('trx', fixture('sample.trx'))

  assert.ok(output.includes('<details open><summary>Failed (1)</summary>'))
  assert.ok(output.includes('<details><summary>❌ Sample.Tests.MathTests.Divides</summary>'))
  assert.ok(output.includes('Assert.Equal() Failure\nExpected: <2>\nActual:   <3>'))
  assert.ok(output.includes('at Sample.Tests.MathTests.Divides() in /src/MathTests.cs:line 12'))
  assert.ok(!output.includes('noise'))
})

test('JUnit: names, nested suites, failure and error detail, skipped', () => {
  const output = summarise('junit', fixture('sample.junit.xml'))

  assert.match(output, /^## Sample — ❌ Failed\n/)
  assert.ok(output.includes(counts(1, 2, 1, 4)), output)
  assert.ok(output.includes('| src/math.test.ts › math &gt; adds | ✅ Passed |'))
  assert.ok(output.includes('| src/text.test.ts › later | ⏭️ Skipped |'))
  assert.ok(output.includes('expected 3 to be 2\nAssertionError: expected 3 to be 2'))
  assert.ok(output.includes('❯ src/math.test.ts:12:5 <anonymous> && more'))
  assert.ok(output.includes('TypeError: boom\nat text.test.ts:4'))
  assert.ok(!output.includes('noise'))
})

test('names are escaped in table cells and summaries', () => {
  for (const [format, file] of [['trx', 'sample.trx'], ['junit', 'sample.junit.xml']]) {
    const output = summarise(format, fixture(file))

    assert.ok(output.includes('a&#124;b &lt;i&gt; &#96;c&#96; &amp; d'), output)
    assert.ok(!output.includes('<i>'))
    assert.ok(!output.includes('a|b'))
  }
})

test('failure detail is fenced with more backticks than it contains', () => {
  const output = summarise('junit', fixture('sample.junit.xml'))

  assert.match(output, /\n````text\nexpected 3 to be 2\n[\s\S]*?\n````\n/)
})

test('all passing: Passed heading and no Failed section', () => {
  const output = summariseText('junit', '<testsuite><testcase classname="a" name="b"/></testsuite>')

  assert.match(output, /^## Sample — ✅ Passed\n/)
  assert.ok(output.includes(counts(1, 0, 0, 1)))
  assert.ok(!output.includes('<summary>Failed'))
})

test('a missing result file is Not Run, with no table', () => {
  const output = summarise('trx', fixture('does-not-exist.trx'))

  assert.equal(output, '## Sample — ⚪ Not Run\n\nDid not run: an earlier step failed.\n\n')
})

test('an unreadable result file says so and defers to the step outcome', () => {
  const outputs = [
    summarise('trx', fixture('malformed.trx')),
    summarise('junit', fixture('malformed.junit.xml')),
    summarise('junit', here),
    summariseText('junit', ''),
    summariseText('junit', '<html></html>'),
    summariseText('trx', '<testsuites><testcase name="a"/></testsuites>'),
    summariseText('junit', '<testsuites></testsuites>'),
  ]

  for (const output of outputs) {
    assert.match(output, /^## Sample — ⚠️ Results Unreadable\n/)
    assert.ok(output.includes("The suite's step outcome is the authority."))
    assert.ok(!output.includes('| Passed |'))
  }
})

test('output above 900 KiB truncates the All tests table but never failed tests', () => {
  const passed = Array.from({ length: 12000 }, (_, i) => `<testcase classname="big" name="passes ${i} ${'x'.repeat(100)}"/>`)
  const failed = Array.from({ length: 50 }, (_, i) => `<testcase classname="big" name="fails ${i}"><failure message="no ${i}"/></testcase>`)
  const output = summariseText('junit', `<testsuite>${passed.join('')}${failed.join('')}</testsuite>`)

  assert.ok(Buffer.byteLength(output) <= 900 * 1024)
  assert.equal(output.match(/<summary>❌ /g).length, 50)
  const listed = output.match(/\| (✅ Passed|❌ Failed) \|/g).length
  const left = Number(output.match(/(\d+) rows were left out/)[1])
  assert.equal(listed + left, 12050)
  assert.ok(output.includes(counts(12000, 50, 0, 12050)))
})

test('bad arguments exit non-zero and write no summary', () => {
  for (const args of [[], ['Sample'], ['Sample', 'trx'], ['Sample', 'nunit', fixture('sample.trx')]]) {
    const result = run(...args)

    assert.notEqual(result.status, 0)
    assert.equal(result.stdout, '')
    assert.match(result.stderr, /Usage:/)
  }
})
