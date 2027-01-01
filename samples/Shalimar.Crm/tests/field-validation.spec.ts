import { mkdir } from 'node:fs/promises'
import type { Locator, Page } from '@playwright/test'
import { test, expect, navigate, save, noBodyOverflow } from './fixtures'

async function inlineError(field: Locator) {
  await expect(field).toHaveAttribute('aria-invalid', 'true')
  const ids = (await field.getAttribute('aria-describedby'))?.split(/\s+/).filter(Boolean) ?? []
  expect(ids.length, 'Invalid control references persistent error text').toBeGreaterThan(0)
  for (const id of ids) {
    const error = field.page().locator(`[id=${JSON.stringify(id)}]`)
    await expect(error).toBeVisible()
    await expect(error).not.toHaveText('')
    const controlBox = await field.boundingBox(), errorBox = await error.boundingBox()
    expect(errorBox!.y, 'Error is below its control').toBeGreaterThanOrEqual(controlBox!.y + controlBox!.height - 1)
  }
}
async function submitValidation(page: Page, dialog: Locator, entity: string) {
  expect(await dialog.locator('form').evaluate(form => (form as HTMLFormElement).noValidate)).toBe(true)
  const pending = page.waitForResponse(r => r.request().method() === 'POST' && new URL(r.url()).pathname.endsWith('/demo/' + entity))
  await dialog.getByRole('button', { name: /^Save/ }).click()
  const response = await pending
  expect(response.status()).toBe(422)
  expect((await response.json()).kind).toBe('validation')
  const fields = dialog.locator('[aria-invalid="true"]')
  await expect(fields.first()).toBeVisible()
  expect(await fields.count()).toBeGreaterThan(0)
  for (const field of await fields.all()) await inlineError(field)
}

test('New Deal blank name shows persistent associated inline error and corrects through real save', async ({ page }) => {
  await navigate(page, '/pipeline', 'Sales pipeline')
  await page.getByRole('button', { name: 'New deal', exact: true }).click()
  const dialog = page.getByRole('dialog'), name = dialog.getByLabel('Name', { exact: true })
  await dialog.getByLabel('Notes', { exact: true }).fill('Keep this draft through validation.')
  expect.soft(await dialog.locator('form').evaluate(form => (form as HTMLFormElement).noValidate)).toBe(true)
  const replies: number[] = []
  page.on('response', response => { if (response.request().method() === 'POST' && new URL(response.url()).pathname.endsWith('/demo/deals')) replies.push(response.status()) })
  await dialog.getByRole('button', { name: 'Save deal', exact: true }).click()
  await inlineError(name)
  await expect(name).toBeFocused()
  await expect.poll(() => replies).toEqual([422])
  await dialog.getByLabel('Notes', { exact: true }).focus()
  await inlineError(name)
  await expect(dialog.getByLabel('Notes', { exact: true })).toHaveValue('Keep this draft through validation.')
  if (process.env.CRM_SCREENSHOT_DIR) {
    await mkdir(process.env.CRM_SCREENSHOT_DIR, { recursive: true })
    await page.screenshot({ path: `${process.env.CRM_SCREENSHOT_DIR}/desktop-inline-deal.png` })
  }
  await name.fill('Validated opportunity')
  await save(page, dialog, 'deals')
  expect(replies).toEqual([422, 200])
  await expect(page.getByRole('button', { name: 'Validated opportunity', exact: true })).toBeVisible()
})

for (const entity of ['contact', 'company', 'task'] as const) {
  test(`${entity} required field has inline feedback, focus and corrected real save`, async ({ page }) => {
    const route = entity === 'company' ? 'companies' : entity + 's'
    await navigate(page, '/' + route, entity === 'company' ? 'Companies' : entity === 'contact' ? 'Contacts' : 'Tasks & follow-ups')
    await page.getByRole('button', { name: `New ${entity}`, exact: true }).click()
    const dialog = page.getByRole('dialog')
    if (entity === 'contact') await dialog.getByLabel('Email', { exact: true }).fill('required@example.test')
    if (entity === 'company') for (const [label, value] of Object.entries({ Industry: 'Software', Location: 'Austin', Website: 'https://example.test' })) await dialog.getByLabel(label, { exact: true }).fill(value)
    const field = dialog.getByLabel(entity === 'task' ? 'Title' : 'Name', { exact: true })
    await submitValidation(page, dialog, route)
    await inlineError(field)
    await expect(field).toBeFocused()
    await field.fill(`Required ${entity} corrected`)
    await save(page, dialog, route as 'contacts' | 'companies' | 'tasks')
  })
}

test('correcting one contact error retains other field errors and draft values', async ({ page }) => {
  await navigate(page, '/contacts', 'Contacts')
  await page.getByRole('button', { name: 'New contact', exact: true }).click()
  const dialog = page.getByRole('dialog'), name = dialog.getByLabel('Name', { exact: true }), email = dialog.getByLabel('Email', { exact: true }), phone = dialog.getByLabel('Phone', { exact: true })
  await email.fill('bad-email')
  await phone.fill('INVALID PHONE')
  await submitValidation(page, dialog, 'contacts')
  for (const field of [name, email, phone]) await inlineError(field)
  await expect(name).toBeFocused()
  await name.fill('Multi error contact')
  await submitValidation(page, dialog, 'contacts')
  await expect(name).not.toHaveAttribute('aria-invalid', 'true')
  for (const field of [email, phone]) await inlineError(field)
  await expect(email).toBeFocused()
  await expect(name).toHaveValue('Multi error contact')
  await expect(phone).toHaveValue('INVALID PHONE')
  await email.fill('multi@example.test')
  await phone.fill('+1 555 123 4567')
  await save(page, dialog, 'contacts')
})

