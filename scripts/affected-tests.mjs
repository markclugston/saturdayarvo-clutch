#!/usr/bin/env node
/**
 * Works out which builds, checks and tests a change needs, runs them, and records a pass so the
 * pre-commit hook can refuse a commit whose exact content was not verified (ENG-001).
 *
 *   node scripts/affected-tests.mjs                 Print the plan for uncommitted changes (vs HEAD).
 *   node scripts/affected-tests.mjs --run           Run the plan; on success record the verified tree.
 *   node scripts/affected-tests.mjs --base main     Plan over everything since main (a whole feature).
 *   node scripts/affected-tests.mjs --run --waive integration-e2e
 *                                                   Skip named steps. Only with the user's approval.
 *   node scripts/affected-tests.mjs --verify-map    Check that scripts/affected-tests.json covers every
 *                                                   spec, web feature and API source file.
 *   node scripts/affected-tests.mjs --verify-commit Used by .githooks/pre-commit. After a verified run,
 *                                                   later edits needing only quick checks (task ticks,
 *                                                   validation notes) are checked by the hook itself.
 *   node scripts/affected-tests.mjs --install-hook  Point git at .githooks and register the merge driver
 *                                                   for specs/test-runs.json (once per clone).
 *
 * Every test suite that runs is recorded by scripts/test-metrics.mjs: its time, outcome and test counts.
 *
 * A step that passed is not repeated: until the next commit it reruns only for what changed since
 * it passed, narrowed to that. --full ignores what has passed.
 *
 * How tests are chosen
 * - A web file whose only changes are layout and comments needs the build and lint, no tests.
 * - Local runs test the functionality that changed; CI runs every suite. Shared components,
 *   configuration, dependencies, browser helpers and server wiring get a startup check instead of
 *   everything that uses them.
 * - A change in src/lib follows only the importers of the exports it can alter.
 * - Web source: a feature file and the feature files that import it, transitively. A shared file
 *   (components, styles) selects only the areas naming it; its unit tests still follow every
 *   importer. A src/lib change that can be traced to what uses it follows those importers.
 *   The files reached select areas in scripts/affected-tests.json, and the areas give the
 *   browser specs and a style-guide filter. Vitest picks unit tests itself (`vitest related`).
 * - A changed spec runs itself; a changed style-guide test runs by its title; a changed e2e
 *   helper runs the specs importing it; a changed Playwright config runs its whole suite.
 * - API source: areas by path prefix give .NET test folders and real-API specs; test classes
 *   that name a changed type are added. Changed test classes run themselves.
 * - Anything a web or API source change reaches that no area covers stops the plan: add it to
 *   the map rather than let it go untested.
 */
