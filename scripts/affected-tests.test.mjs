import assert from 'node:assert/strict'
import { test } from 'node:test'
import {
  affectedImporters,
  changedLines,
  computePlan,
  loadMap,
  planSteps,
  quickSteps,
  reach,
  resolveImport,
  resumeSteps,
  sameCode,
  reverseGraph,
  styleGuideFilter,
  verifyMap,
} from './affected-tests.mjs'

const W = 'src/clutch-web/src'

const map = {
  areas: {
    shell: { paths: [`${W}/App.tsx`], specs: ['navigation.spec.ts'], styleGuide: 'nav' },
    dashboard: {
      paths: [`${W}/features/dashboard/`, 'src/Clutch.API/Application/Dashboard/'],
      specs: ['dashboard-fit.spec.ts', 'dashboard.spec.ts', 'mortgages.spec.ts'],
      styleGuide: 'dashboard',
      dotnet: ['Dashboard'],
    },
    mortgages: { paths: [`${W}/features/mortgages/`], specs: ['mortgages.spec.ts'], styleGuide: 'mortgage', dotnet: ['Mortgages'] },
    core: { paths: ['src/Clutch.API/Program.cs'], specs: ['@integration'], dotnet: ['*'] },
  },
}

const sources = {
  [`${W}/App.tsx`]: "import { DashboardPage } from '@/features/dashboard/DashboardPage'\nimport { Card } from './components/ui/card'",
  [`${W}/components/ui/card.tsx`]: "import { cn } from '@/lib/utils'",
  [`${W}/lib/utils.ts`]: '',
  [`${W}/lib/orphan.ts`]: '',
  [`${W}/features/dashboard/DashboardPage.tsx`]: "import { AssetCard } from './AssetCard'\nimport { MortgagesPage } from '@/features/mortgages/MortgagesPage'",
  [`${W}/features/dashboard/AssetCard.tsx`]: "import { Card } from '@/components/ui/card'",
  [`${W}/features/dashboard/AssetCard.test.tsx`]: "import { AssetCard } from './AssetCard'",
  [`${W}/features/mortgages/MortgagesPage.tsx`]: "import { Card } from '@/components/ui/card'",
  'src/clutch-web/e2e/fixtures.ts': '',
  'src/clutch-web/e2e/mortgages.spec.ts': "import { test } from './fixtures.js'",
}

function repo(overrides = {}) {
  return {
    map,
    importers: reverseGraph(sources),
    exists: () => true,
    testsMentioning: () => [],
    styleGuideFilter: () => 'a changed test',
    nodeTestsIn: () => [],
    integrationSpecs: () => ['dashboard.spec.ts', 'mortgages.spec.ts'],
    ...overrides,
  }
}

const steps = (plan) => planSteps(plan, ['dashboard-fit.spec.ts', 'navigation.spec.ts'], ['dashboard.spec.ts', 'mortgages.spec.ts'])
const step = (plan, id) => steps(plan).find((each) => each.id === id)

test('imports resolve through the @ alias, relative paths and .js suffixes', () => {
  const exists = (file) => file in sources
  assert.equal(resolveImport(`${W}/App.tsx`, '@/lib/utils', exists), `${W}/lib/utils.ts`)
  assert.equal(resolveImport(`${W}/App.tsx`, './components/ui/card', exists), `${W}/components/ui/card.tsx`)
  assert.equal(resolveImport('src/clutch-web/e2e/mortgages.spec.ts', './fixtures.js', exists), 'src/clutch-web/e2e/fixtures.ts')
  assert.equal(resolveImport(`${W}/App.tsx`, 'react', exists), null)
})

test('a feature change reaches the features importing it, but not App.tsx', () => {
  const reached = reach([`${W}/features/mortgages/MortgagesPage.tsx`], reverseGraph(sources))
  assert.ok(reached.includes(`${W}/features/dashboard/DashboardPage.tsx`))
  assert.ok(!reached.includes(`${W}/App.tsx`))
})

