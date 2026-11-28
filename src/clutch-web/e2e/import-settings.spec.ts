import { randomUUID } from 'node:crypto'
import AxeBuilder from '@axe-core/playwright'
import type { Browser, Page } from '@playwright/test'
import { test, expect, enterNewImportSettings } from './fixtures.js'

const axeTags = ['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa']
const mismatch = 'This setting does not match this file or account currency. Select another or enter new settings.'

const bankwestCsv = (day: string) => [
  'BSB,Number,Transaction Date,Narration,Cheque,Debit,Credit,Balance',
  `x,x,${day}/01/2025,Market ${day},,12.34,,100.00`,
].join('\n')
const signedCsv = (day: string) => `Date,Description,Amount\n2025-01-${day},Market ${day},10.00`

test.describe('named import settings', () => {
  test('imports a Bankwest file by selecting one setting and remembers it', async ({ baseURL, browser }) => {
    const { context, page } = await ownerPage(browser, baseURL!)
    try {
      const account = `Bankwest ${randomUUID()}`
      await createAccount(page, account)
      await startImport(page)
      await expect(picker(page)).toHaveValue('')
      await expect(page.getByRole('button', { name: 'Delete Setting' })).toHaveCount(0)

      // Proceeding without a choice reports both and imports nothing.
      await expect(reviewButton(page)).toBeEnabled()
      await reviewButton(page).click()
      await expect(picker(page)).toHaveAccessibleDescription('Select an import setting.')
      await expect(page.getByRole('alert')).toHaveText('Choose a CSV file to import.')
      await expect(page.getByRole('button', { name: 'Choose CSV File' })).toBeFocused()
      await expectAccessibleAcrossThemeAndViewports(page)

      await picker(page).selectOption({ label: 'Bankwest' })
      await expect(page.getByRole('button', { name: 'Delete Setting' })).toHaveCount(0)

      // Every value can be checked before proceeding (SC-005).
      const view = page.getByRole('button', { name: 'View Setting' })
      await view.focus()
      await page.keyboard.press('Enter')
      await expect(page.getByRole('button', { name: 'Hide Setting' })).toHaveAttribute('aria-expanded', 'true')
      await expect(page.getByText('System Setting', { exact: true })).toBeVisible()
      await expectDetails(page, [
        ['Transaction Date Column', 'Column 3'],
        ['Description Column', 'Column 4'],
        ['Date Format', 'Day/Month/Year (DD/MM/YYYY)'],
        ['Amount Mapping', 'Separate Incoming and Outgoing Amounts'],
        ['Incoming Amount Column', 'Column 7'],
        ['Outgoing Amount Column', 'Column 6'],
        ['Balance Column', 'Column 8'],
        ['Number Format Used in This File', 'Decimal “.”, thousands “,”'],
      ])
      await chooseFile(page, 'narrow.csv', signedCsv('01'))
      await expect(page.getByText('8: Not in This File')).toBeVisible()
      await expect(page.getByRole('alert')).toHaveText(mismatch)
      await chooseFile(page, 'bankwest.csv', bankwestCsv('15'))
      await expect(page.getByText('3: Transaction Date')).toBeVisible()
      await expect(page.getByText('8: Balance')).toBeVisible()
      await expect(page.getByRole('alert')).toHaveCount(0)
      await expectAccessibleAcrossThemeAndViewports(page)
      await reviewAndConfirm(page)

      // A repeat import needs no selection or entry (SC-001), on this device or another.
      await page.getByRole('button', { name: 'Return to Account' }).click()
      await startImport(page)
      await expect(picker(page).locator('option:checked')).toHaveText('Bankwest')
      await chooseFile(page, 'bankwest-2.csv', bankwestCsv('16'))
      await reviewAndConfirm(page)
      const device = await ownerPage(browser, baseURL!, { width: 375, height: 812 })
      try {
        await openAccount(device.page, account)
        await startImport(device.page)
        await expect(picker(device.page).locator('option:checked')).toHaveText('Bankwest')
      } finally {
        await device.context.close()
      }
    } finally {
      await context.close()
    }
  })

  test('saves new settings once and offers them on every account', async ({ baseURL, browser }) => {
    const { context, page } = await ownerPage(browser, baseURL!)
    try {
      const first = `Saver ${randomUUID()}`
      const second = `Reuser ${randomUUID()}`
      const name = `Credit Union ${randomUUID()}`
      const changed = `${name} negated`
      await createAccount(page, first)
      await startImport(page)
      await chooseFile(page, 'first.csv', signedCsv('01'))
      await enterNewImportSettings(page, 'bankwest')
      await expect(page.getByLabel('Transaction Date Column')).toHaveValue('')
      await fillSignedMapping(page)
      await reviewButton(page).click()
      await expect(page.getByLabel('Setting Name'))
        .toHaveAccessibleDescription('A setting with this name already exists. Enter a different name.')
      await expect(page.getByLabel('Setting Name')).toBeFocused()
      await expectAccessibleAcrossThemeAndViewports(page)

      // A cancelled import saves nothing.
      await page.getByLabel('Setting Name').fill(name)
      await reviewButton(page).click()
      const cancel = page.getByRole('button', { name: 'Cancel Review' })
      await expect(cancel).toBeEnabled()
      await cancel.click()
      await startImport(page)
      await expect(picker(page)).toHaveValue('')
      await expect(page.getByRole('option', { name, exact: true })).toHaveCount(0)

      await chooseFile(page, 'first.csv', signedCsv('01'))
      await enterNewImportSettings(page, name)
      await fillSignedMapping(page)
      await reviewAndConfirm(page)

      // Entered once, used on another account without re-entry (SC-003).
      await createAccount(page, second)
      await startImport(page)
      await expect(picker(page)).toHaveValue('')
      await picker(page).selectOption({ label: name })
      await chooseFile(page, 'second.csv', signedCsv('02'))
      await reviewAndConfirm(page)

      // Starting from a saved setting leaves it unchanged under a new name.
      await page.getByRole('button', { name: 'Return to Account' }).click()
      await startImport(page)
      await expect(picker(page).locator('option:checked')).toHaveText(name)
      await page.getByRole('button', { name: 'Enter New Settings' }).click()
      await expect(page.getByLabel('Setting Name')).toHaveValue('')
      await expect(page.getByLabel('Transaction Date Column')).toHaveValue('0')
      await expect(page.getByLabel('Incoming Transactions Use')).toHaveValue('Positive')
      await page.getByLabel('Incoming Transactions Use').selectOption('Negative')
      await page.getByLabel('Setting Name').fill(changed)
      await chooseFile(page, 'third.csv', signedCsv('03'))
      await reviewAndConfirm(page)

      await page.getByRole('button', { name: 'Return to Account' }).click()
      await startImport(page)
      await expect(picker(page).locator('option:checked')).toHaveText(changed)
      await picker(page).selectOption({ label: name })
      await page.getByRole('button', { name: 'View Setting' }).click()
      await expect(page.getByText('Your Setting', { exact: true })).toBeVisible()
      await expectDetails(page, [['Incoming Transactions Use', 'Positive Amounts']])
    } finally {
      await context.close()
    }
  })

  test('deletes a user setting from every account that remembers it', async ({ baseURL, browser }) => {
    const { context, page } = await ownerPage(browser, baseURL!)
    try {
      const first = `Deleter ${randomUUID()}`
      const second = `Sharer ${randomUUID()}`
      const name = `Short lived ${randomUUID()}`
      await createAccount(page, first)
      await startImport(page)
      await chooseFile(page, 'first.csv', signedCsv('01'))
      await enterNewImportSettings(page, name)
      await fillSignedMapping(page)
      await reviewAndConfirm(page)
      await createAccount(page, second)
      await startImport(page)
      await picker(page).selectOption({ label: name })
      await chooseFile(page, 'second.csv', signedCsv('02'))
      await reviewAndConfirm(page)
      await page.getByRole('button', { name: 'Return to Account' }).click()
      await startImport(page)
      await expect(picker(page).locator('option:checked')).toHaveText(name)

      const trigger = page.getByRole('button', { name: 'Delete Setting' })
      await trigger.focus()
      await page.keyboard.press('Enter')
      const dialog = page.getByRole('alertdialog', { name: 'Delete Import Setting' })
      await expect(dialog).toContainText(
        `This permanently deletes “${name}”. Accounts using it will need a new selection. This cannot be undone.`)
      await expect(dialog.getByRole('button', { name: 'Cancel' })).toBeFocused()
      await expectNoViolations(page)
      await dialog.getByRole('button', { name: 'Cancel' }).click()
      await expect(dialog).toHaveCount(0)
      await expect(trigger).toBeFocused()
      await expect(picker(page).locator('option:checked')).toHaveText(name)

      await trigger.click()
      await dialog.getByRole('button', { name: 'Delete', exact: true }).click()
      await expect(page.getByText(`“${name}” was deleted.`)).toBeVisible()
      await expect(picker(page)).toBeFocused()
      await expect(picker(page)).toHaveValue('')
      await expect(page.getByRole('option', { name, exact: true })).toHaveCount(0)

      // No account offers it again, and the system setting remains (SC-006).
      for (const account of [first, second]) {
        await openAccount(page, account)
        await startImport(page)
        await expect(picker(page)).toHaveValue('')
        await expect(page.getByRole('option', { name, exact: true })).toHaveCount(0)
        await expect(page.getByRole('option', { name: 'Bankwest', exact: true })).toHaveCount(1)
      }
      const bankwest = await page.getByRole('option', { name: 'Bankwest', exact: true }).getAttribute('value')
      const csrf = await page.context().request.get('/api/security/csrf-token')
      const { requestToken } = await csrf.json() as { requestToken: string }
      const refused = await page.context().request.delete(`/api/import-settings/${bankwest}`, {
        headers: { 'X-CSRF-TOKEN': requestToken },
      })
      expect(refused.status()).toBe(403)
    } finally {
      await context.close()
    }
  })

  test('audits authenticated journeys across views, themes, and responsive sizes with mocked APIs', async ({
    baseURL,
    page,
  }) => {
    test.setTimeout(120_000)
    const baseUrl = baseURL!
    const accountId = '550e8400-e29b-41d4-a716-446655440011'
    const account = {
      id: accountId,
      description: 'Browser test account',
      currencyCode: 'AUD',
      lastSuccessfulImportAtUtc: null,
    }
    const currency = {
      code: 'AUD',
      minorUnits: 2,
      name: 'Australian Dollar',
      amountFormats: [
        {
          id: 'dot-decimal-comma-grouping',
          decimalSeparator: '.',
          groupSeparator: ',',
          reference: 'CLDR',
          version: '44.0',
        },
      ],
    }
    const mapping = {
      dateColumn: 0,
      descriptionColumn: 1,
      dateFormat: 'yyyy-MM-dd',
      amountMode: 'Signed',
      signedAmountColumn: 2,
      incomingSign: 'Positive',
      numberFormat: 'dot-decimal-comma-grouping',
    }
    let accountCreated = false
    let savedMapping: typeof mapping | null = null
    const settingId = '550e8400-e29b-41d4-a716-446655440099'
    let reviewNumber = 0
    let currentReviewId = ''
    let themeMode: 'Light' | 'Dark' | 'System' = 'Light'
    let importLimits = {
      maxFileSizeBytes: 10 * 1024 * 1024,
      maxRowsPerImport: 10_000,
      maxImportAttemptsPerUserPerMinute: 5,
    }

    await page.route((url) => url.pathname.startsWith('/api/'), async (route) => {
      const request = route.request()
      const path = new URL(request.url()).pathname
      if (path === '/api/security/session') {
        await route.fulfill({
          json: { id: 'browser-test-owner', roles: ['Administrator'] },
        })
      } else if (path === '/api/security/csrf-token') {
        await route.fulfill({ json: { requestToken: 'test-token' } })
      } else if (path === '/api/accounts' && request.method() === 'GET') {
        await route.fulfill({ json: accountCreated ? [account] : [] })
      } else if (path === '/api/accounts' && request.method() === 'POST') {
        accountCreated = true
        await route.fulfill({ status: 201, json: account })
      } else if (path === '/api/currencies') {
        await route.fulfill({ json: [currency] })
      } else if (path === `/api/accounts/${accountId}`) {
        await route.fulfill({ json: account })
      } else if (path === `/api/accounts/${accountId}/transactions`) {
        await route.fulfill({ json: { items: [], nextCursor: null } })
      } else if (path === `/api/accounts/${accountId}/import-settings`) {
        await route.fulfill({ json: {
          rememberedSettingId: savedMapping ? settingId : null,
          settings: savedMapping
            ? [{ id: settingId, name: 'Browser Bank', isSystem: false, mapping: savedMapping }]
            : [],
        } })
      } else if (path === `/api/accounts/${accountId}/import-status`) {
        const watchedId = new URL(request.url()).searchParams.get('reviewId')
        await route.fulfill({ json: {
          accountId,
          availability: currentReviewId ? 'Blocked' : 'Available',
          activeImport: currentReviewId
            ? { id: currentReviewId, stage: 'Preview', canEnd: true, expiresAtUtc: '2027-01-15T14:00:00Z' }
            : null,
          watchedImport: watchedId
            ? { id: watchedId, state: 'Ready', expiresAtUtc: '2027-01-15T14:00:00Z' }
            : null,
        } })
      } else if (path === `/api/accounts/${accountId}/import-reviews`) {
        reviewNumber += 1
        currentReviewId = `550e8400-e29b-41d4-a716-44665544001${reviewNumber}`
        await route.fulfill({
          status: 201,
          json: {
            id: currentReviewId,
            accountId,
            currencyCode: 'AUD',
            rowCount: 1,
            importRowCount: 1,
            duplicateConfirmationRequired: false,
            expiresAtUtc: '2025-01-15T14:00:00.000Z',
            rows: [{
              sourceRowNumber: 2,
              transactionDate: '2025-01-15',
              description: 'Market',
              amount: '10.00',
              direction: 'Outgoing',
              isPossibleDuplicate: false,
              isExcluded: false,
            }],
          },
        })
      } else if (path === `/api/import-reviews/${currentReviewId}/confirm`) {
        savedMapping = mapping
        currentReviewId = ''
        await route.fulfill({
          json: {
            importedCount: 1,
            completedAtUtc: '2025-01-15T14:00:00.000Z',
          },
        })
      } else if (path === '/api/preferences/navigation') {
        await route.fulfill({ json: { state: 'Unpinned' } })
      } else if (path === '/api/preferences/theme' && request.method() === 'GET') {
        await route.fulfill({ json: { mode: themeMode } })
      } else if (path === '/api/preferences/theme' && request.method() === 'PUT') {
        const preference = request.postDataJSON() as { mode: typeof themeMode }
        themeMode = preference.mode
        await route.fulfill({ json: { mode: themeMode } })
      } else if (path === '/api/admin/import-limits') {
        if (request.method() === 'PUT') {
          importLimits = request.postDataJSON() as typeof importLimits
        }
        await route.fulfill({ json: importLimits })
      } else {
        await route.fulfill({
          status: 404,
          contentType: 'application/problem+json',
          body: JSON.stringify({ status: 404, title: 'Unexpected test API request' }),
        })
      }
    })

    await page.goto(baseUrl)
    await expect(page.getByLabel('Account Description')).toBeFocused()
    await page.getByRole('heading', { name: 'Your Accounts' }).evaluate((heading) => heading.focus())
    await expect(page.getByLabel('Account Description')).toBeFocused()
    await expect(page.locator('a[href]')).toHaveCount(0)
    await expectAccessibleAcrossThemeAndViewports(page)
    await page.getByLabel('Account Description').fill(account.description)
    await page.getByLabel('Currency').selectOption('AUD')
    await page.getByRole('button', { name: 'Add Account' }).click()
    await expect(page.getByRole('button', { name: 'Back to Accounts' })).toBeFocused()
    await expectAccessibleAcrossThemeAndViewports(page)
    await page.getByRole('button', { name: 'Import Transactions' }).click()
    await expect(page.getByRole('button', { name: 'Back to Account' })).toBeFocused()
    await expectAccessibleAcrossThemeAndViewports(page)
    const firstFileChooser = page.waitForEvent('filechooser')
    await page.getByRole('button', { name: 'Choose CSV File' }).click()
    await (await firstFileChooser).setFiles({
      name: 'first-import.csv',
      mimeType: 'text/csv',
      buffer: Buffer.from('Date,Description,Amount\n2025-01-15,Market,10.00'),
    })
    await enterNewImportSettings(page, 'Browser Bank')
    await expectAccessibleAcrossThemeAndViewports(page)
    await fillSignedMapping(page)
    await page.getByRole('button', { name: 'Review Import' }).click()
    await page.getByRole('button', { name: 'Confirm Import' }).click()
    await expect(page.getByRole('status').filter({ hasText: '1 transactions imported successfully' })).toBeVisible()

    await page.getByRole('button', { name: 'Return to Account' }).click()
    await expect(page.getByRole('button', { name: 'Back to Accounts' })).toBeFocused()
    await page.getByRole('button', { name: 'Import Transactions' }).click()
    await expect(page.getByRole('button', { name: 'Back to Account' })).toBeFocused()
    await expect(picker(page)).toHaveValue(settingId)
    await page.getByRole('button', { name: 'Enter New Settings' }).click()
    await expect(page.getByLabel('Transaction Date Column')).toHaveValue('0')
    await expect(reviewButton(page)).toBeDisabled()
    await page.getByLabel('Incoming Transactions Use').selectOption('Negative')
    await page.locator('#csv-file').setInputFiles({
      name: 'second-import.csv',
      mimeType: 'text/csv',
      buffer: Buffer.from('Date,Description,Amount\n2025-01-16,Market second,20.00'),
    })
    await expect(page.getByLabel('Incoming Transactions Use')).toHaveValue('Negative')
    await page.getByRole('button', { name: 'Use Saved Setting' }).click()
    await expect(picker(page)).toHaveValue(settingId)
    await expect(page.getByRole('heading', { name: 'Map CSV Columns' })).toHaveCount(0)
    await expect(page.getByText('Selected file: second-import.csv')).toBeVisible()
    await expectAccessibleAcrossThemeAndViewports(page)

    await page.getByRole('button', { name: 'Import Limits' }).click()
    await expect(page.getByRole('button', { name: 'Back to the Application' })).toBeFocused()
    await expectAccessibleAcrossThemeAndViewports(page)
    await page.getByLabel('Maximum Rows per Import').fill('12000')
    await page.getByRole('button', { name: 'Save Limits' }).click()
    await expect(page.getByLabel('Maximum Rows per Import')).toHaveValue('12000')
    await page.getByRole('button', { name: 'Back to the Application' }).click()
    await expect(page.getByRole('button', { name: 'Back to Account' })).toBeFocused()
  })
})

