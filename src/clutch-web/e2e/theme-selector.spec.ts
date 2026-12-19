import AxeBuilder from '@axe-core/playwright'
import { test, expect } from './fixtures.js'

test.describe('theme selector', () => {
  test.skip(
    !process.env.PLAYWRIGHT_STORAGE_STATE,
    'Provide an authenticated browser state for the theme preference journey.',
  )

  test('restores the saved mode after reload and in another authenticated client', async ({
    browser,
    authenticatedPage,
  }) => {
    const storageState = await authenticatedPage.context().storageState()
    const selector = authenticatedPage.getByRole('combobox', { name: 'Theme' })
    await authenticatedPage.goto('/')
    await expect(selector).toBeVisible()
    const originalMode = await selector.inputValue()
    const selectedMode = originalMode === 'Dark' ? 'Light' : 'Dark'
    let otherContext: Awaited<ReturnType<typeof browser.newContext>> | undefined

    try {
      const saveResponse = authenticatedPage.waitForResponse((response) =>
        response.url().endsWith('/api/preferences/theme')
        && response.request().method() === 'PUT')
      await selector.selectOption(selectedMode)
      await expect(selector).toHaveValue(selectedMode)
      expect((await saveResponse).ok()).toBeTruthy()
      await expect.poll(() => authenticatedPage.locator('html').evaluate((element) =>
        element.classList.contains('dark'))).toBe(selectedMode === 'Dark')

      const desktopAccessibility = await new AxeBuilder({ page: authenticatedPage })
        .withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa'])
        .analyze()
      expect(desktopAccessibility.violations).toEqual([])

      await authenticatedPage.reload()
      await expect(authenticatedPage.getByRole('combobox', { name: 'Theme' }))
        .toHaveValue(selectedMode)

      otherContext = await browser.newContext({
        storageState,
        viewport: { width: 320, height: 812 },
      })
      const otherPage = await otherContext.newPage()
      await otherPage.goto('/')
      const otherSelector = otherPage.getByRole('combobox', { name: 'Theme' })
      await expect(otherSelector).toHaveValue(selectedMode)
      await expect.poll(() => otherPage.locator('html').evaluate((element) =>
        element.scrollWidth <= element.clientWidth))
        .toBe(true)
      const narrowMode = selectedMode === 'Dark' ? 'Light' : 'Dark'
      const narrowSaveResponse = otherPage.waitForResponse((response) =>
        response.url().endsWith('/api/preferences/theme')
        && response.request().method() === 'PUT')
      await otherSelector.selectOption(narrowMode)
      await expect(otherSelector).toHaveValue(narrowMode)
      expect((await narrowSaveResponse).ok()).toBeTruthy()

      const accessibility = await new AxeBuilder({ page: otherPage })
        .withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa'])
        .analyze()
      expect(accessibility.violations).toEqual([])
      await otherContext.close()
      otherContext = undefined
    } finally {
      await otherContext?.close()
      if (await selector.isVisible()) {
        await selector.selectOption(originalMode)
      }
    }
  })

  test('keeps a local selection and displays an error when saving fails', async ({
    authenticatedPage,
  }) => {
    await authenticatedPage.goto('/')
    const selector = authenticatedPage.getByRole('combobox', { name: 'Theme' })
    await expect(selector).toBeVisible()
    const originalMode = await selector.inputValue()
    const selectedMode = originalMode === 'Dark' ? 'Light' : 'Dark'
    await authenticatedPage.route('**/api/preferences/theme', async (route) => {
      if (route.request().method() === 'PUT') {
        await route.fulfill({
          status: 503,
          contentType: 'application/problem+json',
          body: JSON.stringify({
            status: 503,
            title: 'Preference service unavailable.',
          }),
        })
        return
      }

      await route.continue()
    })

    await selector.selectOption(selectedMode)
    await expect(selector).toHaveValue(selectedMode)
    await expect(authenticatedPage.getByRole('alert'))
      .toContainText('Your selection remains active for this visit.')
    await expect.poll(() => authenticatedPage.locator('html').evaluate((element) =>
      element.classList.contains('dark'))).toBe(selectedMode === 'Dark')
  })

  test('recolours every element at once when the theme changes under reduced motion', async ({
    authenticatedPage,
  }) => {
    await authenticatedPage.goto('/')
    await expect(authenticatedPage.getByTestId('balance-assets')).toBeVisible()

    // Read in the same task as the switch, so a transition on any property is still at its old value.
    const stale = await authenticatedPage.evaluate(async () => {
      const elements = [...document.querySelectorAll('body *')]
      const colors = () => elements.map((element) => getComputedStyle(element).color)
      colors()
      document.documentElement.classList.toggle('dark')
      const atSwitch = colors()
      await new Promise((resolve) => setTimeout(resolve, 500))
      const settled = colors()
      document.documentElement.classList.toggle('dark')
      return atSwitch.filter((color, index) => color !== settled[index]).length
    })

    expect(stale).toBe(0)
  })

  test('follows the operating system in System mode across supported viewports', async ({
    authenticatedPage,
  }) => {
    await authenticatedPage.goto('/')
    const selector = authenticatedPage.getByRole('combobox', { name: 'Theme' })
    await expect(selector).toBeVisible()
    const originalMode = await selector.inputValue()
    try {
      const saveResponse = authenticatedPage.waitForResponse((response) =>
        response.url().endsWith('/api/preferences/theme')
        && response.request().method() === 'PUT')
      await selector.selectOption('System')
      await expect(selector).toHaveValue('System')
      expect((await saveResponse).ok()).toBeTruthy()

      for (const viewport of [{ width: 320, height: 812 }, { width: 1280, height: 720 }]) {
        await authenticatedPage.setViewportSize(viewport)
        for (const colorScheme of ['light', 'dark'] as const) {
          await authenticatedPage.emulateMedia({ colorScheme })
          await expect.poll(() => authenticatedPage.locator('html').evaluate((element) =>
            element.classList.contains('dark'))).toBe(colorScheme === 'dark')
          await expect.poll(() => authenticatedPage.locator('html').evaluate((element) =>
            element.ownerDocument.documentElement.scrollWidth
            <= element.ownerDocument.documentElement.clientWidth))
            .toBe(true)
          const accessibility = await new AxeBuilder({ page: authenticatedPage })
            .withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa'])
            .analyze()
          expect(accessibility.violations).toEqual([])
        }
      }
    } finally {
      await selector.selectOption(originalMode)
    }
  })
})
