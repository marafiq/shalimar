import { test as base, expect, type Page, type Locator } from '@playwright/test'

export const test = base.extend({
  page: async ({ page }, use) => {
    const errors: string[] = []
    page.on('pageerror', error => errors.push(error.message))
    await use(page)
    expect(errors, 'Unhandled browser errors').toEqual([])
  },
})
export { expect }
export async function navigate(page: Page, path: string, heading: string) {
  await page.goto(path)
  await expect(page.getByRole('heading', { name: heading, exact: true })).toBeVisible()
}
export async function save(page: Page, dialog: Locator, entity: 'contacts' | 'companies' | 'deals' | 'tasks') {
  const response = page.waitForResponse(response => response.request().method() === 'POST' && new URL(response.url()).pathname.endsWith('/demo/' + entity))
  await dialog.getByRole('button', { name: /^Save/ }).click()
  const result = await response
  expect(result.status()).toBe(200)
  expect(result.headers()['content-type']).toContain('application/vnd.shalimar.mutation.v1+json')
  expect((await result.json()).kind).toBe('success')
  await expect(dialog).not.toBeVisible()
}
export async function noBodyOverflow(page: Page) {
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth + 1), 'Page body must fit viewport').toBe(true)
}
