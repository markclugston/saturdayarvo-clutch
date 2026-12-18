import assert from 'node:assert/strict'
import { spawnSync } from 'node:child_process'
import { mkdirSync, mkdtempSync, rmSync, writeFileSync } from 'node:fs'
import { tmpdir } from 'node:os'
import path from 'node:path'
import { after, test } from 'node:test'
import { fileURLToPath } from 'node:url'

const SCRIPT = path.join(path.dirname(fileURLToPath(import.meta.url)), 'check-spec-artifacts.ps1')
const roots = []
after(() => roots.forEach((root) => rmSync(root, { recursive: true, force: true })))

const AFFECTED = '## Affected Code\n\n- `src/a/File.cs`: reads the thing\n'
const SPEC = `# Feature Specification: X\n\n## Requirements\n\n- **FR-001**: The system shows X.\n\n${AFFECTED}`
const PLAN = '# Plan\n\n## Constitution Check\n\n| ID | Applies |\n|----|---------|\n| ARC-001 | Yes |\n\nN/A: ENG-001 (no code)\n\n## Next\n'

/** A repository with a two-principle constitution and the given features ({ folder: { file: text } }). */
function repo(features) {
  const root = mkdtempSync(path.join(tmpdir(), 'spec-artifacts-'))
  roots.push(root)
  const write = (file, text) => {
    mkdirSync(path.dirname(path.join(root, file)), { recursive: true })
    writeFileSync(path.join(root, file), text)
  }
  write('.specify/memory/constitution.md', '# C\n\n## ARC-001 Architecture\n\n## ENG-001 Testing\n')
  write('src/a/File.cs', '')
  for (const [folder, files] of Object.entries(features)) {
    for (const [name, text] of Object.entries(files)) write(`specs/${folder}/${name}`, text)
  }
  return root
}

function check(root, ...args) {
  const shell = process.platform === 'win32' ? 'powershell' : 'pwsh'
  const run = spawnSync(shell, ['-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', SCRIPT, '-Root', root, ...args], { encoding: 'utf8' })
  return { code: run.status, errors: run.stdout.split(/\r?\n/).filter((line) => line.startsWith('ERROR')) }
}

test('a planned feature with its affected code and every constitution ID passes at the plan stage', () => {
  const root = repo({ '001-x': { 'spec.md': SPEC, 'plan.md': PLAN } })
  assert.deepEqual(check(root, '-Stage', 'plan', '-FeatureDir', 'specs/001-x'), { code: 0, errors: [] })
})

test('an affected code path that does not exist is an error', () => {
  const root = repo({ '001-x': { 'spec.md': SPEC.replace('src/a/File.cs', 'src/a/Gone.cs'), 'plan.md': PLAN } })
  assert.deepEqual(check(root, '-Stage', 'plan', '-FeatureDir', 'specs/001-x').errors, [
    'ERROR 001-x: spec.md Affected Code names src/a/Gone.cs, which does not exist',
  ])
})

test('a spec with no Affected Code section, or one that names no path, is an error', () => {
  const root = repo({
    '001-x': { 'spec.md': SPEC.replace(AFFECTED, ''), 'plan.md': PLAN },
    '002-y': { 'spec.md': SPEC.replace(AFFECTED, '## Affected Code\n\nNone\n'), 'plan.md': PLAN },
  })
  assert.deepEqual(check(root, '-Stage', 'plan', '-FeatureDir', 'specs/001-x,specs/002-y').errors, [
    'ERROR 001-x: spec.md has no "## Affected Code" section',
    'ERROR 002-y: spec.md Affected Code names no file or folder',
  ])
})

test('a Constitution Check that omits an ID fails at the plan stage', () => {
  const root = repo({ '001-x': { 'spec.md': SPEC, 'plan.md': PLAN.replace('N/A: ENG-001 (no code)', '') } })
  assert.deepEqual(check(root, '-Stage', 'plan', '-FeatureDir', 'specs/001-x').errors, ['ERROR 001-x: Constitution Check omits: ENG-001'])
})

test('the full check, the default, still requires tasks.md', () => {
  const root = repo({ '001-x': { 'spec.md': SPEC, 'plan.md': PLAN } })
  assert.deepEqual(check(root, '-FeatureDir', 'specs/001-x').errors, ['ERROR 001-x: tasks.md is missing'])
})

test('the auto stage checks only the documents that exist so far', () => {
  const root = repo({ '001-x': { 'spec.md': SPEC } })
  assert.deepEqual(check(root, '-Stage', 'auto', '-FeatureDir', 'specs/001-x'), { code: 0, errors: [] })
})
