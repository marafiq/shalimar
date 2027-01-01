import { test, expect, navigate, noBodyOverflow } from './fixtures'

test('contact editor keeps keyboard focus out of background controls, closes with Escape and restores opener', async ({ page }) => {
  await navigate(page, '/contacts', 'Contacts')
  const opener = page.getByRole('button', { name: 'New contact', exact: true })
  await opener.focus()
  await page.keyboard.press('Enter')
  const dialog = page.getByRole('dialog')
  await expect(dialog).toBeVisible()
  expect(await dialog.evaluate(el => el.contains(document.activeElement) || document.activeElement === document.body)).toBe(true)
  for (let index = 0; index < 25; index++) {
    await page.keyboard.press('Tab')
    expect(await dialog.evaluate(el => el.contains(document.activeElement) || document.activeElement === document.body), `Tab ${index} escaped editor`).toBe(true)
  }
  for (let index = 0; index < 25; index++) {
    await page.keyboard.press('Shift+Tab')
    expect(await dialog.evaluate(el => el.contains(document.activeElement) || document.activeElement === document.body), `Reverse Tab ${index} escaped editor`).toBe(true)
  }
  await page.keyboard.press('Escape')
  await expect(dialog).not.toBeVisible()
  await expect(opener).toBeFocused()
})

for (const width of [320, 390]) {
  test(`workspace pages fit a ${width}px mobile viewport`, async ({ page }) => {
    await page.setViewportSize({ width, height: 844 })
    for (const path of ['/', '/contacts', '/companies', '/pipeline', '/tasks', '/reports', '/settings']) {
      await page.goto(path)
      await expect(page.getByRole('main')).toBeVisible()
      await expect(page.getByRole('heading', { level: 1 })).toBeVisible()
      await noBodyOverflow(page)
    }
    await page.goto('/contacts')
    await page.getByRole('button', { name: 'New contact', exact: true }).click()
    const dialog = page.getByRole('dialog')
    await expect(dialog).toBeVisible()
    const save = dialog.getByRole('button', { name: /^Save/ })
    await save.scrollIntoViewIfNeeded()
    await expect(save).toBeInViewport()
    await noBodyOverflow(page)
    await page.keyboard.press('Escape')
  })
}

test('mobile drawer is keyboard dismissible and closes after navigation', async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 })
  await navigate(page, '/contacts', 'Contacts')
  const opener = page.getByRole('button', { name: 'Open navigation', exact: true })
  await opener.focus()
  await page.keyboard.press('Enter')
  const drawer = page.getByRole('dialog', { name: 'Main navigation', exact: true })
  await expect(drawer).toBeVisible()
  for (let i = 0; i < 15; i++) {
    await page.keyboard.press('Tab')
    expect(await drawer.evaluate(el => el.contains(document.activeElement) || document.activeElement === document.body)).toBe(true)
  }
  await page.keyboard.press('Escape')
  await expect(drawer).not.toBeVisible()
  await expect(opener).toBeFocused()
  await opener.click()
  await drawer.getByRole('link', { name: 'Companies', exact: true }).click()
  await expect(page).toHaveURL(/\/companies$/)
  await expect(drawer).not.toBeVisible()
  await expect(page.getByRole('heading', { name: 'Companies', exact: true })).toBeVisible()
  await noBodyOverflow(page)
  await page.goBack()
  await expect(page.getByRole('heading', { name: 'Contacts', exact: true })).toBeVisible()
})
