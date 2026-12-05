import { randomUUID } from 'node:crypto'
import AxeBuilder from '@axe-core/playwright'
import type { Browser, Page } from '@playwright/test'
import { test, expect, enterSignedConfiguration, saveAndReviewButton, gotoAccounts, openAccounts } from './fixtures.js'

const axeTags = ['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa']
const mismatch = 'This configuration does not match this file or account currency. Change its values or select another configuration.'
const nameTaken = 'A configuration with this name already exists. Enter a different name.'
const changedElsewhere = 'This CSV file configuration was changed elsewhere. Its latest values are shown.'

const bankwestCsv = (day: string, date = `${day}/01/2025`) => [
  'BSB,Number,Transaction Date,Narration,Cheque,Debit,Credit,Balance',
  `x,x,${date},Market ${day},,12.34,,100.00`,
].join('\n')
const signedCsv = (day: string) => `Date,Description,Amount\n2025-01-${day},Market ${day},10.00`
const signedMapping = {
  dateColumn: 0,
  descriptionColumn: 1,
  dateFormat: 'yyyy-MM-dd',
  amountMode: 'Signed',
  signedAmountColumn: 2,
  incomingSign: 'Positive',
}
const panelLabels = [
  'Configuration Name', 'Transaction Date Column', 'Description Column', 'Date Format',
  'Amount Mapping', 'Balance Column (Optional)',
]

type Configuration = { id: string; name: string; isSystem: boolean; version: number }

