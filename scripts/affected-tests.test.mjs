import assert from 'node:assert/strict'
import { test } from 'node:test'
import {
  changedLines,
  computePlan,
  planSteps,
  quickSteps,
  reach,
  resolveImport,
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

test('a changed spec runs itself, and a changed helper runs the specs importing it', () => {
  assert.deepEqual(step(computePlan(['src/clutch-web/e2e/dashboard-fit.spec.ts'], repo()), 'mocked-e2e').specs, ['dashboard-fit.spec.ts'])
  assert.deepEqual(step(computePlan(['src/clutch-web/e2e/fixtures.ts'], repo()), 'integration-e2e').specs, ['mortgages.spec.ts'])
})

test('a changed style-guide test runs by its title', () => {
  const plan = computePlan(['src/clutch-web/e2e/style-guide.spec.ts'], repo())
  assert.deepEqual(step(plan, 'style-guide').args.slice(-3), ['-g', 'a changed test', '--reporter=line'])
})

test('docs-only changes need nothing', () => {
  assert.deepEqual(steps(computePlan(['README.md', 'specs/070-x/spec.md'], repo())), [])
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
