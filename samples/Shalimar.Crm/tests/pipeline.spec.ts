import { test, expect, navigate } from './fixtures'

test('a deal stage changes accessibly, filters reflect it and reload preserves it', async ({ page }) => {
  await navigate(page, '/pipeline', 'Sales pipeline')
  const name = 'Northstar team expansion'
  await page.getByLabel('Search deals', { exact: true }).fill(name)
  const stage = page.getByLabel(`Stage for ${name}`, { exact: true })
  await expect(stage).toHaveValue('Negotiation')
  const saved = page.waitForResponse(r => r.request().method() === 'POST' && new URL(r.url()).pathname.endsWith('/demo/deals'))
  await stage.selectOption('Won')
  expect((await saved).status()).toBe(200)
  await expect(stage).toHaveCount(0) // Active pipeline no longer includes won deals.
  await page.getByRole('combobox', { name: 'Deal stage filter', exact: true }).selectOption('Won')
  await expect(stage).toHaveValue('Won')
  await page.getByRole('button', { name: 'Pipeline list view', exact: true }).click()
  await expect(page.getByRole('row').filter({ hasText: name })).toBeVisible()
  await page.reload()
  await page.getByRole('combobox', { name: 'Deal stage filter', exact: true }).selectOption('Won')
  await page.getByLabel('Search deals', { exact: true }).fill(name)
  await expect(page.getByLabel(`Stage for ${name}`, { exact: true })).toHaveValue('Won')
})

test('linked company and contact deletion are guarded', async ({ page }) => {
  await navigate(page, '/contacts', 'Contacts')
  await page.getByRole('button', { name: 'Delete Maya Chen', exact: true }).click()
  await expect(page.getByRole('status')).toContainText(/linked deals or tasks/i)
  await expect(page.getByRole('row').filter({ hasText: 'Maya Chen' })).toBeVisible()
  await page.goto('/companies')
  await page.getByRole('button', { name: 'Delete Northstar Labs', exact: true }).click()
  await expect(page.getByRole('status')).toContainText(/linked contacts or deals/i)
  await expect(page.getByRole('button', { name: 'Northstar Labs', exact: true })).toBeVisible()
})