async function ownerPage(browser: Browser, baseURL: string, viewport = { width: 1280, height: 720 }) {
  const storageState = process.env.PLAYWRIGHT_STORAGE_STATE
  if (!storageState) {
    throw new Error('Provide an authenticated owner storage state for the import-settings journeys.')
  }

  const context = await browser.newContext({ baseURL, storageState, viewport })
  const page = await context.newPage()
  await page.goto('/')
  return { context, page }
}

const picker = (page: Page) => page.getByLabel('Import Setting', { exact: true })
const reviewButton = (page: Page) => page.getByRole('button', { name: 'Review Import', exact: true })

async function createAccount(page: Page, description: string) {
  await page.goto('/')
  await expect(page.getByRole('heading', { name: 'Your Accounts' })).toBeVisible()
  await page.getByLabel('Account Description').fill(description)
  await page.getByLabel('Currency').selectOption('AUD')
  await page.getByRole('button', { name: 'Add Account' }).click()
  await expect(page.getByRole('heading', { name: 'Account Details' })).toBeVisible()
}

async function openAccount(page: Page, description: string) {
  await page.goto('/')
  await page.getByRole('button', { name: new RegExp(description) }).click()
  await expect(page.getByRole('heading', { name: 'Account Details' })).toBeVisible()
}