test('a shared component change reaches App.tsx and every feature using it', () => {
  const reached = reach([`${W}/components/ui/card.tsx`], reverseGraph(sources))
  for (const file of ['App.tsx', 'features/dashboard/AssetCard.tsx', 'features/mortgages/MortgagesPage.tsx']) {
    assert.ok(reached.includes(`${W}/${file}`), file)
  }
})

test('a card change selects the dashboard fit check and real-API journeys, with no .NET tests', () => {
  const plan = computePlan([`${W}/features/dashboard/AssetCard.tsx`], repo())
  assert.deepEqual(step(plan, 'mocked-e2e').specs, ['dashboard-fit.spec.ts'])
  assert.deepEqual(step(plan, 'integration-e2e').specs, ['dashboard.spec.ts', 'mortgages.spec.ts'])
  assert.equal(step(plan, 'dotnet-test'), undefined)
  assert.equal(step(plan, 'dotnet-build'), undefined)
  assert.match(step(plan, 'style-guide').label, /dashboard/)
  assert.ok(step(plan, 'web-build'))
  assert.ok(step(plan, 'web-lint'))
  assert.deepEqual(plan.unmapped, [])
})

test('a unit test change runs unit tests only', () => {
  const plan = computePlan([`${W}/features/dashboard/AssetCard.test.tsx`], repo())
  assert.deepEqual(steps(plan).map((each) => each.id), ['web-build', 'web-lint', 'web-unit'])
})

test('web source no area covers stops the plan', () => {
  const plan = computePlan([`${W}/lib/orphan.ts`], repo())
  assert.deepEqual(plan.unmapped, [`${W}/lib/orphan.ts`])
})

test('an API change runs its area tests, the tests naming its type and its real-API specs', () => {
  const plan = computePlan(['src/Clutch.API/Application/Dashboard/PropertiesService.cs'], repo({
    testsMentioning: (name) => (name === 'PropertiesService' ? ['PropertiesServiceTests'] : []),
  }))
  const dotnet = step(plan, 'dotnet-test')
  const filter = dotnet.args[dotnet.args.indexOf('--filter') + 1]
  assert.match(filter, /Unit\.Dashboard\./)
  assert.match(filter, /Integration\.Dashboard\./)
  assert.match(filter, /\.PropertiesServiceTests\./)
  assert.deepEqual(dotnet.needs, ['dotnet-build'])
  assert.deepEqual(step(plan, 'integration-e2e').specs, ['dashboard.spec.ts', 'mortgages.spec.ts'])
})

test('server wiring runs every .NET test and every real-API spec', () => {
  const plan = computePlan(['src/Clutch.API/Program.cs'], repo())
  assert.ok(!step(plan, 'dotnet-test').args.includes('--filter'))
  assert.deepEqual(step(plan, 'integration-e2e').specs, ['dashboard.spec.ts', 'mortgages.spec.ts'])
})

test('an unmapped API file stops the plan', () => {
  assert.deepEqual(computePlan(['src/Clutch.API/Application/New/Thing.cs'], repo()).unmapped, ['src/Clutch.API/Application/New/Thing.cs'])
})

test('a changed spec runs itself', () => {
  assert.deepEqual(step(computePlan(['src/clutch-web/e2e/dashboard-fit.spec.ts'], repo()), 'mocked-e2e').specs, ['dashboard-fit.spec.ts'])
})

test('a changed style-guide test runs by its title', () => {
  const plan = computePlan(['src/clutch-web/e2e/style-guide.spec.ts'], repo())
  assert.deepEqual(step(plan, 'style-guide').args.slice(-3), ['-g', 'a changed test', '--reporter=line'])
})

test('docs-only changes need nothing, except the spec check for a spec or plan', () => {
  assert.deepEqual(steps(computePlan(['README.md', 'specs/070-x/research.md'], repo())), [])
  assert.deepEqual(steps(computePlan(['README.md', 'specs/070-x/spec.md'], repo())).map((each) => each.id), ['spec-artifacts'])
})

