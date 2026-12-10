import AxeBuilder from '@axe-core/playwright'
import type { Browser, Locator, Page } from '@playwright/test'
import { test, expect, openAccounts } from './fixtures.js'

const grouped = (value: number) => value.toLocaleString('en-US')

/**
 * Replaces a formatted field's value. Focus comes first because the field swaps in its plain digits
 * then, which would drop the selection `fill` makes.
 */
async function enter(field: Locator, value: number) {
  await field.focus()
  await field.fill(String(value))
}

/** Opens the application signed in as the administrator, runs the journey and closes the context. */
async function asAdministrator(browser: Browser, journey: (page: Page) => Promise<void>) {
  const baseUrl = process.env.PLAYWRIGHT_BASE_URL ?? 'http://127.0.0.1:5173'
  const context = await browser.newContext({
    storageState: process.env.PLAYWRIGHT_ADMIN_STORAGE_STATE,
  })
  try {
    const page = await context.newPage()
    await page.goto(baseUrl)
    await journey(page)
  } finally {
    await context.close()
  }
}

async function leftEdge(locator: Locator) {
  await expect(locator).toBeVisible()
  const box = await locator.boundingBox()
  if (!box) throw new Error('The element has no box.')
  return box.x
}

test.describe('administrator import limits', () => {
  test.skip(
    !process.env.PLAYWRIGHT_ADMIN_STORAGE_STATE,
    'Provide an administrator storage state for the limit-management journey.',
  )

  test('updates shared limits immediately and restores the original value', async ({ browser }) => {
    await asAdministrator(browser, async (page) => {
      await expect(page.locator('a[href]')).toHaveCount(0)
      await page.getByRole('button', { name: 'Import Limits' }).click()
      await expect(page.getByRole('heading', { name: 'Import Limits' })).toBeVisible()
      await expect(page.getByRole('button', { name: 'Back to the Application' })).toBeFocused()
      const accessibility = await new AxeBuilder({ page })
        .withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa'])
        .analyze()
      expect(accessibility.violations).toEqual([])

      const rowLimit = page.getByLabel('Maximum Rows per Import')
      const save = page.getByRole('button', { name: 'Save Limits' })
      await expect(rowLimit).toHaveValue(/^\d{1,3}(,\d{3})*$/)
      const originalLimit = Number((await rowLimit.inputValue()).replaceAll(',', ''))
      // At least four digits, so the saved value must show grouping.
      const changedLimit = originalLimit + 1000

      await enter(rowLimit, changedLimit)
      await expect(rowLimit).toHaveValue(String(changedLimit))
      await save.click()
      // Wait for the save to finish and the form to reset, or the refetch overwrites the next edit.
      await expect(save).toBeDisabled()
      await expect(rowLimit).toHaveValue(grouped(changedLimit))

      // The saved value is what a fresh load shows.
      await page.reload()
      await page.getByRole('button', { name: 'Import Limits' }).click()
      await expect(rowLimit).toHaveValue(grouped(changedLimit))

      await enter(rowLimit, originalLimit)
      await save.click()
      await expect(save).toBeDisabled()
      await expect(rowLimit).toHaveValue(grouped(originalLimit))
      await page.getByRole('button', { name: 'Back to the Application' }).click()
      // 067: the Dashboard has no page heading; returning to it moves focus to nothing on the page.
      await expect(page.getByRole('navigation', { name: 'Dashboard' })).toBeVisible()
      await expect(page.locator('main :focus')).toHaveCount(0)
    })
  })

  test('selects a limit reached by keyboard so typing replaces it, but not one clicked', async ({ browser }) => {
    await asAdministrator(browser, async (page) => {
      await page.getByRole('button', { name: 'Import Limits' }).click()
      const fileSize = page.getByLabel('Maximum File Size (Bytes)')
      const rows = page.getByLabel('Maximum Rows per Import')
      await expect(fileSize).toHaveValue(/^\d{1,3}(,\d{3})+$/)
      await expect(rows).toHaveValue(/^\d{1,3}(,\d{3})+$/)
      const selected = (field: Locator) => field.evaluate((input: HTMLInputElement) =>
        input.value.slice(input.selectionStart ?? 0, input.selectionEnd ?? 0))

      await expect(page.getByRole('button', { name: 'Back to the Application' })).toBeFocused()
      await page.keyboard.press('Tab')
      await expect(fileSize).toBeFocused()
      await expect(fileSize).toHaveValue(/^\d+$/)
      expect(await selected(fileSize)).toBe(await fileSize.inputValue())

      await page.keyboard.press('Tab')
      await expect(rows).toBeFocused()
      await expect(rows).toHaveValue(/^\d+$/)
      expect(await selected(rows)).toBe(await rows.inputValue())
      await page.keyboard.type('7')
      await expect(rows).toHaveValue('7')

      await page.keyboard.press('Shift+Tab')
      await expect(fileSize).toBeFocused()
      await expect(fileSize).toHaveValue(/^\d+$/)
      expect(await selected(fileSize)).toBe(await fileSize.inputValue())

      // A click places the caret instead. Nothing is saved.
      await page.getByRole('heading', { name: 'Import Limits' }).click()
      await expect(fileSize).toHaveValue(/,/)
      await fileSize.click()
      await expect(fileSize).toHaveValue(/^\d+$/)
      expect(await selected(fileSize)).toBe('')
    })
  })

  for (const { name, width } of [{ name: 'desktop', width: 1920 }, { name: 'narrow', width: 375 }]) {
    test(`starts at the same left edge as other screens at ${name} width`, async ({ browser }) => {
      await asAdministrator(browser, async (page) => {
        await page.setViewportSize({ width, height: 900 })
        await openAccounts(page)
        const accountsEdge = await leftEdge(page.getByRole('heading', { name: 'Your Accounts' }))

        await page.getByRole('button', { name: 'Import Limits' }).click()
        const heading = page.getByRole('heading', { name: 'Import Limits' })
        const form = page.locator('main form')
        for (const content of [
          heading,
          page.getByRole('button', { name: 'Back to the Application' }),
          page.getByText('These shared settings take effect immediately for all imports.'),
          form,
        ]) {
          expect(await leftEdge(content)).toBeCloseTo(accountsEdge, 0)
        }

        // The form keeps its width: 36rem where there is room, otherwise the space available.
        const formWidth = (await form.boundingBox())?.width ?? 0
        if (name === 'desktop') {
          expect(formWidth).toBeCloseTo(576, 0)
        } else {
          expect(formWidth).toBeLessThanOrEqual(width - accountsEdge)
        }
        expect(await page.evaluate(
          () => document.documentElement.scrollWidth - document.documentElement.clientWidth,
        )).toBeLessThanOrEqual(0)
      })
    })
  }
})
