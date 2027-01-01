import { test, expect, navigate, save } from './fixtures'

test('invalid contact email is rejected without a mutation request', async ({ page }) => {
  await navigate(page, '/contacts', 'Contacts')
  let writes = 0
  page.on('request', r => { if (r.method() === 'POST') writes++ })
  await page.getByRole('button', { name: 'New contact', exact: true }).click()
  const dialog = page.getByRole('dialog')
  await dialog.getByLabel('Name', { exact: true }).fill('Invalid Email Contact')
  await dialog.getByLabel('Email', { exact: true }).fill('invalid-address')
  await dialog.getByRole('button', { name: 'Save contact', exact: true }).click()
  expect(await dialog.getByLabel('Email', { exact: true }).evaluate(el => (el as HTMLInputElement).validity.valid)).toBe(false)
  await expect(dialog).toBeVisible()
  expect(writes).toBe(0)
  await page.keyboard.press('Escape')
  await expect(page.getByRole('button', { name: 'Invalid Email Contact', exact: true })).toHaveCount(0)
})

test('failed write stays unsaved and editor can recover after explicit retry', async ({ page }) => {
  await navigate(page, '/contacts', 'Contacts')
  let attempts = 0
  await page.route('**/demo/contacts', async route => { attempts++; await route.abort('connectionfailed') })
  await page.getByRole('button', { name: 'New contact', exact: true }).click()
  const dialog = page.getByRole('dialog')
  await dialog.getByLabel('Name', { exact: true }).fill('Recoverable Contact')
  await dialog.getByLabel('Email', { exact: true }).fill('recoverable@example.test')
  await dialog.getByRole('button', { name: 'Save contact', exact: true }).click()
  await expect(dialog.getByRole('alert')).toContainText(/not.*saved|not.*confirmed|unable to save/i)
  await expect(dialog).toBeVisible()
  expect(attempts).toBe(1)
  await expect(page.locator('tbody').getByText('Recoverable Contact', { exact: true })).toHaveCount(0)
  await page.unroute('**/demo/contacts')
  await save(page, dialog, 'contacts')
  await expect(page.getByRole('button', { name: 'Recoverable Contact', exact: true })).toBeVisible()
})

test('real server validation rejects invalid phone, keeps draft and allows correction', async ({ page }) => {
  await navigate(page, '/contacts', 'Contacts')
  await page.getByRole('button', { name: 'New contact', exact: true }).click()
  const dialog = page.getByRole('dialog')
  await dialog.getByLabel('Name', { exact: true }).fill('Validated Contact')
  await dialog.getByLabel('Email', { exact: true }).fill('validated@example.test')
  await dialog.getByLabel('Phone', { exact: true }).fill('INVALID PHONE')
  const pending = page.waitForResponse(r => r.request().method() === 'POST' && new URL(r.url()).pathname.endsWith('/demo/contacts'))
  await dialog.getByRole('button', { name: 'Save contact', exact: true }).click()
  const response = await pending
  expect((await response.json()).kind).toBe('validation')
  await expect(dialog.getByRole('alert')).toContainText('Use digits and standard phone punctuation')
  await expect(dialog.getByLabel('Name', { exact: true })).toHaveValue('Validated Contact')
  await expect(page.locator('tbody').getByText('Validated Contact', { exact: true })).toHaveCount(0)
  await dialog.getByLabel('Phone', { exact: true }).fill('+1 (555) 123-4567')
  await save(page, dialog, 'contacts')
  await expect(page.getByRole('button', { name: 'Validated Contact', exact: true })).toBeVisible()
})
