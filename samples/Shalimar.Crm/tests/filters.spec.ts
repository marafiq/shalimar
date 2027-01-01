import { test, expect, navigate } from './fixtures'

test('contact search, status and owner filters compose and reset', async ({ page }) => {
  await navigate(page, '/contacts', 'Contacts')
  await page.getByRole('combobox', { name: 'Contact status', exact: true }).selectOption({ label: 'Qualified' })
  await page.getByRole('combobox', { name: 'Contact owner', exact: true }).selectOption({ label: 'Alex Morgan' })
  await expect(page.getByRole('row').filter({ hasText: 'Elliot Brooks' })).toBeVisible()
  await expect(page.getByRole('row').filter({ hasText: 'Maya Chen' })).toHaveCount(0)
  await page.getByLabel('Search contacts', { exact: true }).fill('no matching person xyz')
  await expect(page.getByRole('row').filter({ hasText: 'Elliot Brooks' })).toHaveCount(0)
  await expect(page.getByText(/no contacts|no results|nothing found/i).first()).toBeVisible()
  await page.getByLabel('Search contacts', { exact: true }).fill('')
  await page.getByRole('combobox', { name: 'Contact status', exact: true }).selectOption('')
  await page.getByRole('combobox', { name: 'Contact owner', exact: true }).selectOption('')
  await expect(page.getByRole('row').filter({ hasText: 'Maya Chen' })).toBeVisible()
})

test('contact name sort reverses the displayed order', async ({ page }) => {
  await navigate(page, '/contacts', 'Contacts')
  const names = page.locator('tbody tr td:first-child button')
  const initial = await names.allTextContents()
  expect(initial.length).toBeGreaterThan(5)
  await page.getByRole('button', { name: 'Name', exact: true }).click()
  await expect(page.getByRole('columnheader').filter({ has: page.getByRole('button', { name: 'Name', exact: true }) })).toHaveAttribute('aria-sort', 'descending')
  await expect(names.first()).toHaveText(initial.at(-1)!)
  await page.getByRole('button', { name: 'Name', exact: true }).click()
  await expect(names.first()).toHaveText(initial[0]!)
})

test('contacts export contains the filtered rows and declared columns', async ({ page }) => {
  const { readFile } = await import('node:fs/promises')
  await navigate(page, '/contacts', 'Contacts')
  await page.getByLabel('Search contacts', { exact: true }).fill('Elliot Brooks')
  await expect(page.getByRole('row').filter({ hasText: 'Elliot Brooks' })).toBeVisible()
  const pending = page.waitForEvent('download')
  await page.getByRole('button', { name: 'Export contacts', exact: true }).click()
  const download = await pending
  expect(download.suggestedFilename()).toBe('shalimar-contacts.csv')
  const csv = await readFile((await download.path())!, 'utf8')
  expect(csv).toContain('Elliot Brooks')
  expect(csv).not.toContain('Maya Chen')
  expect(csv.split(/\r?\n/)[0]).toMatch(/Name.*Email.*Phone.*Role.*Company.*Status.*Owner/)
})
