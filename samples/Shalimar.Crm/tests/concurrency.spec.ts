import { test, expect, navigate, save } from './fixtures'

const storageKey = 'shalimar-crm-data-v2'
const dealName = 'Meridian accessibility audit'

test('held stage save excludes concurrent edits, rejects stale retry, and preserves the stage after reopening', async ({ page }) => {
  await navigate(page, '/pipeline', 'Sales pipeline')
  await page.getByRole('button', { name: 'Pipeline list view', exact: true }).click()
  let release!: () => void
  let captured!: () => void
  const held = new Promise<void>(resolve => { release = resolve })
  const started = new Promise<void>(resolve => { captured = resolve })
  let writes = 0
  await page.route('**/demo/deals', async route => {
    writes++
    const response = await route.fetch()
    if (writes === 1) {
      captured()
      await held
    }
    await route.fulfill({ response })
  })
  try {
    await page.getByLabel(`Stage for ${dealName}`, { exact: true }).selectOption('Lead')
    await started
    await page.getByRole('button', { name: `Edit ${dealName}`, exact: true }).click()
    const dialog = page.getByRole('dialog')
    const latestName = `${dealName} reviewed`
    await dialog.getByLabel('Name', { exact: true }).fill(latestName)
    await dialog.getByRole('button', { name: 'Save deal', exact: true }).click()
    await expect(dialog.getByRole('alert')).toContainText('already being saved')
    expect(writes).toBe(1)
    await expect(dialog.getByLabel('Name', { exact: true })).toHaveValue(latestName)

    release()
    await expect.poll(() => page.evaluate(({ storageKey, dealName }) => {
      const data = JSON.parse(localStorage.getItem(storageKey) ?? 'null')
      return data?.deals.find((deal: { name: string }) => deal.name === dealName)?.stage
    }, { storageKey, dealName })).toBe('Lead')
    // This editor still owns the snapshot from before the completed stage change.
    await dialog.getByRole('button', { name: 'Save deal', exact: true }).click()
    await expect(dialog.getByRole('alert')).toContainText('changed while you were editing')
    expect(writes).toBe(1)
    await dialog.getByRole('button', { name: 'Cancel', exact: true }).click()

    await page.getByRole('button', { name: `Edit ${dealName}`, exact: true }).click()
    await expect(dialog.getByRole('combobox', { name: 'Stage', exact: true })).toHaveValue('Lead')
    await dialog.getByLabel('Name', { exact: true }).fill(latestName)
    await save(page, dialog, 'deals')
    expect(writes).toBe(2)
    await expect(page.getByLabel(`Stage for ${latestName}`, { exact: true })).toHaveValue('Lead')
    await page.reload()
    await expect(page.getByLabel(`Stage for ${latestName}`, { exact: true })).toHaveValue('Lead')
  } finally {
    release()
  }
})

for (const failure of ['network', 'validation'] as const) {
  test(`existing-record save guard releases after ${failure} failure for an explicit corrected retry`, async ({ page }) => {
    await navigate(page, '/contacts', 'Contacts')
    let writes = 0
    await page.route('**/demo/contacts', async route => {
      writes++
      if (failure === 'network' && writes === 1) await route.abort('connectionfailed')
      else await route.continue()
    })
    await page.getByRole('button', { name: 'Edit Maya Chen', exact: true }).click()
    const dialog = page.getByRole('dialog')
    const name = `Maya Chen ${failure} recovery`
    await dialog.getByLabel('Name', { exact: true }).fill(name)
    if (failure === 'validation') await dialog.getByLabel('Phone', { exact: true }).fill('INVALID PHONE')
    await dialog.getByRole('button', { name: 'Save contact', exact: true }).click()
    await expect(dialog.getByRole('alert')).toContainText(failure === 'validation'
      ? 'Use digits and standard phone punctuation' : /not.*saved|not.*confirmed|unable to save/i)
    expect(writes).toBe(1)
    await expect(page.locator('tbody').getByText(name, { exact: true })).toHaveCount(0)
    await expect(dialog.getByLabel('Name', { exact: true })).toHaveValue(name)
    if (failure === 'validation') await dialog.getByLabel('Phone', { exact: true }).fill('+1 (555) 123-4567')
    await save(page, dialog, 'contacts')
    expect(writes).toBe(2)
    await expect(page.getByRole('button', { name, exact: true })).toBeVisible()
  })
}
