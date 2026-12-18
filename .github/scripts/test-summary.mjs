// Turns a TRX or JUnit result file into the Markdown for a GitHub job summary.
// Contract: specs/059-ci-build-test/contracts/test-summary.md
import { readFileSync } from 'node:fs'
import process from 'node:process'

const maxBytes = 900 * 1024
const labels = { passed: '✅ Passed', failed: '❌ Failed', skipped: '⏭️ Skipped' }

// Reads only what TRX and JUnit use. Anything not well formed throws.
function parseXml(source) {
  const token =
    /<!--[\s\S]*?-->|<!\[CDATA\[([\s\S]*?)\]\]>|<\?[\s\S]*?\?>|<!DOCTYPE[^>]*>|<\/([^\s<>/]+)\s*>|<([^\s<>/!?]+)((?:\s+[^\s=<>/]+\s*=\s*(?:"[^"]*"|'[^']*'))*)\s*(\/?)>|([^<]+)/y
  const document = { name: '', attributes: {}, children: [] }
  const open = [document]
  const text = source.replace(/^﻿/, '')

  while (token.lastIndex < text.length) {
    const match = token.exec(text)
    if (!match) throw new Error('Not well-formed XML.')
    const [, cdata, endName, startName, attributes, selfClosing, characters] = match
    const parent = open.at(-1)

    if (cdata !== undefined) {
      parent.children.push(cdata)
    } else if (characters !== undefined) {
      parent.children.push(decode(characters))
    } else if (endName !== undefined) {
      if (open.length === 1 || parent.name !== endName) throw new Error('Mismatched end tag.')
      open.pop()
    } else if (startName !== undefined) {
      const element = { name: startName, attributes: {}, children: [] }
      for (const [, name, double, single] of attributes.matchAll(/([^\s=]+)\s*=\s*(?:"([^"]*)"|'([^']*)')/g)) {
        element.attributes[name] = decode(double ?? single)
      }
      parent.children.push(element)
      if (!selfClosing) open.push(element)
    }
  }

  const root = document.children.find((child) => typeof child !== 'string')
  if (open.length !== 1 || !root) throw new Error('Incomplete XML.')
  return root
}

function decode(value) {
  const named = { amp: '&', lt: '<', gt: '>', quot: '"', apos: "'" }
  return value.replace(/&(#x[0-9a-fA-F]+|#\d+|amp|lt|gt|quot|apos);/g, (whole, entity) => {
    if (entity[0] !== '#') return named[entity]
    const code = entity[1] === 'x' ? parseInt(entity.slice(2), 16) : Number(entity.slice(1))
    return code <= 0x10ffff ? String.fromCodePoint(code) : whole
  })
}

function descendants(element, name, found = []) {
  for (const child of element.children) {
    if (typeof child === 'string') continue
    if (child.name === name) found.push(child)
    descendants(child, name, found)
  }
  return found
}

const child = (element, name) => element?.children.find((item) => item.name === name)
const content = (element) => element?.children.filter((item) => typeof item === 'string').join('').trim() ?? ''
const joinDetail = (...parts) => parts.filter(Boolean).join('\n')

function readTrx(root) {
  if (root.name !== 'TestRun') throw new Error('Not a TRX file.')
  const classes = new Map(
    descendants(root, 'UnitTest').map((unit) => [unit.attributes.id, child(unit, 'TestMethod')?.attributes.className]),
  )

  return descendants(root, 'UnitTestResult').map((result) => {
    const { testId, testName = '', outcome } = result.attributes
    const error = child(child(result, 'Output'), 'ErrorInfo')
    return {
      group: classes.get(testId) ?? '',
      name: testName,
      status: outcome === 'Passed' ? 'passed' : outcome === 'NotExecuted' ? 'skipped' : 'failed',
      detail: joinDetail(content(child(error, 'Message')), content(child(error, 'StackTrace'))),
    }
  })
}

function readJunit(root) {
  if (root.name !== 'testsuites' && root.name !== 'testsuite') throw new Error('Not a JUnit file.')

  return descendants(root, 'testcase').map((testCase) => {
    const { classname = '', name = '' } = testCase.attributes
    const failures = testCase.children.filter((item) => item.name === 'failure' || item.name === 'error')
    return {
      group: classname,
      name: classname ? `${classname} › ${name}` : name,
      status: failures.length ? 'failed' : child(testCase, 'skipped') ? 'skipped' : 'passed',
      detail: joinDetail(...failures.flatMap((failure) => [failure.attributes.message, content(failure)])),
    }
  })
}

// Test names are untrusted: nothing in them may become Markdown or HTML.
function escape(value) {
  const entities = { '&': '&amp;', '<': '&lt;', '>': '&gt;', '|': '&#124;', '`': '&#96;', '[': '&#91;', ']': '&#93;' }
  return value.replace(/[\r\n]+/g, ' ').replace(/[&<>|`[\]]/g, (character) => entities[character])
}

function fenced(value) {
  const text = value.replace(/\r/g, '').replace(/\u001b\[[0-9;]*m/g, '')
  const longest = Math.max(2, ...(text.match(/`+/g) ?? []).map((run) => run.length))
  const fence = '`'.repeat(longest + 1)
  return `${fence}text\n${text}\n${fence}`
}

function render(suite, tests) {
  const count = (status) => tests.filter((test) => test.status === status).length
  const failed = tests.filter((test) => test.status === 'failed')

  const head = [
    `## ${suite} — ${failed.length ? '❌ Failed' : '✅ Passed'}`,
    '',
    '| Passed | Failed | Skipped | Total |',
    '| --- | --- | --- | --- |',
    `| ${count('passed')} | ${failed.length} | ${count('skipped')} | ${tests.length} |`,
    '',
  ]
  if (failed.length) {
    head.push(`<details open><summary>Failed (${failed.length})</summary>`, '')
    for (const test of failed) {
      head.push(`<details><summary>❌ ${escape(test.name)}</summary>`, '')
      head.push(fenced(test.detail || 'No failure detail was recorded.'), '', '</details>', '')
    }
    head.push('</details>', '')
  }
  head.push(`<details><summary>All tests (${tests.length})</summary>`, '', '| Test | Status |', '| --- | --- |')

  const groups = Map.groupBy(tests, (test) => test.group)
  const rows = []
  // Room for the closing tag and the left-out line.
  let size = Buffer.byteLength(head.join('\n')) + 200
  let listed = 0
  truncate: for (const [group, members] of groups) {
    let heading = group ? `| **${escape(group)}** | |\n` : ''
    for (const test of members) {
      const row = `${heading}| ${escape(test.name)} | ${labels[test.status]} |`
      size += Buffer.byteLength(row) + 1
      if (size > maxBytes) break truncate
      rows.push(row)
      heading = ''
      listed += 1
    }
  }
  const left = tests.length - listed
  const note = left ? ['', `${left} rows were left out to keep the summary within its size limit.`] : []

  return [...head, ...rows, ...note, '', '</details>', '', ''].join('\n')
}

function summarise(suite, format, file) {
  let tests
  try {
    tests = (format === 'trx' ? readTrx : readJunit)(parseXml(readFileSync(file, 'utf8')))
    // A run that recorded nothing must not be shown as passed.
    if (!tests.length) throw new Error('No test results.')
  } catch (error) {
    return error.code === 'ENOENT'
      ? `## ${suite} — ⚪ Not Run\n\nDid not run: an earlier step failed.\n\n`
      : `## ${suite} — ⚠️ Results Unreadable\n\nThe results could not be read. The suite's step outcome is the authority.\n\n`
  }
  return render(suite, tests)
}

const [suite, format, file] = process.argv.slice(2)
if (!suite || !['trx', 'junit'].includes(format) || !file) {
  process.stderr.write('Usage: node .github/scripts/test-summary.mjs <suite-name> <trx|junit> <result-file>\n')
  process.exitCode = 2
} else {
  process.stdout.write(summarise(suite, format, file))
}
