import AxeBuilder from '@axe-core/playwright'
import { expect, test, type Page } from '@playwright/test'
import { gotoAccounts } from './fixtures.js'

// specs/038-close-validation-gaps: field errors for the account description and registration, with
// the API mocked.

const accountId = '550e8400-e29b-41d4-a716-446655440038'
const currency = {
  code: 'AUD',
  minorUnits: 2,
  name: 'Australian Dollar',
  amountFormats: [{
    id: 'dot-decimal-comma-grouping',
    decimalSeparator: '.',
    groupSeparator: ',',
    reference: 'CLDR',
    version: '44.0',
  }],
}

type Api = {
  /** Every request that would store something. */
  writes: { path: string; body: unknown }[]
  /** The answer to the next write, when it is to be rejected. */
  rejection: Record<string, string[]> | null
}

async function mockApi(page: Page, signedIn: boolean): Promise<Api> {
  const api: Api = { writes: [], rejection: null }
  await page.route((url) => url.pathname.startsWith('/api/'), async (route) => {
    const request = route.request()
    const path = new URL(request.url()).pathname
    if (path === '/api/security/session') {
      return signedIn
        ? route.fulfill({ json: { id: 'browser-user', roles: [] } })
        : route.fulfill({ status: 401, json: { title: 'Unauthorized' } })
    }
    if (path === '/api/security/csrf-token') return route.fulfill({ json: { requestToken: 'test-token' } })
    if (request.method() !== 'GET') {
      api.writes.push({ path, body: request.postDataJSON() })
      return route.fulfill({
        status: 400,
        json: { title: 'The details are invalid.', errors: api.rejection ?? {} },
      })
    }
    if (path === '/api/preferences/navigation') return route.fulfill({ json: { state: 'Unpinned' } })
    if (path === '/api/preferences/theme') return route.fulfill({ json: { mode: 'Light' } })
    if (path === '/api/accounts') {
      return route.fulfill({ json: [{ id: accountId, description: 'Browser account', currencyCode: 'AUD' }] })
    }
    if (path === '/api/currencies') return route.fulfill({ json: [currency] })
    return route.fulfill({ status: 404, json: { title: `Unexpected request: ${path}` } })
  })
  return api
}

async function expectAccessibleInBothThemes(page: Page) {
  for (const dark of [false, true]) {
    await page.locator('html').evaluate((element, on) => element.classList.toggle('dark', on), dark)
    const results = await new AxeBuilder({ page })
      .withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa'])
      .analyze()
    expect(results.violations).toEqual([])
  }
}

test('account description and currency errors show on their fields', async ({ page }) => {
  const api = await mockApi(page, true)
  await gotoAccounts(page)
  const description = page.getByLabel('Account Description')
  const currencyField = page.getByLabel('Currency')
  const add = page.getByRole('button', { name: 'Add Account' })

  await description.fill('   ')
  await add.click()
  await expect(description).toHaveAccessibleDescription('Enter an account description')
  await expect(currencyField).toHaveAccessibleDescription('Select a currency')
  await expect(description).toBeFocused()
  await expect(description).toHaveAttribute('aria-invalid', 'true')

  await description.fill('Visa 4111 1111 1111 1111')
  await currencyField.selectOption('AUD')
  await add.click()
  await expect(description).toHaveAccessibleDescription('Remove account and card numbers from the description')
  await expect(description).toHaveValue('Visa 4111 1111 1111 1111')
  await expectAccessibleInBothThemes(page)
  expect(api.writes).toEqual([])

  api.rejection = { description: ['Remove account and card numbers from the description.'] }
  await description.fill('Holiday savings')
  await add.click()
  await expect(description).toHaveAccessibleDescription('Remove account and card numbers from the description.')
  await expect(description).toBeFocused()
  await expect(description).toHaveValue('Holiday savings')
  await expect(currencyField).toHaveValue('AUD')
  await expect(page.getByRole('alert')).toHaveCount(0)
  expect(api.writes).toHaveLength(1)
})

// specs/039-close-remaining-gaps: the sign-in input rules.
test('sign-in errors show on their fields in place of the browser\'s own', async ({ page }) => {
  const api = await mockApi(page, false)
  await page.goto('/')
  const email = page.getByLabel('Email')
  const password = page.getByLabel('Password')
  const signIn = page.getByRole('button', { name: 'Sign In' })

  await email.fill('not-an-address')
  await signIn.click()
  await expect(email).toHaveAccessibleDescription('Enter a valid email address of up to 256 characters')
  await expect(password).toHaveAccessibleDescription('Enter your password')
  await expect(email).toBeFocused()
  await expect(email).toHaveAttribute('aria-invalid', 'true')
  await expectAccessibleInBothThemes(page)
  expect(api.writes).toEqual([])

  api.rejection = { email: ['Enter a valid email address of up to 256 characters.'] }
  await email.fill('person@example.com')
  await password.fill('anything')
  await signIn.click()
  await expect(email).toHaveAccessibleDescription('Enter a valid email address of up to 256 characters.')
  await expect(email).toBeFocused()
  await expect(password).toHaveValue('anything')
  await expect(page.getByRole('alert')).toHaveCount(0)
  expect(api.writes.map((write) => write.path)).toEqual(['/api/security/login'])
})

test('registration errors show on their fields', async ({ page }) => {
  const api = await mockApi(page, false)
  await page.goto('/')
  await page.getByRole('button', { name: 'New Here? Create an Account' }).click()
  const email = page.getByLabel('Email')
  const password = page.getByLabel('Password')
  const create = page.getByRole('button', { name: 'Create Account', exact: true })

  await email.fill('o\'brien@example.com')
  await password.fill('weakpassword')
  await create.click()
  await expect(email).toHaveAccessibleDescription('Enter a valid email address of up to 256 characters')
  await expect(password).toHaveAccessibleDescription(
    /Include an uppercase letter\. Include a number\. Include a symbol$/,
  )
  await expect(email).toBeFocused()
  await expectAccessibleInBothThemes(page)
  expect(api.writes).toEqual([])

  api.rejection = { password: ['Include a symbol.'] }
  await email.fill('person@example.com')
  await password.fill('Not-a-real!Password-1')
  await create.click()
  await expect(password).toHaveAccessibleDescription(/Include a symbol\.$/)
  await expect(password).toBeFocused()
  await expect(email).toHaveValue('person@example.com')
  await expect(password).toHaveValue('Not-a-real!Password-1')
  await expect(page.getByRole('alert')).toHaveCount(0)
  expect(api.writes.map((write) => write.path)).toEqual(['/api/security/register'])

  // specs/040-close-open-gaps: only the server knows an address is registered.
  api.rejection = { email: ['An account with this email already exists.'] }
  await password.fill('Not-a-real!Password-2')
  await create.click()
  await expect(email).toHaveAccessibleDescription('An account with this email already exists.')
  await expect(email).toBeFocused()
  await expect(email).toHaveValue('person@example.com')
  await expectAccessibleInBothThemes(page)
})
