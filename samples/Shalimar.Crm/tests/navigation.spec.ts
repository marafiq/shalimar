import { test, expect, navigate } from './fixtures'

for (const [path, heading] of [['/contacts', 'Contacts'], ['/companies', 'Companies'], ['/pipeline', 'Sales pipeline'], ['/tasks', 'Tasks & follow-ups'], ['/reports', 'Reports & insights'], ['/settings', 'Make yourself at home']]) {
  test(`direct navigation renders ${heading}`, async ({ page }) => {
    await navigate(page, path!, heading!)
    await expect(page.getByRole('main')).toBeVisible()
  })
}

test('workspace navigation participates in browser history', async ({ page }) => {
  await navigate(page, '/contacts', 'Contacts')
  await page.getByRole('link', { name: 'Companies', exact: true }).click()
  await expect(page).toHaveURL(/\/companies$/)
  await expect(page.getByRole('heading', { name: 'Companies', exact: true })).toBeVisible()
  await page.getByRole('link', { name: /^Tasks(?: \d+)?$/ }).click()
  await expect(page).toHaveURL(/\/tasks$/)
  await page.goBack()
  await expect(page.getByRole('heading', { name: 'Companies', exact: true })).toBeVisible()
  await page.goForward()
  await expect(page.getByRole('heading', { name: 'Tasks & follow-ups', exact: true })).toBeVisible()
})

test('unknown route offers recovery', async ({ page }) => {
  await page.goto('/this-route-does-not-exist')
  await expect(page.getByText(/not found|couldn.t find|does not exist/i).first()).toBeVisible()
  await expect(page.getByRole('link', { name: /home|dashboard|back/i }).first()).toBeVisible()
})