test('changed lines come from the new side of each hunk', () => {
  const diff = '@@ -10,2 +12,3 @@\n-a\n+b\n@@ -40 +44,0 @@\n-c\n'
  assert.deepEqual(changedLines(diff), [12, 13, 14, 44])
})

test('a style-guide change inside a test names that test, outside any test selects all', () => {
  const text = [
    "import { test } from '@playwright/test'", // 1
    'async function helper() {', // 2
    '  return 1', // 3
    '}', // 4
    "for (const theme of ['Light', 'Dark']) {", // 5
    '  test(`dashboard fits 1920×1080 [${theme}]`, async () => {', // 6
    '    await helper()', // 7
    '  })', // 8
    "  test('mortgages (layout) stays put', async () => {", // 9
    '    expect(1).toBe(1)', // 10
    '  })', // 11
    '}', // 12
  ].join('\n')
  assert.equal(styleGuideFilter(text, [7]), 'dashboard fits 1920×1080')
  assert.equal(styleGuideFilter(text, [7, 10]), 'dashboard fits 1920×1080|mortgages \\(layout\\) stays put')
  assert.equal(styleGuideFilter(text, [3]), '*')
})

test('the map must name every spec, feature and API file, and only specs that exist', () => {
  const problems = verifyMap(map, {
    specs: ['dashboard.spec.ts', 'dashboard-fit.spec.ts', 'mortgages.spec.ts', 'navigation.spec.ts', 'new.spec.ts'],
    features: [`${W}/features/dashboard`, `${W}/features/reports`],
    apiFiles: ['src/Clutch.API/Program.cs', 'src/Clutch.API/Application/Reports/X.cs'],
  })
  assert.deepEqual(problems, [
    'spec new.spec.ts is in no area',
    `web feature ${W}/features/reports is in no area`,
    'API file src/Clutch.API/Application/Reports/X.cs is in no area',
  ])
})

const later = (changed) => quickSteps(steps(computePlan(changed, repo({ nodeTestsIn: () => ['scripts/affected-tests.test.mjs'] }))))?.map((each) => each.id)

test('ticks and validation notes made after a verified run need only quick checks', () => {
  assert.deepEqual(later(['specs/001-x/tasks.md', 'specs/001-x/validation.md']), ['task-evidence'])
  assert.deepEqual(later(['specs/001-x/validation.md']), [])
  assert.deepEqual(later(['scripts/affected-tests.mjs']), ['verify-map', 'script-tests'])
})

test('the code index check runs when the index changes or a source file is added or removed, as a quick check', () => {
  assert.deepEqual(later(['.specify/docs/code-index.md']), ['code-index'])
  const card = [`${W}/features/dashboard/AssetCard.tsx`]
  assert.ok(step(computePlan(card, repo({ addedOrRemoved: () => true })), 'code-index'))
  assert.equal(step(computePlan(card, repo()), 'code-index'), undefined)
  assert.equal(step(computePlan(['README.md'], repo({ addedOrRemoved: () => true })), 'code-index'), undefined)
})

test('a changed spec or plan runs the spec check on each feature, at the stage it has reached', () => {
  const plan = computePlan(['specs/001-x/spec.md', 'specs/002-y/plan.md', 'specs/002-y/spec.md'], repo())
  assert.deepEqual(step(plan, 'spec-artifacts').args.slice(-4), ['-Stage', 'auto', '-FeatureDir', 'specs/001-x,specs/002-y'])
  assert.deepEqual(later(['specs/001-x/plan.md']), ['spec-artifacts'])
})

test('a change to a Spec Kit PowerShell tool runs the tests beside it', () => {
  const plan = computePlan(['.specify/tools/check-spec-artifacts.ps1'], repo({ nodeTestsIn: (directory) => [`${directory}/check-spec-artifacts.test.mjs`] }))
  assert.deepEqual([...plan.nodeTests], ['.specify/tools/check-spec-artifacts.test.mjs'])
})

