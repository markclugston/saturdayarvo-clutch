import { expect, test } from '@playwright/test'

// 068 FR-011, SC-007 (research R1): one currency's Cash at Bank cards fit a maximised Chrome window on a
// 1920×1080 screen at 100% scaling, so the content panel does not scroll.
const VIEWPORT = { width: 1920, height: 913 }

const months = Array.from({ length: 30 }, (_, index) => ({
  month: `${2024 + Math.floor(index / 12)}-${String((index % 12) + 1).padStart(2, '0')}`,
  total: `${(index % 6 + 1) * 4000}.00`,
  delta: `${index % 3 === 1 ? '-' : ''}${(index % 4 + 1) * 1250}.00`,
}))

test('one currency of Cash at Bank fits 1920×1080 with no vertical scroll', async ({ page }) => {
  await page.setViewportSize(VIEWPORT)
  await page.route((url) => url.pathname.startsWith('/api/'), async (route) => {
    const path = new URL(route.request().url()).pathname
    if (path === '/api/security/session') await route.fulfill({ json: { id: 'browser-user', roles: [] } })
    else if (path === '/api/preferences/navigation') await route.fulfill({ json: { state: 'Unpinned' } })
    else if (path === '/api/preferences/theme') await route.fulfill({ json: { mode: 'Light' } })
    else if (path === '/api/security/csrf-token') await route.fulfill({ json: { requestToken: 'test-token' } })
    else if (path === '/api/dashboard/cash-at-bank-delta') {
      await route.fulfill({ json: { charts: [{ currencyCode: 'AUD', months }] } })
    } else await route.fulfill({ status: 404, json: { title: `Unexpected request: ${path}` } })
  })

  await page.goto('/')
  await page.getByRole('navigation', { name: 'Dashboard' }).getByRole('button', { name: 'Cash at Bank' }).click()
  const delta = page.locator('section section').filter({ has: page.getByRole('heading', { name: 'Cash at Bank Delta', exact: true }) })
  await expect(delta.getByRole('img', { name: /\d{4}:/ }).first()).toBeVisible()
  await expect(page.getByRole('heading', { level: 2 })).toHaveText(['Cash at Bank', 'Cash at Bank Delta'])

  const main = page.getByRole('main')
  await expect.poll(() => main.evaluate((element) => element.scrollHeight <= element.clientHeight)).toBe(true)
  // Both cards end inside the content panel.
  const panel = (await main.boundingBox())!
  const bottom = (await delta.boundingBox())!
  expect(bottom.y + bottom.height).toBeLessThanOrEqual(panel.y + panel.height)
})

const asset = (name: string) => ({
  name,
  currencyCode: 'AUD',
  latestValuation: { value: '420000.00', valuationDate: '2026-09-01' },
  debt: '-123456.78',
  months: Array.from({ length: 14 }, (_, index) => ({
    month: `${2025 + Math.floor((index + 9) / 12)}-${String(((index + 9) % 12) + 1).padStart(2, '0')}`,
    position: `${index % 5 === 1 ? '-' : ''}${(index % 4 + 1) * 1500}.00`,
    income: '2000.00',
    expense: '800.00',
  })),
})

// 068 FR-011: two properties, each with its chart, fit the same window.
test('two properties fit 1920×1080 with no vertical scroll', async ({ page }) => {
  await page.setViewportSize(VIEWPORT)
  await page.route((url) => url.pathname.startsWith('/api/'), async (route) => {
    const path = new URL(route.request().url()).pathname
    if (path === '/api/security/session') await route.fulfill({ json: { id: 'browser-user', roles: [] } })
    else if (path === '/api/preferences/navigation') await route.fulfill({ json: { state: 'Unpinned' } })
    else if (path === '/api/preferences/theme') await route.fulfill({ json: { mode: 'Light' } })
    else if (path === '/api/security/csrf-token') await route.fulfill({ json: { requestToken: 'test-token' } })
    else if (path === '/api/dashboard/properties') {
      await route.fulfill({ json: { assets: [asset('Rental Unit'), asset('Holiday House')] } })
    } else await route.fulfill({ status: 404, json: { title: `Unexpected request: ${path}` } })
  })

  await page.goto('/')
  await page.getByRole('navigation', { name: 'Dashboard' }).getByRole('button', { name: 'Properties' }).click()
  await expect(page.getByRole('heading', { level: 2 })).toHaveText(['Rental Unit', 'Holiday House'])
  await expect(page.getByRole('img', { name: /cash invested/ }).first()).toBeVisible()

  const main = page.getByRole('main')
  await expect.poll(() => main.evaluate((element) => element.scrollHeight <= element.clientHeight)).toBe(true)
  const panel = (await main.boundingBox())!
  const last = (await page.getByRole('heading', { level: 2, name: 'Holiday House' }).locator('xpath=ancestor::section[1]').boundingBox())!
  expect(last.y + last.height).toBeLessThanOrEqual(panel.y + panel.height)
})