test.describe('CSV file configurations', () => {
  test('guides two steps and shows the selected configuration in the entry controls', async ({ baseURL, browser }) => {
    const { context, page } = await ownerPage(browser, baseURL!)
    try {
      const account = `Bankwest ${randomUUID()}`
      await createAccount(page, account)
      await startImport(page)

      // Nothing can be entered, and nothing reviewed, before a file is chosen (SC-003).
      await expect(page.getByRole('heading', { name: 'Step 1: Select A CSV File To Import' })).toBeVisible()
      await expect(page.getByRole('heading', { name: 'Step 2: Select The Configuration of The CSV File' }))
        .toBeVisible()
      await expect(page.getByRole('button', { name: /^(View|Hide|Enter|Use)\b/ })).toHaveCount(0)
      await expect(picker(page)).toBeDisabled()
      for (const label of panelLabels) {
        await expect(page.getByLabel(label)).toBeDisabled()
        await expect(page.getByLabel(label)).toHaveValue(label === 'Date Format' ? 'Not Determined Yet' : '')
      }
      await expect(saveAndReviewButton(page)).toBeDisabled()
      await expectAccessibleAcrossThemeAndViewports(page)

      // A file the configuration does not fit says so (step 2 stays open to change).
      await chooseFile(page, 'narrow.csv', signedCsv('01'))
      await expect(picker(page)).toBeEnabled()
      await expect(saveAndReviewButton(page)).toBeDisabled()
      await picker(page).selectOption({ label: 'Bankwest' })

      // Every value is visible with no extra click (SC-001).
      await expect(page.getByLabel('Configuration Name')).toHaveValue('Bankwest')
      await expect(page.getByText('System Configuration', { exact: true })).toBeVisible()
      await expect(page.getByRole('button', { name: 'Delete Configuration' })).toHaveCount(0)
      await expectValues(page, [
        ['Transaction Date Column', '2'],
        ['Description Column', '3'],
        ['Date Format', 'Day/Month/Year (DD/MM/YYYY)'],
        ['Amount Mapping', 'SeparateIncomingOutgoing'],
        ['Incoming Amount Column', '6'],
        ['Outgoing Amount Column', '5'],
        ['Balance Column (Optional)', '7'],
      ])
      await expect(selectedOption(page, 'Balance Column (Optional)')).toHaveText('8: Not in This File')
      await expect(page.getByRole('alert')).toHaveText(mismatch)

      await chooseFile(page, 'bankwest.csv', bankwestCsv('15'))
      await expect(selectedOption(page, 'Transaction Date Column')).toHaveText('3: Transaction Date')
      await expect(selectedOption(page, 'Balance Column (Optional)')).toHaveText('8: Balance')
      await expect(page.getByRole('alert')).toHaveCount(0)
      await expect(page.getByLabel('Number Format')).toHaveCount(0)
      await expectAccessibleAcrossThemeAndViewports(page)
      await reviewAndConfirm(page, reviewButton(page))

      // A repeat import needs no selection or entry, on this device or another.
      await page.getByRole('button', { name: 'Return to Account' }).click()
      await startImport(page)
      await expect(selected(page)).toHaveText('Bankwest')
      await expect(page.getByLabel('Configuration Name')).toHaveValue('Bankwest')
      await expect(page.getByLabel('Configuration Name')).toBeDisabled()
      await expect(reviewButton(page)).toBeDisabled()
      await chooseFile(page, 'bankwest-2.csv', bankwestCsv('16'))
      await reviewAndConfirm(page, reviewButton(page))
      const device = await ownerPage(browser, baseURL!, { width: 375, height: 812 })
      try {
        await openAccount(device.page, account)
        await startImport(device.page)
        await expect(selected(device.page)).toHaveText('Bankwest')
      } finally {
        await device.context.close()
      }
    } finally {
      await context.close()
    }
  })

  test('saves a changed configuration with one click and updates it in place', async ({ baseURL, browser }) => {
    const { context, page } = await ownerPage(browser, baseURL!)
    try {
      const first = `Deriver ${randomUUID()}`
      const second = `Reuser ${randomUUID()}`
      const name = `Bankwest Credit ${randomUUID()}`
      const renamed = `${name} renamed`
      await createAccount(page, first)
      await startImport(page)
      await chooseFile(page, 'us.csv', bankwestCsv('15', '01/15/2025'))
      await picker(page).selectOption({ label: 'Bankwest' })
      await expect(reviewButton(page)).toBeEnabled()

      // The label follows whether the panel differs from the selection (SC-005).
      await page.getByLabel('Balance Column (Optional)').selectOption('')
      await expect(saveAndReviewButton(page)).toBeEnabled()
      await page.getByLabel('Balance Column (Optional)').selectOption('7')
      await expect(reviewButton(page)).toBeEnabled()

      // The saved format is kept until the date column changes; picking it again reads the file.
      await expect(page.getByLabel('Date Format')).toHaveValue('Day/Month/Year (DD/MM/YYYY)')
      await page.getByLabel('Transaction Date Column').selectOption('0')
      await page.getByLabel('Transaction Date Column').selectOption('2')
      await expect(page.getByLabel('Date Format')).toHaveValue('Month/Day/Year (MM/DD/YYYY)')

      // A system name is reserved.
      await saveAndReviewButton(page).click()
      await expect(page.getByLabel('Configuration Name')).toHaveAccessibleDescription(nameTaken)
      await expect(page.getByLabel('Configuration Name')).toBeFocused()
      await expectAccessibleAcrossThemeAndViewports(page)

      // One click saves and reviews (SC-002), and the saved configuration outlives a cancelled review.
      await page.getByLabel('Configuration Name').fill(name)
      await saveAndReviewButton(page).click()
      const cancel = page.getByRole('button', { name: 'Cancel Review' })
      await expect(cancel).toBeEnabled()
      await cancel.click()
      // The page returns to the account only once the server has cancelled the review.
      await expect(page.getByRole('heading', { name: 'Account Details' })).toBeVisible()
      await createAccount(page, second)
      await startImport(page)
      await expect(picker(page)).toHaveValue('')
      await chooseFile(page, 'us-2.csv', bankwestCsv('16', '01/16/2025'))
      await picker(page).selectOption({ label: name })
      await expect(page.getByText('Your Configuration', { exact: true })).toBeVisible()
      await expect(page.getByLabel('Date Format')).toHaveValue('Month/Day/Year (MM/DD/YYYY)')
      await reviewAndConfirm(page, reviewButton(page))
      const bankwest = await listedConfigurations(page, first)
      expect(bankwest.find((item) => item.isSystem)?.version).toBe(1)

      // Changes to a user configuration update it for every account that remembers it.
      await openAccount(page, first)
      await startImport(page)
      await chooseFile(page, 'us-3.csv', bankwestCsv('17', '01/17/2025'))
      await picker(page).selectOption({ label: name })
      await page.getByLabel('Configuration Name').fill(renamed)
      await page.getByLabel('Balance Column (Optional)').selectOption('')
      await reviewAndConfirm(page, saveAndReviewButton(page))
      await openAccount(page, second)
      await startImport(page)
      await expect(selected(page)).toHaveText(renamed)
      await expect(page.getByLabel('Balance Column (Optional)')).toHaveValue('')
      await expect(page.getByRole('option', { name, exact: true })).toHaveCount(0)

      // Selecting another discards changes without warning.
      await chooseFile(page, 'us-4.csv', bankwestCsv('18', '01/18/2025'))
      await page.getByLabel('Configuration Name').fill('Unsaved')
      await picker(page).selectOption({ label: 'Bankwest' })
      await expect(page.getByLabel('Configuration Name')).toHaveValue('Bankwest')
      await expect(page.getByRole('alertdialog')).toHaveCount(0)
      await picker(page).selectOption('')
      await expect(page.getByLabel('Configuration Name')).toHaveValue('')
    } finally {
      await context.close()
    }
  })

  test('works out the date and number formats, asking only when the dates allow two', async ({ baseURL, browser }) => {
    const { context, page } = await ownerPage(browser, baseURL!)
    try {
      const account = `Detected ${randomUUID()}`
      const name = `Month names ${randomUUID()}`
      await createAccount(page, account)
      await startImport(page)
      const dates = (first: string, second: string) =>
        `Date,Description,Amount\n${first},Market,"1.234,56"\n${second},Cafe,"-12,00"`

      // A column that is not dates names the first row that cannot be read.
      await chooseFile(page, 'names.csv', dates('14-Aug-2026', '03-Sep-2026'))
      await page.getByLabel('Transaction Date Column').selectOption('1')
      await expect(page.getByLabel('Transaction Date Column')).toHaveAccessibleDescription(/Row 2 fits no date format/)

      // Two readings still fit after every row, so the user is asked.
      await chooseFile(page, 'either.csv', dates('03/04/2026', '05/06/2026'))
      await page.getByLabel('Transaction Date Column').selectOption('0')
      await expect(page.getByLabel('Date Format').locator('option')).toHaveText([
        'Choose the date format', /^Day\/Month\/Year/, /^Month\/Day\/Year/,
      ])
      await expectAccessibleAcrossThemeAndViewports(page)

      await chooseFile(page, 'month-names.csv', dates('14-Aug-2026', '03-Sep-2026'))
      await page.getByLabel('Transaction Date Column').selectOption('0')
      await expect(page.getByLabel('Date Format')).toHaveValue('Day-Month-Year (DD-MMM-YYYY)')
      await page.getByLabel('Configuration Name').fill(name)
      await page.getByLabel('Description Column').selectOption('1')
      await page.getByLabel('Amount Mapping').selectOption('Signed')
      await page.getByLabel('Signed Amount Column').selectOption('2')
      await page.getByLabel('Incoming Transactions Use').selectOption('Positive')
      await expect(page.getByLabel('Number Format')).toHaveCount(0)
      await reviewAndConfirm(page, saveAndReviewButton(page))

      const saved = (await listedConfigurations(page, account)).find((item) => item.name === name)
      expect(saved).toMatchObject({ mapping: { dateFormat: 'dd-MMM-yyyy' } })
      expect(JSON.stringify(saved)).not.toContain('numberFormat')
    } finally {
      await context.close()
    }
  })

  test('rejects every broken rule on the server, saving nothing', async ({ baseURL, browser }) => {
    const { context, page } = await ownerPage(browser, baseURL!)
    try {
      const account = `Validated ${randomUUID()}`
      const name = `Guarded ${randomUUID()}`
      const accountId = await createAccount(page, account)
      await startImport(page)
      await chooseFile(page, 'first.csv', signedCsv('01'))
      await enterSignedConfiguration(page, name)
      await reviewAndConfirm(page, saveAndReviewButton(page))
      const saved = (await listedConfigurations(page, account)).find((item) => item.name === name)!

      // The same rules the panel applies, sent straight to the server (SC-004).
      const post = async (fields: Record<string, string>, csv: string | null = signedCsv('02')) => {
        const response = await page.context().request.post(`/api/accounts/${accountId}/import-reviews`, {
          headers: await csrfHeaders(page),
          multipart: {
            ...fields,
            ...(csv === null ? {} : {
              file: { name: 'direct.csv', mimeType: 'text/csv', buffer: Buffer.from(csv) },
            }),
          },
        })
        const body = await response.json() as { errors?: Record<string, string[]> }
        return { status: response.status(), keys: Object.keys(body.errors ?? {}) }
      }
      const mapping = JSON.stringify(signedMapping)
      const change = {
        configurationId: saved.id, configurationVersion: String(saved.version),
        configurationName: `${name} direct`, mapping,
      }
      expect((await post({ configurationId: saved.id }, null)).status).toBe(400)
      expect(await post({})).toEqual({ status: 400, keys: ['configurationId'] })
      expect((await post({ configurationName: '  ', mapping })).keys).toContain('configurationName')
      expect(await post({ configurationName: name.toUpperCase(), mapping }))
        .toMatchObject({ status: 409, keys: expect.arrayContaining(['configurationName']) })
      expect((await post({
        ...change, mapping: JSON.stringify({ ...signedMapping, descriptionColumn: 0 }),
      })).keys).toContain('descriptionColumn')
      expect((await post({
        ...change, mapping: JSON.stringify({ ...signedMapping, balanceColumn: 9 }),
      })).keys).toContain('balanceColumn')
      expect((await post(change, 'Date,Description,Amount\nnot-a-date,Market,1.00')).keys)
        .toContain('rowNumber')
      expect(await post({ ...change, configurationVersion: '999' }))
        .toMatchObject({ status: 409, keys: expect.arrayContaining(['configurationId']) })
      expect(await post({ ...change, configurationId: randomUUID() }))
        .toMatchObject({ status: 409, keys: expect.arrayContaining(['configurationId']) })
      const unchanged = await listedConfigurations(page, account)
      expect(unchanged.find((item) => item.id === saved.id)).toMatchObject({ name, version: saved.version })
      expect(unchanged.filter((item) => item.name.startsWith(name))).toHaveLength(1)

      // A change made elsewhere is reported, and the latest values are shown.
      await openAccount(page, account)
      await startImport(page)
      await chooseFile(page, 'stale.csv', signedCsv('03'))
      await page.getByLabel('Incoming Transactions Use').selectOption('Negative')
      expect((await post({ ...change, configurationName: `${name} elsewhere` })).status).toBe(201)
      await cancelActiveImport(page, accountId)
      await expect(saveAndReviewButton(page)).toBeEnabled()
      await saveAndReviewButton(page).click()
      await expect(picker(page)).toHaveAccessibleDescription(changedElsewhere)
      await expect(picker(page)).toBeFocused()
      await expect(page.getByLabel('Configuration Name')).toHaveValue(`${name} elsewhere`)
      await expect(page.getByLabel('Incoming Transactions Use')).toHaveValue('Positive')
      await expectAccessibleAcrossThemeAndViewports(page)
    } finally {
      await context.close()
    }
  })

  test('deletes a user configuration from every account that remembers it', async ({ baseURL, browser }) => {
    const { context, page } = await ownerPage(browser, baseURL!)
    try {
      const first = `Deleter ${randomUUID()}`
      const second = `Sharer ${randomUUID()}`
      const name = `Short lived ${randomUUID()}`
      await createAccount(page, first)
      await startImport(page)
      await chooseFile(page, 'first.csv', signedCsv('01'))
      await enterSignedConfiguration(page, name)
      await reviewAndConfirm(page, saveAndReviewButton(page))
      await createAccount(page, second)
      await startImport(page)
      await chooseFile(page, 'second.csv', signedCsv('02'))
      await picker(page).selectOption({ label: name })
      await reviewAndConfirm(page, reviewButton(page))
      await page.getByRole('button', { name: 'Return to Account' }).click()
      await startImport(page)
      await expect(selected(page)).toHaveText(name)

      // Deletion is offered with the other inputs, once a file is chosen.
      const trigger = page.getByRole('button', { name: 'Delete Configuration' })
      await expect(trigger).toBeDisabled()
      await chooseFile(page, 'third.csv', signedCsv('03'))
      await trigger.focus()
      await page.keyboard.press('Enter')
      const dialog = page.getByRole('alertdialog', { name: 'Delete CSV File Configuration' })
      await expect(dialog).toContainText(
        `This permanently deletes “${name}”. Accounts using it will need a new selection. This cannot be undone.`)
      await expect(dialog.getByRole('button', { name: 'Cancel' })).toBeFocused()
      await expectNoViolations(page)
      await dialog.getByRole('button', { name: 'Cancel' }).click()
      await expect(dialog).toHaveCount(0)
      await expect(trigger).toBeFocused()
      await expect(selected(page)).toHaveText(name)

      await trigger.click()
      await dialog.getByRole('button', { name: 'Delete', exact: true }).click()
      await expect(page.getByText(`“${name}” was deleted.`)).toBeVisible()
      await expect(picker(page)).toBeFocused()
      await expect(picker(page)).toHaveValue('')
      await expect(page.getByLabel('Configuration Name')).toHaveValue('')
      await expect(page.getByRole('option', { name, exact: true })).toHaveCount(0)

      // No account offers it again, and the system configuration remains.
      for (const account of [first, second]) {
        await openAccount(page, account)
        await startImport(page)
        await expect(picker(page)).toHaveValue('')
        await expect(page.getByRole('option', { name, exact: true })).toHaveCount(0)
        await expect(page.getByRole('option', { name: 'Bankwest', exact: true })).toHaveCount(1)
      }
      const bankwest = await page.getByRole('option', { name: 'Bankwest', exact: true }).getAttribute('value')
      const refused = await page.context().request.delete(`/api/csv-file-configurations/${bankwest}`, {
        headers: await csrfHeaders(page),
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
    let accountCreated = false
    let saved = false
    const configurationId = '550e8400-e29b-41d4-a716-446655440099'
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
      } else if (path === `/api/accounts/${accountId}/csv-file-configurations`) {
        await route.fulfill({ json: {
          rememberedConfigurationId: saved ? configurationId : null,
          configurations: saved
            ? [{
                id: configurationId, name: 'Browser Bank', isSystem: false, version: 1,
                mapping: signedMapping,
              }]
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
        saved = true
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
            configurationId,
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
    await openAccounts(page)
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
    await enterSignedConfiguration(page, 'Browser Bank')
    await expectAccessibleAcrossThemeAndViewports(page)
    await saveAndReviewButton(page).click()
    await page.getByRole('button', { name: 'Confirm Import' }).click()
    await expect(page.getByRole('status').filter({ hasText: '1 transactions imported successfully' })).toBeVisible()

    await page.getByRole('button', { name: 'Return to Account' }).click()
    await expect(page.getByRole('button', { name: 'Back to Accounts' })).toBeFocused()
    await page.getByRole('button', { name: 'Import Transactions' }).click()
    await expect(page.getByRole('button', { name: 'Back to Account' })).toBeFocused()
    await expect(picker(page)).toHaveValue(configurationId)
    await chooseFile(page, 'second-import.csv', 'Date,Description,Amount\n2025-01-16,Market second,20.00')
    await page.getByLabel('Incoming Transactions Use').selectOption('Negative')
    await chooseFile(page, 'third-import.csv', 'Date,Description,Amount\n2025-01-17,Market third,30.00')
    await expect(page.getByLabel('Incoming Transactions Use')).toHaveValue('Negative')
    await expect(saveAndReviewButton(page)).toBeEnabled()
    await expectAccessibleAcrossThemeAndViewports(page)

    await page.getByRole('button', { name: 'Import Limits' }).click()
    await expect(page.getByRole('button', { name: 'Back to the Application' })).toBeFocused()
    await expectAccessibleAcrossThemeAndViewports(page)
    // Focus first: the field swaps in its plain digits then, which would drop the selection `fill` makes.
    await page.getByLabel('Maximum Rows per Import').focus()
    await page.getByLabel('Maximum Rows per Import').fill('12000')
    await page.getByRole('button', { name: 'Save Limits' }).click()
    await expect(page.getByLabel('Maximum Rows per Import')).toHaveValue('12,000')
    await page.getByRole('button', { name: 'Back to the Application' }).click()
    await expect(page.getByRole('button', { name: 'Back to Account' })).toBeFocused()
  })
})

async function ownerPage(browser: Browser, baseURL: string, viewport = { width: 1280, height: 720 }) {
  const storageState = process.env.PLAYWRIGHT_STORAGE_STATE
  if (!storageState) {
    throw new Error('Provide an authenticated owner storage state for the configuration journeys.')
  }

  const context = await browser.newContext({ baseURL, storageState, viewport })
  const page = await context.newPage()
  await gotoAccounts(page)
  return { context, page }
}

const picker = (page: Page) => page.getByLabel('CSV File Configuration', { exact: true })
const selected = (page: Page) => picker(page).locator('option:checked')
const selectedOption = (page: Page, label: string) => page.getByLabel(label).locator('option:checked')
const reviewButton = (page: Page) => page.getByRole('button', { name: 'Review Import', exact: true })

async function csrfHeaders(page: Page) {
  const response = await page.context().request.get('/api/security/csrf-token')
  const { requestToken } = await response.json() as { requestToken: string }
  return { 'X-CSRF-TOKEN': requestToken }
}

/** Creates the account, opens it and returns its ID. */
async function createAccount(page: Page, description: string) {
  await gotoAccounts(page)
  await expect(page.getByRole('heading', { name: 'Your Accounts' })).toBeVisible()
  await page.getByLabel('Account Description').fill(description)
  await page.getByLabel('Currency').selectOption('AUD')
  const creation = page.waitForResponse((response) =>
    new URL(response.url()).pathname === '/api/accounts' && response.request().method() === 'POST')
  await page.getByRole('button', { name: 'Add Account' }).click()
  const { id } = await (await creation).json() as { id: string }
  await expect(page.getByRole('heading', { name: 'Account Details' })).toBeVisible()
  return id
}

async function openAccount(page: Page, description: string) {
  await gotoAccounts(page)
  await page.getByRole('button', { name: new RegExp(description) }).click()
  await expect(page.getByRole('heading', { name: 'Account Details' })).toBeVisible()
}

async function listedConfigurations(page: Page, accountDescription: string): Promise<Configuration[]> {
  const accounts = await (await page.context().request.get('/api/accounts')).json() as
    { id: string; description: string }[]
  const account = accounts.find((item) => item.description === accountDescription)!
  const response = await page.context().request.get(`/api/accounts/${account.id}/csv-file-configurations`)
  expect(response.status()).toBe(200)
  return (await response.json() as { configurations: Configuration[] }).configurations
}

// Ends a preview started straight through the API, so the page can start its own.
async function cancelActiveImport(page: Page, accountId: string) {
  const status = await (await page.context().request.get(`/api/accounts/${accountId}/import-status`)).json() as
    { activeImport: { id: string } | null }
  const response = await page.context().request.delete(
    `/api/accounts/${accountId}/active-import-review?reviewId=${status.activeImport!.id}`,
    { headers: await csrfHeaders(page) },
  )
  expect(response.status()).toBe(204)
}

async function startImport(page: Page) {
  await page.getByRole('button', { name: 'Import Transactions' }).click()
  await expect(page.getByRole('button', { name: 'Choose CSV File' })).toBeEnabled()
  await expect(page.getByText('Loading CSV file configurations…')).toHaveCount(0)
}

async function chooseFile(page: Page, name: string, contents: string) {
  await expect(page.getByRole('button', { name: 'Choose CSV File' })).toBeEnabled()
  await page.locator('#csv-file').setInputFiles({ name, mimeType: 'text/csv', buffer: Buffer.from(contents) })
  await expect(page.getByText(`Selected file: ${name}`)).toBeVisible()
}

async function reviewAndConfirm(page: Page, button: ReturnType<Page['getByRole']>) {
  await expect(button).toBeEnabled()
  await button.click()
  const confirm = page.getByRole('button', { name: 'Confirm Import' })
  // Confirm stays disabled until the availability check reports the preview ready.
  await expect(confirm).toBeEnabled()
  await confirm.click()
  await expect(page.getByRole('status').filter({ hasText: 'transactions imported successfully' })).toBeVisible()
}

async function expectValues(page: Page, values: [string, string][]) {
  for (const [label, value] of values) {
    await expect(page.getByLabel(label)).toHaveValue(value)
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
