import AxeBuilder from '@axe-core/playwright'
import type { BrowserContext } from '@playwright/test'
import { randomUUID } from 'node:crypto'
import { test, expect, openAccounts } from './fixtures.js'

const testPassword = 'Clutch-E2e!Password-2026'

// A new user, signed in, with the anti-forgery header for its API calls.
async function registerAndSignIn(context: BrowserContext, email: string) {
  const token = async () => {
    const response = await context.request.get('/api/security/csrf-token')
    expect(response.ok(), `${response.status()} ${await response.text()}`).toBeTruthy()
    return { 'X-CSRF-TOKEN': (await response.json() as { requestToken: string }).requestToken }
  }
  const data = { email, password: testPassword }
  const registration = await context.request.post('/api/security/register', { headers: await token(), data })
  expect(registration.status(), await registration.text()).toBe(201)
  const login = await context.request.post('/api/security/login', { headers: await token(), data })
  expect(login.status(), await login.text()).toBe(204)
  return token
}

test.describe('delete account', () => {
  test('cancels, then deletes an account with mortgage details and removes them with it', async ({ browser }) => {
    const baseUrl = process.env.PLAYWRIGHT_BASE_URL ?? 'http://127.0.0.1:5173'
    const context = await browser.newContext({ baseURL: baseUrl, storageState: { cookies: [], origins: [] } })
    const headers = await registerAndSignIn(context, `delete-account-${randomUUID()}@example.test`)
    const page = await context.newPage()
    await page.goto(baseUrl)
    await openAccounts(page)
    await expect(page.getByRole('heading', { name: 'Your Accounts' })).toBeVisible()

    const description = `Closing offset ${Date.now()}`
    await page.getByLabel('Account Description').fill(description)
    await page.getByLabel('Currency').selectOption('AUD')
    await page.getByRole('button', { name: 'Add Account' }).click()
    await expect(page.getByRole('heading', { name: 'Account Details' })).toBeVisible()

    const accounts = await (await context.request.get('/api/accounts')).json() as { id: string }[]
    const saved = await context.request.put(`/api/accounts/${accounts[0]!.id}/mortgage`, {
      headers: await headers(),
      data: {
        version: 0,
        openingBalance: 250000,
        duration: 360,
        disbursalDate: '2000-01-01',
        paymentFrequency: 'Monthly',
        interestRateChanges: [{ newInterestRate: 5.25, effectiveDate: '2000-01-01' }],
      },
    })
    expect(saved.status(), await saved.text()).toBe(200)
    expect(await (await context.request.get('/api/mortgages')).json()).toHaveLength(1)

    const trigger = page.getByRole('button', { name: 'Delete Account' })
    const dialog = page.getByRole('alertdialog', { name: 'Delete Account' })
    await trigger.click()
    await expect(dialog).toContainText(`Delete ${description}?`)
    await expect(dialog).toContainText('all of its transactions')
    await expect(dialog).toContainText('This cannot be undone.')
    await expect(dialog.getByRole('button', { name: 'Cancel' })).toBeFocused()
    const accessibility = await new AxeBuilder({ page })
      .withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa'])
      .analyze()
    expect(accessibility.violations).toEqual([])
    await dialog.getByRole('button', { name: 'Cancel' }).click()
    await expect(dialog).toHaveCount(0)
    await expect(trigger).toBeFocused()
    expect(await (await context.request.get('/api/accounts')).json()).toHaveLength(1)

    await trigger.click()
    await dialog.getByRole('button', { name: 'Delete', exact: true }).click()

    await expect(page.getByRole('heading', { name: 'Your Accounts' })).toBeVisible()
    await expect(page.getByRole('button', { name: description })).toHaveCount(0)
    expect(await (await context.request.get('/api/accounts')).json()).toHaveLength(0)
    expect(await (await context.request.get('/api/mortgages')).json()).toEqual([])
    await context.close()
  })
})