test('a change to a Spec Kit tool under .specify/tools runs the tests beside it', () => {
  const plan = computePlan(['.specify/tools/check-task-evidence.mjs'], repo({ nodeTestsIn: (directory) => [`${directory}/check-task-evidence.test.mjs`] }))
  assert.deepEqual([...plan.nodeTests], ['.specify/tools/check-task-evidence.test.mjs'])
})

test('a change to a CI script or its fixtures under .github/scripts runs the tests beside the script', () => {
  const tests = (file) => [...computePlan([file], repo({ nodeTestsIn: (directory) => [`${directory}/test-summary.test.mjs`] })).nodeTests]
  assert.deepEqual(tests('.github/scripts/test-summary.mjs'), ['.github/scripts/test-summary.test.mjs'])
  assert.deepEqual(tests('.github/scripts/fixtures/sample.trx'), ['.github/scripts/test-summary.test.mjs'])
})

test('a code change made after a verified run still needs a new run', () => {
  assert.equal(later(['specs/001-x/tasks.md', `${W}/features/mortgages/MortgagesPage.tsx`]), undefined)
  assert.equal(later(['src/Clutch.API/Program.cs']), undefined)
})

const same = (before, after, file = 'x.tsx') => sameCode(before, after, file)

test('layout and comments leave code the same; anything that can change behaviour does not', () => {
  assert.equal(same("export type Tone ='a' | 'b'\n", "// tones\nexport type Tone = 'a' | 'b'\r\n"), true)
  assert.equal(same("const a = 'x y'", "const a = 'x  y'"), false)
  assert.equal(same('function f() { return\nx }', 'function f() { return x }'), false)
  assert.equal(same('const a = <p>one <b>two</b></p>', 'const a = <p>one<b>two</b></p>'), false)
  assert.equal(same('const a = 1', '// @vitest-environment node\nconst a = 1'), false)
  assert.equal(same('const a = (', 'const a = ('), false)
})

test('a formatting-only web change needs the build and lint, no tests', () => {
  const plan = computePlan([`${W}/features/mortgages/MortgagesPage.tsx`], repo({ sameCode: () => true }))
  assert.deepEqual(steps(plan).map((each) => each.id), ['web-build', 'web-lint'])
})

test('a shared module change follows only the importers of what changed', () => {
  const lib = `${W}/lib/schemas.ts`
  const files = {
    [lib]: '',
    [`${W}/features/dashboard/api.ts`]: "import { Asset } from '@/lib/schemas'",
    [`${W}/features/mortgages/api.ts`]: "import { Loan } from '@/lib/schemas'",
    [`${W}/features/mortgages/all.ts`]: "import * as schemas from '../../lib/schemas'",
  }
  const before = 'const money = 1\nexport const Asset = money\nexport const Loan = 2\n'
  const narrow = (after) => affectedImporters(lib, before, after, reverseGraph(files)[lib], files)?.sort() ?? null
  const [dashboard, all, mortgages] = ['dashboard/api.ts', 'mortgages/all.ts', 'mortgages/api.ts'].map((each) => `${W}/features/${each}`)
  // A change reaches what is built from it: money is used by Asset.
  assert.deepEqual(narrow(before.replace('money = 1', 'money = 3')), [dashboard, all])
  assert.deepEqual(narrow(before.replace('Loan = 2', 'Loan = 4')), [all, mortgages])
  // A side effect can reach any importer.
  assert.equal(narrow(`${before}register()\n`), null)

  const plan = computePlan([lib], repo({ importers: reverseGraph(files), narrowImporters: () => [mortgages] }))
  assert.match(step(plan, 'style-guide').label, /mortgage/)
  assert.doesNotMatch(step(plan, 'style-guide').label, /dashboard/)
})