async function startImport(page: Page) {
  await page.getByRole('button', { name: 'Import Transactions' }).click()
  await expect(page.getByRole('button', { name: 'Choose CSV File' })).toBeEnabled()
  await expect(page.getByText('Loading import settings…')).toHaveCount(0)
}

async function chooseFile(page: Page, name: string, contents: string) {
  await expect(page.getByRole('button', { name: 'Choose CSV File' })).toBeEnabled()
  await page.locator('#csv-file').setInputFiles({ name, mimeType: 'text/csv', buffer: Buffer.from(contents) })
  await expect(page.getByText(`Selected file: ${name}`)).toBeVisible()
}

async function fillSignedMapping(page: Page) {
  await page.getByLabel('Transaction Date Column').selectOption('0')
  await page.getByLabel('Description Column').selectOption('1')
  await page.getByLabel('Date Format').selectOption('yyyy-MM-dd')
  await page.getByLabel('Signed Amount Column').selectOption('2')
  await page.getByLabel('Incoming Transactions Use').selectOption('Positive')
  await page.getByLabel('Number Format Used in This File').selectOption('dot-decimal-comma-grouping')
}

async function reviewAndConfirm(page: Page) {
  await expect(reviewButton(page)).toBeEnabled()
  await reviewButton(page).click()
  const confirm = page.getByRole('button', { name: 'Confirm Import' })
  // Confirm stays disabled until the availability check reports the preview ready.
  await expect(confirm).toBeEnabled()
  await confirm.click()
  await expect(page.getByRole('status').filter({ hasText: 'transactions imported successfully' })).toBeVisible()
}

