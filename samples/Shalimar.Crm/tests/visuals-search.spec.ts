import { mkdir } from 'node:fs/promises'
import { test, expect, navigate, noBodyOverflow } from './fixtures'

test('global search opens a linked record and returns to a usable workspace', async ({ page }) => {
  await navigate(page, '/contacts', 'Contacts')
  await page.getByRole('button', { name: 'Search workspace', exact: true }).click()
  const dialog = page.getByRole('dialog')
  await dialog.getByLabel('Global search', { exact: true }).fill('Maya Chen')
  await dialog.getByRole('button', { name: /Maya Chen/ }).click()
  await expect(dialog).toContainText('Contact details')
  await expect(dialog).toContainText('Northstar Labs')
  await dialog.getByRole('button', { name: 'Close', exact: true }).click()
  await page.getByRole('button', { name: 'New contact', exact: true }).click()
  await expect(dialog.getByLabel('Name', { exact: true })).toBeEditable()
  await page.keyboard.press('Escape')
})

test('production visual review artifacts', async ({ page }, testInfo) => {
  const assetFailures: string[] = []
  page.on('response', response => { if (new URL(response.url()).pathname.includes('/assets/') && response.status() >= 400) assetFailures.push(`${response.status()} ${response.url()}`) })
  const directory = process.env.CRM_SCREENSHOT_DIR ?? testInfo.outputPath('screenshots')
  await mkdir(directory, { recursive: true })
  for (const [name, path] of [['dashboard', '/'], ['contacts', '/contacts'], ['pipeline', '/pipeline'], ['reports', '/reports'], ['settings', '/settings']]) {
    await page.goto(path!)
    await expect(page.getByRole('main')).toBeVisible()
    await expect(page.getByRole('heading', { level: 1 })).toBeVisible()
    await expect(page.getByRole('button', { name: 'Open navigation', exact: true })).toBeHidden()
    await page.evaluate(() => document.fonts.ready)
    await page.screenshot({ path: `${directory}/desktop-${name}.png`, fullPage: true })
  }
  await page.setViewportSize({ width: 390, height: 844 })
  await page.goto('/')
  await expect(page.getByRole('main')).toBeVisible()
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible()
  await noBodyOverflow(page)
  await page.screenshot({ path: `${directory}/mobile-dashboard.png`, fullPage: true })
  await page.getByRole('button', { name: 'Open navigation', exact: true }).click()
  await expect(page.getByRole('dialog', { name: 'Main navigation' })).toBeVisible()
  await page.screenshot({ path: `${directory}/mobile-navigation.png` })
  await page.keyboard.press('Escape')
  await page.goto('/contacts')
  await page.getByRole('button', { name: 'New contact', exact: true }).click()
  await expect(page.getByRole('dialog')).toBeVisible()
  await page.screenshot({ path: `${directory}/mobile-editor.png` })
  expect(assetFailures, 'Production CSS, scripts and font assets must load').toEqual([])
})