test('a step that passed reruns only for what changed since, narrowed to it', () => {
  const full = steps(computePlan([`${W}/features/mortgages/MortgagesPage.tsx`, 'src/Clutch.API/Program.cs'], repo()))
  const passed = Object.fromEntries(full.map((each) => [each.id, 'tree1']))
  const since = steps(computePlan([`${W}/features/dashboard/AssetCard.test.tsx`], repo()))
  const resumed = resumeSteps(full, passed, () => since)
  assert.deepEqual(resumed.run.map((each) => each.id), ['web-build', 'web-lint', 'web-unit'])
  assert.deepEqual(resumed.run.at(-1), since.at(-1))
  assert.ok(resumed.carried.some((each) => each.id === 'style-guide'))
})

test('a step that did not pass, or cannot be compared, runs in full, with the build it needs', () => {
  const full = steps(computePlan(['src/Clutch.API/Program.cs'], repo()))
  const passed = { 'dotnet-build': 'tree1', 'integration-e2e': 'tree1' }
  assert.deepEqual(resumeSteps(full, passed, () => []).run.map((each) => each.id), ['dotnet-build', 'dotnet-test'])
  assert.deepEqual(resumeSteps(full, passed, () => null).run, full)
})


// Local runs test the functionality that changed; CI runs every suite.
const startup = (plan) => ({ specs: [...plan.specs].sort(), style: [...plan.styleGuide], whole: plan.mockedAll || plan.integrationAll || plan.dotnetAll || plan.vitestAll })

test('a shared component change runs its unit tests and a startup check, not every screen using it', () => {
  const plan = computePlan([`${W}/components/ui/card.tsx`], repo())
  assert.deepEqual(startup(plan), { specs: ['startup.spec.ts'], style: ['sign-in'], whole: false })
  assert.ok(plan.vitestFiles.has(`${W}/components/ui/card.tsx`))
  assert.deepEqual(plan.unmapped, [])
})

test('dependency and test tooling changes run no whole suite', () => {
  const dependencies = computePlan(['src/clutch-web/package.json'], repo())
  assert.deepEqual(startup(dependencies), { specs: ['startup.spec.ts'], style: ['sign-in'], whole: false })
  assert.ok(dependencies.npmAudit)
  const tooling = computePlan(['src/clutch-web/vite.config.ts', `${W}/test/setup.ts`], repo())
  assert.ok(tooling.lintAll)
  assert.equal(tooling.vitestAll, false)
  assert.ok(!tooling.vitestFiles.has(`${W}/test/setup.ts`))
})

test('a config or browser helper change runs a startup check for the suites it serves', () => {
  const configs = ['', '.style-guide', '.integration'].map((kind) => `src/clutch-web/playwright${kind}.config.ts`)
  assert.deepEqual(startup(computePlan(configs, repo())), { specs: ['categories-groups.spec.ts', 'startup.spec.ts'], style: ['sign-in'], whole: false })
  assert.deepEqual(startup(computePlan(['src/clutch-web/e2e/fixtures.ts'], repo())).specs, ['categories-groups.spec.ts'])
})

test('unreferenced test project setup runs a startup check, not every API test', () => {
  const plan = computePlan(['tests/Clutch.API.Tests/CapturingLogger.cs'], repo())
  assert.equal(plan.dotnetAll, false)
  assert.deepEqual([...plan.dotnetFolders], ['Security'])
})

test('a style-guide change inside a test and in shared setup runs that test', () => {
  const text = "const states = []\ntest('budget fits', () => {\n  expect(1).toBe(1)\n})"
  assert.equal(styleGuideFilter(text, [1, 3]), 'budget fits')
})

test('no area of the real map runs a whole suite locally', () => {
  for (const [name, area] of Object.entries(loadMap().areas)) {
    assert.ok(!area.specs?.includes('@integration'), name)
    assert.ok(!area.dotnet?.includes('*'), name)
    assert.notEqual(area.styleGuide, '*', name)
  }
})