async function expectDetails(page: Page, rows: [string, string][]) {
  for (const [label, value] of rows) {
    await expect(page.locator('#import-setting-details dl > div').filter({ hasText: label }).locator('dd'))
      .toHaveText(value)
  }
}

async function expectNoViolations(page: Page) {
  const accessibility = await new AxeBuilder({ page }).withTags(axeTags).analyze()
  expect(accessibility.violations).toEqual([])
}

async function expectAccessibleAcrossThemeAndViewports(page: Page) {
  await expect(page.locator('a, [role="link"]')).toHaveCount(0)
  const themeSelector = page.getByRole('combobox', { name: 'Theme' })
  for (const viewport of [{ width: 320, height: 812 }, { width: 1280, height: 720 }]) {
    await page.setViewportSize(viewport)
    for (const mode of ['Light', 'Dark', 'System'] as const) {
      await themeSelector.selectOption(mode)
      await expect(themeSelector).toHaveValue(mode)
      const colorSchemes = mode === 'System'
        ? ['light', 'dark'] as const
        : [mode === 'Dark' ? 'dark' : 'light'] as const
      for (const colorScheme of colorSchemes) {
        await page.emulateMedia({ colorScheme })
        await expect.poll(() => page.locator('html').evaluate((element) =>
          element.classList.contains('dark')))
          .toBe(mode === 'Dark' || mode === 'System' && colorScheme === 'dark')
        await expect.poll(() => page.locator('html').evaluate((element) =>
          element.ownerDocument.documentElement.scrollWidth
          <= element.ownerDocument.documentElement.clientWidth)).toBe(true)
        await expectNoViolations(page)
      }
    }
  }
}
