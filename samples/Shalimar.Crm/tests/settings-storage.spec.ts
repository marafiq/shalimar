import { test, expect, navigate, save } from './fixtures'

const dataKey = 'shalimar-crm-data-v2'

test('preferences persist, discard is honest, and reset restores records but preserves preferences', async ({ page }) => {
  await navigate(page, '/contacts', 'Contacts')
  await page.getByRole('button', { name: 'New contact', exact: true }).click()
  const dialog = page.getByRole('dialog')
  await dialog.getByLabel('Name', { exact: true }).fill('Reset Workflow Contact')
  await dialog.getByLabel('Email', { exact: true }).fill('reset@example.test')
  await save(page, dialog, 'contacts')
  await navigate(page, '/settings', 'Make yourself at home')
  await page.getByLabel('Workspace name', { exact: true }).fill('Workflow Studio')
  await page.getByLabel('Display name', { exact: true }).fill('Workflow Reviewer')
  await page.getByLabel('Profile email').fill('reviewer@example.test')
  await page.getByLabel(/Compact contact rows/).check()
  await page.getByLabel(/Start the week on/).selectOption('Sunday')
  await page.getByRole('button', { name: 'Save preferences', exact: true }).click()
  await expect(page.getByRole('button', { name: 'Save preferences', exact: true })).toBeDisabled()
  await page.reload()
  await expect(page.getByLabel('Workspace name', { exact: true })).toHaveValue('Workflow Studio')
  await expect(page.getByLabel('Display name', { exact: true })).toHaveValue('Workflow Reviewer')
  await expect(page.getByLabel(/Compact contact rows/)).toBeChecked()
  await expect(page.getByLabel(/Start the week on/)).toHaveValue('Sunday')
  await page.getByLabel('Workspace name', { exact: true }).fill('Unsaved change')
  await page.getByRole('button', { name: 'Discard changes', exact: true }).click()
  await expect(page.getByLabel('Workspace name', { exact: true })).toHaveValue('Workflow Studio')
  await page.getByRole('button', { name: 'Reset demo data', exact: true }).click()
  await page.getByRole('button', { name: 'Keep my changes', exact: true }).click()
  await page.goto('/contacts')
  await expect(page.getByRole('button', { name: 'Reset Workflow Contact', exact: true })).toBeVisible()
  await page.goto('/settings')
  await page.getByRole('button', { name: 'Reset demo data', exact: true }).click()
  await page.getByRole('button', { name: 'Confirm reset', exact: true }).click()
  await page.goto('/contacts')
  await page.reload()
  await expect(page.getByRole('button', { name: 'Reset Workflow Contact', exact: true })).toHaveCount(0)
  await expect(page.getByRole('button', { name: 'Maya Chen', exact: true })).toBeVisible()
  await page.goto('/settings')
  await expect(page.getByLabel('Workspace name', { exact: true })).toHaveValue('Workflow Studio')
})

for (const corruption of ['malformed JSON', 'unknown contact enum', 'broken relationship']) {
  test(`saved ${corruption} falls back safely to seed`, async ({ page }) => {
    await navigate(page, '/settings', 'Make yourself at home')
    await page.getByRole('button', { name: 'Reset demo data', exact: true }).click()
    await page.getByRole('button', { name: 'Confirm reset', exact: true }).click()
    await page.evaluate(({ dataKey, corruption }) => {
      if (corruption === 'malformed JSON') localStorage.setItem(dataKey, '{ invalid json')
      else {
        const data = JSON.parse(localStorage.getItem(dataKey)!)
        if (corruption === 'unknown contact enum') data.contacts[0].status = 'InvalidStatus'
        else data.contacts[0].companyId = '99999999-9999-9999-9999-999999999999'
        localStorage.setItem(dataKey, JSON.stringify(data))
      }
    }, { dataKey, corruption })
    await page.goto('/contacts')
    await expect(page.getByRole('status').filter({ hasText: 'Saved demo data could not be read.' })).toContainText('Showing the original sample data')
    await expect(page.getByRole('button', { name: 'Maya Chen', exact: true })).toBeVisible()
    await expect(page.getByText('InvalidStatus', { exact: true })).toHaveCount(0)
    await page.getByRole('button', { name: 'New contact', exact: true }).click()
    await expect(page.getByRole('dialog').getByRole('combobox', { name: 'Status', exact: true })).toHaveValue('Lead')
    await page.keyboard.press('Escape')
  })
}

test('CRM changes in another tab preserve unsaved settings while preference changes still sync', async ({ page, context }) => {
  await navigate(page, '/settings', 'Make yourself at home')
  const workspace = page.getByLabel('Workspace name', { exact: true })
  await workspace.fill('Persisted cross-tab workspace')
  await page.getByRole('button', { name: 'Save preferences', exact: true }).click()
  await expect(page.getByRole('button', { name: 'Save preferences', exact: true })).toBeDisabled()

  const other = await context.newPage()
  const otherErrors: string[] = []
  other.on('pageerror', error => otherErrors.push(error.message))
  try {
    await navigate(other, '/contacts', 'Contacts')
    await workspace.fill('Unsaved workspace draft')
    await other.getByRole('button', { name: 'New contact', exact: true }).click()
    const editor = other.getByRole('dialog')
    await editor.getByLabel('Name', { exact: true }).fill('Cross-tab Contact')
    await editor.getByLabel('Email', { exact: true }).fill('cross-tab@example.test')
    await save(other, editor, 'contacts')

    // The changed count proves tab A processed the other tab's real CRM storage write.
    await expect(page.getByText('21 contacts · 8 companies', { exact: true })).toBeVisible()
    await expect(workspace).toHaveValue('Unsaved workspace draft')
    await expect(page.getByRole('button', { name: 'Save preferences', exact: true })).toBeEnabled()

    // Genuine preference writes must still synchronize between tabs.
    await navigate(other, '/settings', 'Make yourself at home')
    await expect(other.getByLabel('Workspace name', { exact: true })).toHaveValue('Persisted cross-tab workspace')
    await other.getByLabel('Workspace name', { exact: true }).fill('Shared updated workspace')
    await other.getByRole('button', { name: 'Save preferences', exact: true }).click()
    await expect(workspace).toHaveValue('Shared updated workspace')
    await expect(page.getByRole('button', { name: 'Save preferences', exact: true })).toBeDisabled()

    // A browser-wide storage clear uses key === null and must restore preference defaults.
    await other.evaluate(() => localStorage.clear())
    await expect(workspace).toHaveValue('Acme Studio')
    expect(otherErrors, 'Unhandled errors in the second tab').toEqual([])
  } finally {
    await other.close()
  }
})