for (const entity of ['deal', 'company'] as const) {
  test(`${entity} blank numeric draft stays blank and zero remains valid`, async ({ page }) => {
    await navigate(page, entity === 'deal' ? '/pipeline' : '/companies', entity === 'deal' ? 'Sales pipeline' : 'Companies')
    await page.getByRole('button', { name: `New ${entity}`, exact: true }).click()
    const dialog = page.getByRole('dialog')
    await dialog.getByLabel('Name', { exact: true }).fill(`Zero ${entity}`)
    if (entity === 'company') for (const [label, value] of Object.entries({ Industry: 'Software', Location: 'Austin', Website: 'https://example.test' })) await dialog.getByLabel(label, { exact: true }).fill(value)
    const number = dialog.getByLabel(entity === 'deal' ? 'Value (USD)' : 'Employees', { exact: true })
    let writes = 0
    page.on('request', request => { if (request.method() === 'POST') writes++ })
    await number.fill('')
    await dialog.getByRole('button', { name: /^Save/ }).click()
    await inlineError(number)
    await expect(number).toHaveValue('')
    await expect(number).toBeFocused()
    expect(writes).toBe(0)
    await number.fill('0')
    await save(page, dialog, entity === 'deal' ? 'deals' : 'companies')
    expect(writes).toBe(1)
  })
}

test('Deal optional company saves null through the real typed endpoint', async ({ page }) => {
  await navigate(page, '/pipeline', 'Sales pipeline')
  await page.getByRole('button', { name: 'New deal', exact: true }).click()
  const dialog = page.getByRole('dialog')
  await dialog.getByLabel('Name', { exact: true }).fill('Unattached opportunity')
  const company = dialog.getByRole('combobox', { name: 'Company (optional)', exact: true })
  expect(await company.evaluate(element => (element as HTMLSelectElement).required)).toBe(false)
  await company.selectOption('')
  const response = page.waitForResponse(r => r.request().method() === 'POST' && new URL(r.url()).pathname.endsWith('/demo/deals'))
  await save(page, dialog, 'deals')
  expect((await (await response).json()).data.companyId).toBeNull()
})

test('invalid edited deal preserves persisted original and retains the invalid draft', async ({ page }) => {
  await navigate(page, '/pipeline', 'Sales pipeline')
  await page.getByRole('button', { name: 'Meridian accessibility audit', exact: true }).click()
  const dialog = page.getByRole('dialog'), name = dialog.getByLabel('Name', { exact: true })
  await name.fill('')
  await submitValidation(page, dialog, 'deals')
  await expect(name).toHaveValue('')
  await expect(name).toBeFocused()
  await dialog.getByRole('button', { name: 'Cancel', exact: true }).click()
  await page.reload()
  await page.getByRole('button', { name: 'Meridian accessibility audit', exact: true }).click()
  await expect(dialog.getByLabel('Name', { exact: true })).toHaveValue('Meridian accessibility audit')
})

test('320px Deal inline error remains visible and associated after scrolling', async ({ page }, testInfo) => {
  await page.setViewportSize({ width: 320, height: 844 })
  await navigate(page, '/pipeline', 'Sales pipeline')
  await page.getByRole('button', { name: 'New deal', exact: true }).click()
  const dialog = page.getByRole('dialog'), name = dialog.getByLabel('Name', { exact: true })
  await submitValidation(page, dialog, 'deals')
  await expect(name).toBeFocused()
  await name.scrollIntoViewIfNeeded()
  await inlineError(name)
  await noBodyOverflow(page)
  const directory = process.env.CRM_SCREENSHOT_DIR ?? testInfo.outputPath('screenshots')
  await mkdir(directory, { recursive: true })
  await page.screenshot({ path: `${directory}/mobile-inline-deal.png` })
})

test('empty Deal close date returns a scalar field error with focus and correction', async ({ page }) => {
  await navigate(page, '/pipeline', 'Sales pipeline')
  await page.getByRole('button', { name: 'New deal', exact: true }).click()
  const dialog = page.getByRole('dialog'), date = dialog.getByLabel('Close date', { exact: true })
  const originalDate = await date.inputValue()
  await dialog.getByLabel('Name', { exact: true }).fill('Date correction opportunity')
  await date.fill('')
  await submitValidation(page, dialog, 'deals')
  await inlineError(date)
  await expect(date).toBeFocused()
  await expect(date).toHaveValue('')
  await expect(dialog.getByLabel('Name', { exact: true })).toHaveValue('Date correction opportunity')
  await date.fill(originalDate)
  await save(page, dialog, 'deals')
})

for (const [label, invalid, correction] of [
  ['Probability (%)', '101', '100'],
  ['Value (USD)', '1.001', '1.00'],
] as const) {
  test(`Deal ${label} delegates range or precision failure to server inline validation`, async ({ page }) => {
    await navigate(page, '/pipeline', 'Sales pipeline')
    await page.getByRole('button', { name: 'New deal', exact: true }).click()
    const dialog = page.getByRole('dialog'), field = dialog.getByLabel(label, { exact: true })
    await dialog.getByLabel('Name', { exact: true }).fill('Numeric boundary opportunity')
    await field.fill(invalid)
    await submitValidation(page, dialog, 'deals')
    await inlineError(field)
    await expect(field).toBeFocused()
    await expect(field).toHaveValue(invalid)
    await field.fill(correction)
    await save(page, dialog, 'deals')
  })
}