import { spawnSync } from 'node:child_process'
import { createHash } from 'node:crypto'
import { existsSync, readdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs'
import net from 'node:net'
import path from 'node:path'
import { fileURLToPath, pathToFileURL } from 'node:url'
import { changedExports, importsAny, sameCode } from './code-shape.mjs'
import { MERGE_DRIVER, metricsFiles, startRun } from './test-metrics.mjs'

export { sameCode }

export const ROOT = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..')
const WEB = 'src/clutch-web'
const WEB_SRC = `${WEB}/src/`
const E2E = `${WEB}/e2e/`
const API = 'src/Clutch.API/'
const TESTS = 'tests/Clutch.API.Tests/'
const SOLUTION = 'saturdayarvo-clutch.slnx'
const TEST_PROJECT = 'tests/Clutch.API.Tests'
const SQL_TRAIT = 'Category=SqlServer'
const STYLE_SPEC = 'style-guide.spec.ts'
const INTEGRATION = '@integration'
// One quick journey per suite, to show the app still starts and serves. CI runs the rest.
const STARTUP_CHECK = { mocked: 'startup.spec.ts', integration: 'categories-groups.spec.ts', styleGuide: 'sign-in' }
const ALL = '*'
const SELECTOR = /^scripts\/(?:affected-tests|code-shape)\.(?:mjs|json)$/

const posix = (file) => file.replaceAll('\\', '/')
const unique = (items) => [...new Set(items)].sort()

// ---------------------------------------------------------------------------------------------
// Repository access (kept behind small functions so the tests can supply their own files)

function git(args, options = {}) {
  const result = spawnSync('git', args, { cwd: ROOT, encoding: 'utf8', maxBuffer: 64 * 1024 * 1024, ...options })
  if (result.status !== 0) {
    throw new Error(`git ${args.join(' ')} failed: ${result.stderr.trim()}`)
  }
  return result.stdout
}

const lines = (text) => text.split(/\r?\n/).map((line) => line.trim()).filter(Boolean)

/** Files changed since `base` in the working tree (or in the index with `staged`), plus untracked ones. */
export function changedFiles({ base = 'HEAD', staged = false } = {}) {
  if (staged) {
    return unique(lines(git(['diff', '--cached', '--name-only', '--no-renames', base])))
  }
  return unique([
    ...lines(git(['diff', '--name-only', '--no-renames', base])),
    ...lines(git(['ls-files', '--others', '--exclude-standard'])),
  ])
}

/** The diff of one file against `base`, without context, for finding the changed lines. */
function fileDiff(file, { base = 'HEAD', staged = false, to } = {}) {
  return git(['diff', '-U0', ...(staged ? ['--cached'] : []), base, ...(to ? [to] : []), '--', file])
}

/** A file as it was at `base` and as it is now, or null when it was added or removed. */
function versions(file, { base = 'HEAD', staged = false, to } = {}) {
  try {
    const before = git(['show', `${base}:${file}`])
    const after = to || staged ? git(['show', `${to ?? ''}:${file}`]) : readFileSync(path.join(ROOT, file), 'utf8')
    return { before, after }
  } catch {
    return null
  }
}

/** The tree the working tree would commit as, with every change and untracked file added. */
export function workingTree() {
  const index = path.resolve(ROOT, git(['rev-parse', '--git-path', 'clutch-verify-index']).trim())
  const env = { ...process.env, GIT_INDEX_FILE: index }
  try {
    git(['read-tree', 'HEAD'], { env })
    git(['add', '-A'], { env })
    return git(['write-tree'], { env }).trim()
  } finally {
    rmSync(index, { force: true })
  }
}

const stampPath = () => path.resolve(ROOT, git(['rev-parse', '--git-path', 'clutch-verified.json']).trim())
const head = () => git(['rev-parse', 'HEAD']).trim()

function listFiles(directory, filter) {
  const found = []
  const walk = (relative) => {
    for (const entry of readdirSync(path.join(ROOT, relative), { withFileTypes: true })) {
      const child = `${relative}/${entry.name}`
      if (entry.isDirectory()) {
        if (!['node_modules', 'bin', 'obj', 'dist', 'TestResults', 'test-results'].includes(entry.name)) walk(child)
      } else if (filter(child)) {
        found.push(child)
      }
    }
  }
  if (existsSync(path.join(ROOT, directory))) walk(directory)
  return found
}

export function loadMap() {
  return JSON.parse(readFileSync(path.join(ROOT, 'scripts/affected-tests.json'), 'utf8'))
}

// ---------------------------------------------------------------------------------------------
// Web import graph

const IMPORT = /(?:import|export)\s[^'"]*?from\s*['"]([^'"]+)['"]|import\s*\(\s*['"]([^'"]+)['"]\s*\)|import\s+['"]([^'"]+)['"]/g
const SOURCE = /\.(?:tsx?|mts|mjs|js|css|json)$/

/** Resolves an import to a repository path, or null for a package. */
export function resolveImport(from, specifier, exists) {
  let target
  if (specifier.startsWith('@/')) target = `${WEB_SRC}${specifier.slice(2)}`
  else if (specifier.startsWith('.')) target = path.posix.normalize(`${path.posix.dirname(from)}/${specifier}`)
  else return null
  // Code imports `./x.js` for `./x.ts` in node-style files.
  const stem = target.replace(/\.(?:js|mjs)$/, '')
  const candidates = [target, `${stem}.ts`, `${stem}.tsx`, `${target}.ts`, `${target}.tsx`, `${target}/index.ts`, `${target}/index.tsx`]
  return candidates.find(exists) ?? null
}

/** importer lists: file -> files that import it. `sources` maps each file to its text. */
export function reverseGraph(sources) {
  const exists = (file) => file in sources
  const importers = {}
  for (const [file, text] of Object.entries(sources)) {
    for (const match of text.matchAll(IMPORT)) {
      const target = resolveImport(file, match[1] ?? match[2] ?? match[3], exists)
      if (target) (importers[target] ??= []).push(file)
    }
  }
  return importers
}

export function webSources() {
  const sources = {}
  for (const file of [...listFiles(`${WEB}/src`, (f) => SOURCE.test(f)), ...listFiles(`${WEB}/e2e`, (f) => SOURCE.test(f))]) {
    sources[file] = readFileSync(path.join(ROOT, file), 'utf8')
  }
  return sources
}

const isFeature = (file) => file.startsWith(`${WEB_SRC}features/`)
const isUnitTest = (file) => /\.test\.[cm]?[jt]sx?$/.test(file) || file.startsWith(`${WEB_SRC}test/`)

/**
 * The changed files and everything importing them. From a feature file only other feature
 * files are followed: App.tsx imports every feature, and following it would select every journey.
 */
export function reach(changed, importers) {
  const seen = new Set(changed)
  const queue = [...changed]
  while (queue.length > 0) {
    const file = queue.shift()
    for (const importer of importers[file] ?? []) {
      if (seen.has(importer) || isUnitTest(importer)) continue
      if (isFeature(file) && !isFeature(importer) && !importer.startsWith(E2E)) continue
      seen.add(importer)
      queue.push(importer)
    }
  }
  return [...seen]
}

/**
 * The importers of a changed module that use something the change can alter, or null to follow
 * them all. `sources` maps each file to its text.
 */
export function affectedImporters(file, before, after, importers = [], sources = {}) {
  const names = changedExports(before, after, file)
  if (!names) return null
  const exists = (each) => each in sources
  return importers.filter((importer) => importsAny(sources[importer], importer, names,
    (specifier) => resolveImport(importer, specifier, exists) === file))
}

// ---------------------------------------------------------------------------------------------
// Style-guide test titles from changed lines

const TEST_START = /^\s*test(?:\.describe)?\(\s*(['`])((?:(?!\1).)*)/
const TOP_LEVEL = /^(?:export\s+)?(?:async\s+)?(?:function|const|let|class|type)\b|^for\s*\(/

/** Changed new-side line numbers from a `git diff -U0`. Deleted lines count as the line after them. */
export function changedLines(diff) {
  const found = []
  for (const match of diff.matchAll(/^@@ -\d+(?:,\d+)? \+(\d+)(?:,(\d+))? @@/gm)) {
    const start = Number(match[1])
    const count = match[2] === undefined ? 1 : Number(match[2])
    for (let line = start; line < start + Math.max(count, 1); line += 1) found.push(line)
  }
  return found
}

/**
 * The titles of the tests the changed lines fall in, as a -g filter, or ALL when a change is
 * outside every test (shared setup or a helper), since any test may use it.
 */
export function styleGuideFilter(text, lineNumbers) {
  const source = text.split(/\r?\n/)
  const titles = new Set()
  for (const lineNumber of lineNumbers) {
    // Lines outside every test are shared setup: the changed tests are still the ones to run.
    let title = null
    for (let index = Math.min(lineNumber, source.length) - 1; index >= 0; index -= 1) {
      const line = source[index]
      const test = TEST_START.exec(line)
      if (test) {
        // A template title is cut at its first placeholder: the fixed text before it still selects.
        title = test[2].split('${')[0].replace(/[\s[(]+$/, '').trim()
        break
      }
      // A helper or shared setup line: any test may depend on it.
      if (TOP_LEVEL.test(line)) break
    }
    if (title) titles.add(title)
  }
  return [...titles].map((title) => title.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')).join('|') || ALL
}

// ---------------------------------------------------------------------------------------------
// Playwright configs

export function integrationSpecs() {
  const config = readFileSync(path.join(ROOT, WEB, 'playwright.integration.config.ts'), 'utf8')
  const block = /testMatch:\s*\[([\s\S]*?)\]/.exec(config)?.[1] ?? ''
  return [...block.matchAll(/'([^']+\.spec\.ts)'/g)].map((match) => match[1])
}

/** The specs the default config runs: every spec except the real-API and style-guide ones. */
export function mockedSpecs() {
  const integration = integrationSpecs()
  return allSpecs().filter((spec) => spec !== STYLE_SPEC && !integration.includes(spec))
}

export function allSpecs() {
  return listFiles(`${WEB}/e2e`, (file) => file.endsWith('.spec.ts')).map((file) => path.posix.basename(file))
}

// ---------------------------------------------------------------------------------------------
// The plan

const areaMatches = (area, file) => (area.paths ?? []).some((prefix) => file === prefix || file.startsWith(prefix))

/**
 * Works out what a set of changed files needs. Pure apart from the `repo` functions passed in,
 * so it can be tested with made-up files.
 */
export function computePlan(changed, repo) {
  const map = repo.map
  const areas = Object.entries(map.areas)
  const plan = {
    reasons: [],
    unmapped: [],
    dotnetBuild: false,
    dotnetFolders: new Set(),
    dotnetClasses: new Set(),
    dotnetAll: false,
    webBuild: false,
    lintFiles: new Set(),
    lintAll: false,
    vitestFiles: new Set(),
    vitestAll: false,
    specs: new Set(),
    mockedAll: false,
    integrationAll: false,
    styleGuide: new Set(),
    nodeTests: new Set(),
    agentConfig: false,
    taskFiles: new Set(),
    specDirs: new Set(),
    codeIndex: false,
    npmAudit: false,
    dotnetAudit: false,
  }
  const reason = (text) => plan.reasons.push(text)
  // From web code an area adds browser tests only: its .NET tests cover the API, which did not change.
  const useArea = ([name, area], because, fromWeb = false) => {
    for (const spec of area.specs ?? []) {
      if (spec === INTEGRATION) plan.integrationAll = true
      else plan.specs.add(spec)
    }
    if (area.styleGuide) plan.styleGuide.add(area.styleGuide)
    for (const folder of fromWeb ? [] : area.dotnet ?? []) {
      if (folder === ALL) plan.dotnetAll = true
      else plan.dotnetFolders.add(folder)
    }
    if (!fromWeb && area.dotnet?.length) plan.dotnetBuild = true
    reason(`${because} -> area ${name}`)
  }

  const startupCheck = (suite, because) => {
    if (suite === 'styleGuide') plan.styleGuide.add(STARTUP_CHECK.styleGuide)
    else plan.specs.add(STARTUP_CHECK[suite])
    reason(`${because} -> startup check`)
  }

  const webChanged = changed.filter((file) => file.startsWith(`${WEB}/`))
  const webSource = webChanged.filter((file) => file.startsWith(WEB_SRC) && SOURCE.test(file))
  const e2eChanged = webChanged.filter((file) => file.startsWith(E2E))

  // Layout and comments cannot fail a test: the build and lint are all they need.
  const formatOnly = new Set(webChanged.filter((file) => /\.tsx?$/.test(file) && repo.sameCode?.(file)))
  const tested = (file) => !formatOnly.has(file)
  formatOnly.forEach((file) => reason(`${file}: only layout or comments changed -> build and lint`))

  // Web build, lint and unit tests.
  if (webChanged.some((file) => !file.endsWith('.md') && !file.includes('-snapshots/'))) {
    plan.webBuild = true
    for (const file of webChanged) {
      if (/\.(?:[cm]?[jt]sx?)$/.test(file) && repo.exists(file)) plan.lintFiles.add(file)
    }
  }
  const webConfig = webChanged.filter(tested).filter((file) =>
    /^src\/clutch-web\/(?:package(?:-lock)?\.json|vite\.config\.ts|tsconfig[^/]*\.json|eslint\.config\.js)$/.test(file)
    || file.startsWith(`${WEB}/eslint-rules/`) || file === `${WEB_SRC}test/setup.ts`)
  if (webConfig.length > 0) {
    plan.lintAll = true
    startupCheck('mocked', `web tooling changed (${webConfig.join(', ')}): whole lint`)
  }
  for (const file of webChanged.filter(tested)) {
    // Every unit test loads the setup file, so relating to it would run them all.
    if (file === `${WEB_SRC}test/setup.ts`) continue
    if (file.startsWith(WEB_SRC) || file.startsWith(`${WEB}/eslint-rules/`)) plan.vitestFiles.add(file)
  }
  if (webChanged.some((file) => /package(?:-lock)?\.json$/.test(file))) {
    plan.npmAudit = true
    startupCheck('mocked', 'web dependencies changed')
    startupCheck('styleGuide', 'web dependencies changed')
  }

  // Web source -> areas.
  if (webSource.some(tested)) {
    const sources = webSource.filter(tested)
    // A shared module is followed only through the importers of what changed in it.
    const importers = { ...repo.importers }
    for (const file of sources.filter((each) => each.startsWith(`${WEB_SRC}lib/`) && each.endsWith('.ts'))) {
      const narrowed = repo.narrowImporters?.(file)
      if (narrowed) importers[file] = narrowed
    }
    // Features are followed to the features using them. A shared file is not followed to every
    // screen, except a module whose change was traced to the importers it can alter.
    const followed = new Set(sources.filter((file) => isFeature(file) || importers[file] !== repo.importers[file]))
    const reached = unique([...reach([...followed], importers), ...sources])
    for (const file of sources.filter((each) => !followed.has(each) && !isUnitTest(each))) {
      startupCheck('mocked', `${file} is shared`)
      startupCheck('styleGuide', `${file} is shared`)
    }
    for (const file of sources) {
      if (isUnitTest(file)) continue
      const own = reach([file], repo.importers).filter((each) => !isUnitTest(each))
      const hit = areas.filter(([, area]) => own.some((each) => areaMatches(area, each)))
      if (hit.length === 0) plan.unmapped.push(file)
    }
    // A spec that imports web source directly (shared samples, for example) runs too.
    for (const spec of reached.filter((file) => file.startsWith(E2E) && file.endsWith('.spec.ts'))) {
      const name = path.posix.basename(spec)
      if (name === STYLE_SPEC) plan.styleGuide.add(ALL)
      else plan.specs.add(name)
      reason(`${spec} imports changed web source`)
    }
    for (const entry of areas) {
      const via = reached.find((file) => !isUnitTest(file) && areaMatches(entry[1], file))
      if (via) useArea(entry, `${via} (reached from ${sources.length} changed web file(s))`, true)
    }
    // Parity samples are read by .NET tests too.
    for (const file of sources.filter((each) => each.startsWith(`${WEB_SRC}test/`) && each.endsWith('.json'))) {
      for (const test of repo.testsMentioning(path.posix.basename(file))) plan.dotnetClasses.add(test)
      plan.dotnetBuild = true
    }
  }

  // Browser specs and their helpers.
  for (const file of e2eChanged.filter(tested)) {
    const name = path.posix.basename(file)
    if (name === STYLE_SPEC) {
      const filter = repo.styleGuideFilter(file)
      plan.styleGuide.add(filter)
      reason(`${file} changed -> style guide ${filter === ALL ? '(shared setup changed: all of it)' : `tests: ${filter}`}`)
    } else if (name.endsWith('.spec.ts')) {
      plan.specs.add(name)
      reason(`${file} changed -> runs itself`)
    } else if (!file.includes('-snapshots/')) {
      const users = reach([file], repo.importers).filter((each) => each.endsWith('.spec.ts')).map((each) => path.posix.basename(each))
      const integration = repo.integrationSpecs?.() ?? []
      if (users.includes(STYLE_SPEC)) startupCheck('styleGuide', `${file} changed`)
      if (/integration|test-api/.test(name) || users.some((spec) => integration.includes(spec))) startupCheck('integration', `${file} changed`)
      if (users.some((spec) => spec !== STYLE_SPEC && !integration.includes(spec))) startupCheck('mocked', `${file} changed`)
    }
  }
  for (const file of webChanged.filter(tested).filter((each) => /\/playwright(?:\.(\w[\w-]*))?\.config\.ts$/.test(each))) {
    startupCheck(file.includes('integration') ? 'integration' : file.includes('style-guide') ? 'styleGuide' : 'mocked', `${file} changed`)
  }

  // API source and tests.
  for (const file of changed.filter((each) => each.startsWith(API) || each.startsWith(TESTS) || /^(?:Directory\.(?:Build|Packages)\.props|global\.json|[^/]+\.slnx)$/.test(each))) {
    if (file.endsWith('.md') || file.endsWith('.http')) continue
    plan.dotnetBuild = true
    if (file.startsWith(TESTS)) {
      const name = path.posix.basename(file).replace(/\.cs$/, '')
      if (name.endsWith('Tests')) plan.dotnetClasses.add(name)
      else {
        const users = repo.testsMentioning(name)
        if (users.length > 0) users.forEach((each) => plan.dotnetClasses.add(each))
        else plan.dotnetFolders.add('Security')
        reason(`${file} changed -> ${users.length ? `tests using it: ${users.join(', ')}` : 'test project setup: startup check'}`)
      }
      continue
    }
    const hit = areas.filter(([, area]) => areaMatches(area, file))
    if (hit.length === 0) plan.unmapped.push(file)
    hit.forEach((entry) => useArea(entry, file))
    if (file.endsWith('.cs') && !file.includes('/Migrations/')) {
      const type = path.posix.basename(file, '.cs').replace(/Configuration$/, '')
      repo.testsMentioning(type).forEach((each) => plan.dotnetClasses.add(each))
    }
    if (/\.csproj$|Directory\.Packages\.props$/.test(file)) plan.dotnetAudit = true
  }

  // Scripts and agent configuration.
  for (const file of changed) {
    if (/^(?:scripts|\.specify\/tools|\.github\/scripts)\/.*\.mjs$/.test(file) || /^\.specify\/tools\/.*\.ps1$/.test(file) || /^scripts\/.*\.json$/.test(file) || file.startsWith('.github/scripts/fixtures/')) {
      const directory = path.posix.dirname(file.startsWith('.github/scripts/fixtures/') ? '.github/scripts/x' : file)
      for (const test of repo.nodeTestsIn(directory)) plan.nodeTests.add(test)
    }
    if (/^specs\/[^/]+\/tasks\.md$/.test(file)) plan.taskFiles.add(file)
    const feature = /^(specs\/[^/]+)\/(?:spec|plan)\.md$/.exec(file)
    if (feature) plan.specDirs.add(feature[1])
    // Adding or removing a file (a rename is both) can break a pointer in the index or add an area it lacks.
    if (file === '.specify/docs/code-index.md' || /^(?:src|tests|scripts|\.specify\/tools|\.github|\.githooks)\//.test(file) && repo.addedOrRemoved?.(file)) plan.codeIndex = true
    if (/^\.claude\/(?:skills\/clutch-|rules\/)|^\.github\/(?:skills\/clutch-|instructions\/)/.test(file)) plan.agentConfig = true
  }
  if (changed.some((file) => SELECTOR.test(file))) plan.verifyMap = true

  if (plan.dotnetFolders.size > 0 || plan.dotnetClasses.size > 0) plan.dotnetBuild = true
  return plan
}

// Checks that take seconds and need no build, so the hook can run them itself.
const QUICK_STEPS = ['verify-map', 'agent-config', 'code-index', 'spec-artifacts', 'task-evidence', 'script-tests']

/** The steps if every one is quick, else null: the change needs a full --run. */
export function quickSteps(steps) {
  return steps.every((step) => QUICK_STEPS.includes(step.id)) ? steps : null
}

/** The plan as the commands to run, in order. */
export function planSteps(plan, mocked, integration) {
  const steps = []
  const add = (step) => steps.push(step)
  const style = plan.styleGuide.has(ALL) ? ALL : unique([...plan.styleGuide].flatMap((filter) => filter.split('|'))).join('|')
  const mockedSpecs = plan.mockedAll ? [] : [...plan.specs].filter((spec) => !integration.includes(spec) && spec !== STYLE_SPEC)
  const integrationSpecsToRun = plan.integrationAll ? [] : [...plan.specs].filter((spec) => integration.includes(spec))
  const web = (script, ...args) => ({ command: process.execPath, args: [`node_modules/${script}`, ...args], cwd: WEB })

  if (plan.verifyMap) add({ id: 'verify-map', label: 'Coverage map is complete', command: process.execPath, args: ['scripts/affected-tests.mjs', '--verify-map'], cwd: '.' })
  if (plan.agentConfig) {
    add({
      id: 'agent-config',
      label: 'Claude and Copilot configuration in sync',
      command: process.platform === 'win32' ? 'powershell' : 'pwsh',
      args: ['-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', '.specify/tools/sync-agent-config.ps1', '-Check'],
      cwd: '.',
    })
  }
  if (plan.codeIndex) add({ id: 'code-index', label: 'Code index paths exist and cover every area', command: process.execPath, args: ['.specify/tools/check-code-index.mjs'], cwd: '.' })
  if (plan.specDirs.size > 0) {
    add({
      id: 'spec-artifacts',
      label: 'Spec and plan checks (affected code, Constitution Check)',
      command: process.platform === 'win32' ? 'powershell' : 'pwsh',
      args: ['-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', '.specify/tools/check-spec-artifacts.ps1', '-Stage', 'auto', '-FeatureDir', [...plan.specDirs].join(',')],
      cwd: '.',
    })
  }
  if (plan.taskFiles.size > 0) add({ id: 'task-evidence', label: 'Ticked tasks have their test files', command: process.execPath, args: ['.specify/tools/check-task-evidence.mjs', ...plan.taskFiles], cwd: '.' })
  if (plan.nodeTests.size > 0) add({ id: 'script-tests', label: 'Script tests', command: process.execPath, args: ['--test', ...plan.nodeTests], cwd: '.' })
  if (plan.dotnetBuild) add({ id: 'dotnet-build', label: '.NET build', command: 'dotnet', args: ['build', SOLUTION, '-v', 'q', '-clp:ErrorsOnly', '-nologo'], cwd: '.' })
  if (plan.webBuild) {
    add({ id: 'web-build', label: 'Web build (tsc -b, includes e2e types; vite build)', ...web('typescript/bin/tsc', '-b') })
    steps.at(-1).then = { ...web('vite/bin/vite.js', 'build', '--logLevel', 'error') }
  }
  if (plan.lintAll || plan.lintFiles.size > 0) {
    add({ id: 'web-lint', label: plan.lintAll ? 'Lint (all)' : `Lint (${plan.lintFiles.size} changed files)`, ...web('eslint/bin/eslint.js', '--max-warnings=0', ...(plan.lintAll ? ['.'] : [...plan.lintFiles].map((file) => path.posix.relative(WEB, file)))) })
  }
  if (plan.vitestAll || plan.vitestFiles.size > 0) {
    add({
      id: 'web-unit',
      label: plan.vitestAll ? 'Unit tests (all)' : 'Unit tests related to the changed files',
      ...(plan.vitestAll
        ? web('vitest/vitest.mjs', 'run', '--reporter=dot')
        : web('vitest/vitest.mjs', 'related', ...[...plan.vitestFiles].map((file) => path.posix.relative(WEB, file)), '--run', '--reporter=dot', '--passWithNoTests')),
    })
  }
  if (plan.dotnetAll || plan.dotnetFolders.size > 0 || plan.dotnetClasses.size > 0) {
    const filter = plan.dotnetAll ? null : [
      ...[...plan.dotnetFolders].flatMap((folder) => [`FullyQualifiedName~Clutch.API.Tests.Unit.${folder}.`, `FullyQualifiedName~Clutch.API.Tests.Integration.${folder}.`]),
      ...[...plan.dotnetClasses].map((name) => `FullyQualifiedName~.${name}.`),
    ].join('|')
    add({
      id: 'dotnet-test',
      label: plan.dotnetAll ? '.NET tests (all)' : `.NET tests (${[...plan.dotnetFolders, ...plan.dotnetClasses].join(', ')})`,
      command: 'dotnet',
      args: ['test', TEST_PROJECT, '--no-build', '-v', 'q', '--logger', 'console;verbosity=minimal', ...(filter ? ['--filter', filter] : [])],
      cwd: '.',
      needs: ['dotnet-build'],
      docker: true,
    })
  }
  if (plan.mockedAll || mockedSpecs.length > 0) {
    add({ id: 'mocked-e2e', label: `Browser specs, mocked API (${plan.mockedAll ? 'all' : mockedSpecs.join(', ')})`, ...web('@playwright/test/cli.js', 'test', ...mockedSpecs, '--reporter=line'), specs: plan.mockedAll ? mocked : mockedSpecs })
  }
  if (style) {
    add({ id: 'style-guide', label: `Style guide (${style === ALL ? 'all' : style})`, ...web('@playwright/test/cli.js', 'test', '--config', 'playwright.style-guide.config.ts', ...(style === ALL ? [] : ['-g', style]), '--reporter=line') })
  }
  if (plan.integrationAll || integrationSpecsToRun.length > 0) {
    add({
      id: 'integration-e2e',
      label: `Browser specs, real API (${plan.integrationAll ? 'all' : integrationSpecsToRun.join(', ')})`,
      ...web('@playwright/test/cli.js', 'test', '--config', 'playwright.integration.config.ts', ...integrationSpecsToRun, '--reporter=line'),
      specs: plan.integrationAll ? integration : integrationSpecsToRun,
      needs: plan.dotnetBuild ? ['dotnet-build'] : [],
      docker: true,
      ports: [5173, 7180],
    })
  }
  if (plan.npmAudit) add({ id: 'npm-audit', label: 'npm audit', command: process.platform === 'win32' ? 'npm.cmd' : 'npm', args: ['audit', '--omit=dev'], cwd: WEB, shell: process.platform === 'win32' })
  if (plan.dotnetAudit) add({ id: 'dotnet-audit', label: 'Vulnerable NuGet packages', command: 'dotnet', args: ['list', SOLUTION, 'package', '--vulnerable', '--include-transitive'], cwd: '.', failOn: /has the following vulnerable packages/ })
  return steps
}

// ---------------------------------------------------------------------------------------------
// Steps that already passed

/**
 * Splits the plan into what must run and what an earlier pass still covers. `passed` maps a step id
 * to the tree it passed on; `stepsSince(tree)` plans what changed after that tree, or returns null
 * when that cannot be worked out. A covered step runs again only as far as that later plan asks.
 */
export function resumeSteps(full, passed, stepsSince) {
  const run = new Map()
  for (const step of full) {
    const since = passed[step.id] ? stepsSince(passed[step.id]) : null
    if (!since) run.set(step.id, step)
    else {
      const narrowed = since.find((each) => each.id === step.id)
      if (narrowed) run.set(step.id, step.needs ? { ...narrowed, needs: step.needs } : narrowed)
    }
  }
  // A build another step needs is made again, not trusted to still be on disk.
  for (const step of [...run.values()]) {
    for (const need of step.needs ?? []) {
      const built = full.find((each) => each.id === need)
      if (built && !run.has(need)) run.set(need, built)
    }
  }
  return {
    run: full.flatMap((step) => run.get(step.id) ?? []),
    carried: full.filter((step) => !run.has(step.id)),
  }
}

// ---------------------------------------------------------------------------------------------
// Map verification

export function verifyMap(map, { specs, features, apiFiles }) {
  const problems = []
  const areas = Object.values(map.areas)
  const mappedSpecs = new Set(areas.flatMap((area) => area.specs ?? []))
  for (const spec of specs) {
    if (!mappedSpecs.has(spec)) problems.push(`spec ${spec} is in no area`)
  }
  for (const spec of mappedSpecs) {
    if (spec !== INTEGRATION && !specs.includes(spec)) problems.push(`area names ${spec}, which does not exist`)
  }
  for (const feature of features) {
    if (!areas.some((area) => areaMatches(area, `${feature}/x.tsx`))) problems.push(`web feature ${feature} is in no area`)
  }
  for (const file of apiFiles) {
    if (!areas.some((area) => areaMatches(area, file))) problems.push(`API file ${file} is in no area`)
  }
  return problems
}

// ---------------------------------------------------------------------------------------------
// Running

function dockerUp() {
  return spawnSync('docker', ['info', '--format', '{{.ServerVersion}}'], { encoding: 'utf8' }).status === 0
}

function portFree(port) {
  return new Promise((resolve) => {
    const server = net.createServer()
    server.once('error', () => resolve(false))
    server.once('listening', () => server.close(() => resolve(true)))
    server.listen(port, '0.0.0.0')
  })
}

function runCommand(step) {
  const result = spawnSync(step.command, step.args, {
    cwd: path.join(ROOT, step.cwd),
    encoding: 'utf8',
    maxBuffer: 256 * 1024 * 1024,
    shell: step.shell ?? false,
    env: { ...process.env, FORCE_COLOR: '0' },
  })
  const output = `${result.stdout ?? ''}${result.stderr ?? ''}${result.error ? String(result.error) : ''}`
  const failed = result.status !== 0 || (step.failOn?.test(output) ?? false)
  return { failed, output }
}

/** Fails a step whose named specs did not all run: Playwright skips an ignored spec silently. */
function missingSpecs(step, output) {
  return (step.specs ?? []).filter((spec) => !output.includes(spec))
}

async function run(steps, { waived, verbose, onResult, metrics }) {
  const results = []
  const status = {}
  for (const step of steps) {
    if (waived.includes(step.id)) {
      status[step.id] = 'waived'
      results.push({ step, outcome: 'WAIVED' })
      console.log(`WAIVED   ${step.label}`)
      continue
    }
    const blockedBy = (step.needs ?? []).find((need) => status[need] && status[need] !== 'passed' && status[need] !== 'waived')
    let blocked = blockedBy ? `needs ${blockedBy}, which did not pass` : null
    if (!blocked && step.docker && !dockerUp()) blocked = 'Docker is not running'
    if (!blocked && step.ports) {
      const busy = []
      for (const port of step.ports) if (!(await portFree(port))) busy.push(port)
      if (busy.length) blocked = `port ${busy.join(' and ')} in use (a dev server?); the real-API suite starts its own`
    }
    if (blocked) {
      status[step.id] = 'blocked'
      results.push({ step, outcome: 'BLOCKED', detail: blocked })
      console.log(`BLOCKED  ${step.label}: ${blocked}`)
      continue
    }
    const running = `RUNNING  ${step.label}`
    process.stdout.write(`${running}\n`)
    const clock = performance.now()
    let { failed, output } = runCommand(step)
    let allOutput = output
    if (!failed && step.then) {
      ({ failed, output } = runCommand({ ...step, ...step.then }))
      allOutput += output
    }
    const missing = failed ? [] : missingSpecs(step, output)
    if (missing.length) failed = true
    const elapsed = (performance.now() - clock) / 1000
    const seconds = Math.round(elapsed)
    status[step.id] = failed ? 'failed' : 'passed'
    results.push({ step, outcome: failed ? 'FAILED' : 'PASSED', seconds })
    onResult?.(results.at(-1))
    // Everything printed for this step is what it puts in front of whoever reads the run.
    const printed = [
      running,
      `${failed ? 'FAILED ' : 'PASSED '}  ${step.label} (${seconds}s)`,
      ...(missing.length ? [`         these specs did not run: ${missing.join(', ')}`] : []),
      ...(failed || verbose ? [output.split(/\r?\n/).slice(failed && !verbose ? -120 : 0).join('\n')] : []),
    ]
    console.log(printed.slice(1).join('\n'))
    metrics?.suite({ step, seconds: elapsed, output: allOutput, printed: printed.join('\n') })
  }
  return results
}

/** Lets git merge specs/test-runs.json, which every branch appends to (see .gitattributes). */
function registerMergeDriver() {
  if (git(['config', '--default', '', '--get', 'merge.test-runs.driver']).trim() === MERGE_DRIVER) return
  git(['config', 'merge.test-runs.name', 'Keep every test-run entry from both sides'])
  git(['config', 'merge.test-runs.driver', MERGE_DRIVER])
}

/** Records the test suites a run executes; a problem finding the metrics file never stops the run. */
function recorder() {
  try {
    return startRun(metricsFiles(ROOT))
  } catch (error) {
    console.error(`Test metrics are off for this run: ${error.message}`)
    return null
  }
}

/** The quick checks the pre-commit hook runs itself, recorded like any other run. */
async function quickRun(steps, tree) {
  const metrics = recorder()
  const results = await run(steps, { waived: [], verbose: false, metrics })
  metrics?.finish()
  return results
}

// ---------------------------------------------------------------------------------------------
// Entry

function repoFunctions(map, options) {
  const sources = webSources()
  const importers = reverseGraph(sources)
  const testFiles = listFiles('tests/Clutch.API.Tests', (file) => file.endsWith('.cs'))
  const testTexts = Object.fromEntries(testFiles.map((file) => [file, readFileSync(path.join(ROOT, file), 'utf8')]))
  return {
    map,
    importers,
    sameCode: (file) => {
      const both = versions(file, options)
      return both !== null && sameCode(both.before, both.after, file)
    },
    narrowImporters: (file) => {
      const both = versions(file, options)
      return both && affectedImporters(file, both.before, both.after, importers[file], sources)
    },
    integrationSpecs,
    addedOrRemoved: (file) => versions(file, options) === null,
    exists: (file) => existsSync(path.join(ROOT, file)),
    testsMentioning: (name) => unique(testFiles
      .filter((file) => path.posix.basename(file).endsWith('Tests.cs'))
      .filter((file) => new RegExp(`\\b${name.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')}\\b`).test(testTexts[file]))
      .map((file) => path.posix.basename(file, '.cs'))),
    styleGuideFilter: (file) => {
      if (!existsSync(path.join(ROOT, file))) return ALL
      return styleGuideFilter(readFileSync(path.join(ROOT, file), 'utf8'), changedLines(fileDiff(file, options)))
    },
    nodeTestsIn: (directory) => listFiles(directory, (file) => file.endsWith('.test.mjs') && path.posix.dirname(file) === directory),
  }
}

const passedPath = () => path.resolve(ROOT, git(['rev-parse', '--git-path', 'clutch-passed.json']).trim())

/** Step id -> the tree it passed on, since the current commit. */
function readPassed() {
  if (!existsSync(passedPath())) return {}
  const record = JSON.parse(readFileSync(passedPath(), 'utf8'))
  return record.head === head() ? record.passed : {}
}

function writePassed(results, tree) {
  const passed = readPassed()
  for (const { step, outcome } of results) {
    if (outcome === 'PASSED') passed[step.id] = tree
    else delete passed[step.id]
  }
  writeFileSync(passedPath(), JSON.stringify({ head: head(), passed }, null, 2))
}

/** Plans what changed between an earlier tree and this one, once per tree. */
function stepsSince(map, now) {
  const known = new Map()
  return (tree) => {
    if (!known.has(tree)) {
      let steps = null
      try {
        const since = lines(git(['diff', '--name-only', '--no-renames', tree, now]))
        // A changed selector or map may cover more than it did: nothing earlier counts.
        if (!since.some((file) => SELECTOR.test(file))) {
          const plan = computePlan(since, repoFunctions(map, { base: tree, to: now }))
          if (plan.unmapped.length === 0) steps = planSteps(plan, mockedSpecs(), integrationSpecs())
        }
      } catch {
        // The earlier tree has been pruned: run in full.
      }
      known.set(tree, steps)
    }
    return known.get(tree)
  }
}

function describe(plan, steps) {
  const out = []
  if (plan.reasons.length) out.push('Why:', ...plan.reasons.map((text) => `  ${text}`))
  out.push(steps.length ? 'Plan:' : 'Plan: nothing to build or test for these changes.')
  steps.forEach((step, index) => out.push(`  ${index + 1}. ${step.label}`))
  return out.join('\n')
}

function parseArgs(argv) {
  const options = { base: 'HEAD', waived: [] }
  for (let index = 0; index < argv.length; index += 1) {
    const arg = argv[index]
    if (arg === '--base') options.base = argv[++index]
    else if (arg === '--waive') options.waived.push(...argv[++index].split(','))
    else if (arg.startsWith('--')) options[arg.slice(2).replace(/-(\w)/g, (_, c) => c.toUpperCase())] = true
    else throw new Error(`Unknown argument ${arg}`)
  }
  return options
}

function verifyMapCommand(map) {
  const problems = verifyMap(map, {
    specs: allSpecs(),
    features: readdirSync(path.join(ROOT, WEB_SRC, 'features'), { withFileTypes: true }).filter((entry) => entry.isDirectory()).map((entry) => `${WEB_SRC}features/${entry.name}`),
    apiFiles: listFiles('src/Clutch.API', (file) => file.endsWith('.cs') && !file.includes('/Migrations/')),
  })
  if (problems.length) {
    console.error(['scripts/affected-tests.json does not cover:', ...problems.map((problem) => `  ${problem}`)].join('\n'))
    return 1
  }
  console.log('scripts/affected-tests.json covers every spec, web feature and API file.')
  return 0
}

async function main() {
  const options = parseArgs(process.argv.slice(2))
  const map = loadMap()

  if (options.installHook) {
    git(['config', 'core.hooksPath', '.githooks'])
    registerMergeDriver()
    console.log('git now runs .githooks/pre-commit before each commit, and merges specs/test-runs.json by keeping both sides.')
    return 0
  }
  if (options.verifyMap) return verifyMapCommand(map)

  if (options.verifyCommit) {
    const staged = changedFiles({ base: 'HEAD', staged: true })
    const plan = computePlan(staged, repoFunctions(map, { base: 'HEAD', staged: true }))
    const steps = planSteps(plan, mockedSpecs(), integrationSpecs())
    if (steps.length === 0 && plan.unmapped.length === 0) return 0
    const tree = git(['write-tree']).trim()
    const stamp = existsSync(stampPath()) ? JSON.parse(readFileSync(stampPath(), 'utf8')) : null
    // Edits since the verified run pass when all they need are quick checks, run here: docs,
    // validation notes and task ticks do not send the whole change back through --run.
    const since = stamp && stamp.head === head() && stamp.tree !== tree
      ? unique(lines(git(['diff', '--name-only', '--no-renames', stamp.tree, tree])))
      : []
    const later = since.length > 0
      ? quickSteps(planSteps(computePlan(since, repoFunctions(map, { base: stamp.tree, staged: true })), mockedSpecs(), integrationSpecs()))
      : null
    // The quick checks read the working tree, so it must match what is staged.
    const laterPasses = later !== null
      && (later.length === 0 || (git(['diff', '--name-only', '--', ...since]).trim() === ''
        && (await quickRun(later, tree)).every((result) => result.outcome === 'PASSED')))
    if (stamp && stamp.head === head() && (stamp.tree === tree || laterPasses)) {
      if (stamp.waived?.length) console.log(`Verified, with waived steps: ${stamp.waived.join(', ')}`)
      return 0
    }
    console.error([
      'Commit blocked: these staged changes have not passed their checks (ENG-001).',
      describe(plan, steps),
      ...(plan.unmapped.length ? [`Not covered by scripts/affected-tests.json: ${plan.unmapped.join(', ')}`] : []),
      'Run: node scripts/affected-tests.mjs --run',
      stamp ? 'A run passed, but on different content: the commit must hold exactly what was verified (stage everything, or rerun after changing).' : '',
    ].filter(Boolean).join('\n'))
    return 1
  }

  const changed = changedFiles(options)
  const plan = computePlan(changed, repoFunctions(map, options))
  const steps = planSteps(plan, mockedSpecs(), integrationSpecs())
  console.log(`${changed.length} changed file(s) since ${options.base}.`)
  console.log(describe(plan, steps))
  if (plan.unmapped.length) {
    console.error(`\nNo area in scripts/affected-tests.json covers: ${plan.unmapped.join(', ')}\nAdd them to an area (and its specs), then rerun.`)
    return 2
  }
  const before = workingTree()
  const passed = options.base === 'HEAD' && !options.full ? readPassed() : {}
  const planned = resumeSteps(steps, passed, stepsSince(map, before))
  if (planned.carried.length) {
    console.log(`Already passed, nothing they cover has changed: ${planned.carried.map((step) => step.id).join(', ')}`)
  }
  if (planned.run.length < steps.length || planned.run.some((step) => !steps.includes(step))) {
    console.log(['To run now:', ...planned.run.map((step) => `  ${step.label}`)].join('\n'))
  }
  if (!options.run) return 0

  // Saved as each step ends, so stopping a run keeps what had already passed.
  const save = (result) => {
    if (options.base === 'HEAD' && workingTree() === before) writePassed([result], before)
  }
  registerMergeDriver()
  const metrics = recorder()
  const results = await run(planned.run, { ...options, onResult: save, metrics })
  results.push(...planned.carried.map((step) => ({ step, outcome: 'PASSED' })))
  const after = workingTree()
  const bad = results.filter((result) => result.outcome === 'FAILED' || result.outcome === 'BLOCKED')
  metrics?.finish()
  // Passes are kept even when another step fails, so fixing it does not repeat them.
  if (options.base === 'HEAD' && after === before) writePassed(results, after)
  console.log(`\n${results.map((result) => `${result.outcome.padEnd(8)} ${result.step.label}${result.detail ? ` (${result.detail})` : ''}`).join('\n')}`)
  if (bad.length) {
    console.log('\nNot verified: fix the failures above, or ask the user before waiving a blocked step (--waive <id>).')
    return 1
  }
  if (after !== before) {
    console.log('\nFiles changed while the checks ran, so this run verifies nothing. Rerun.')
    return 1
  }
  if (options.base === 'HEAD') {
    writeFileSync(stampPath(), JSON.stringify({
      tree: after,
      head: head(),
      waived: options.waived,
      steps: results.map((result) => `${result.outcome} ${result.step.id}`),
      at: new Date().toISOString(),
      plan: createHash('sha256').update(JSON.stringify(steps.map((step) => [step.id, step.args]))).digest('hex'),
    }, null, 2))
    console.log('\nVerified. Committing exactly this content will pass the pre-commit hook.')
  } else {
    console.log(`\nVerified against ${options.base}.`)
  }
  return 0
}

if (process.argv[1] && import.meta.url === pathToFileURL(path.resolve(process.argv[1])).href) {
  main().then((code) => { process.exitCode = code }, (error) => {
    console.error(error instanceof Error ? error.message : error)
    process.exitCode = 1
  })
}

