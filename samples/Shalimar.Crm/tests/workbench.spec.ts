import { readFile, mkdir } from 'node:fs/promises'
import type { Page, Response } from '@playwright/test'
import { test, expect, navigate, noBodyOverflow } from './fixtures'

function csvRows(source: string): string[][] {
  const rows: string[][] = []
  let row: string[] = [], cell = '', quoted = false
  for (let index = 0; index < source.length; index++) {
    const character = source[index]
    if (character === '"') {
      if (quoted && source[index + 1] === '"') { cell += '"'; index++ }
      else quoted = !quoted
    } else if (!quoted && character === ',') { row.push(cell); cell = '' }
    else if (!quoted && character === '\n') { row.push(cell.replace(/\r$/, '')); rows.push(row); row = []; cell = '' }
    else cell += character
  }
  if (cell || row.length) { row.push(cell.replace(/\r$/, '')); rows.push(row) }
  return rows
}

async function downloadCsv(page: Page, button: string | RegExp) {
  const pending = page.waitForEvent('download')
  await page.getByRole('button', { name: button, exact: typeof button === 'string' }).click()
  const download = await pending
  return { filename: download.suggestedFilename(), rows: csvRows(await readFile((await download.path())!, 'utf8')) }
}

async function contactNames(page: Page) {
  return page.locator('tbody').getByRole('checkbox').evaluateAll(elements =>
    elements.map(element => element.getAttribute('aria-label')!.replace(/^Select /, '')))
}

function dealResponse(page: Page) {
  return page.waitForResponse(response => response.request().method() === 'POST' && new URL(response.url()).pathname.endsWith('/demo/deals'))
}

async function assertSavedMove(pending: Promise<Response>, stage: string, probability: number) {
  const response = await pending
  expect(response.status()).toBe(200)
  expect(response.headers()['content-type']).toContain('application/vnd.shalimar.mutation.v1+json')
  const envelope = await response.json()
  expect(envelope.kind).toBe('success')
  expect(envelope.data.stage).toBe(stage)
  expect(envelope.data.probability).toBe(probability)
}

test('contact grid multi-sort and keyboard column visibility change the displayed data', async ({ page }) => {
  await navigate(page, '/contacts', 'Contacts')
  await expect(page.getByRole('combobox', { name: 'Rows per page', exact: true })).toHaveValue('25')
  expect(await contactNames(page)).toHaveLength(20)
  const headers = page.getByRole('columnheader')
  await headers.getByRole('button', { name: /^Company/ }).click()
  await headers.getByRole('button', { name: /^Name/ }).click({ modifiers: ['Shift'] })
  await expect.poll(async () => (await contactNames(page)).slice(0, 3)).toEqual(['Henry Scott', 'Noah Patel', 'Olivia Bennett'])
  await headers.getByRole('button', { name: /^Name/ }).click({ modifiers: ['Shift'] })
  await expect.poll(async () => (await contactNames(page)).slice(0, 3)).toEqual(['Olivia Bennett', 'Noah Patel', 'Henry Scott'])
  await expect(headers.filter({ has: page.getByRole('button', { name: /^Company/ }) })).toHaveAttribute('aria-sort', 'ascending')
  await expect(headers.getByRole('button', { name: /^Name/ })).toContainText('Sort priority 2, descending')

  const columns = page.getByRole('button', { name: 'Columns', exact: true })
  await columns.focus()
  await page.keyboard.press('Enter')
  const company = page.getByRole('menuitemcheckbox', { name: 'Company', exact: true })
  await expect(company).toHaveAttribute('aria-checked', 'true')
  await company.focus()
  await page.keyboard.press('Space')
  await expect(company).toHaveAttribute('aria-checked', 'false')
  await page.keyboard.press('Escape')
  await expect(columns).toBeFocused()
  await expect(headers.getByRole('button', { name: /^Company/ })).toHaveCount(0)
  await columns.click()
  await company.click()
  await page.keyboard.press('Escape')
  await expect(headers.getByRole('button', { name: /^Company/ })).toBeVisible()
})

test('contact selection spans pages, exports exact selected records, and clears on filtering', async ({ page }) => {
  await navigate(page, '/contacts', 'Contacts')
  await page.getByRole('combobox', { name: 'Rows per page', exact: true }).selectOption('10')
  await expect(page.getByRole('checkbox', { name: 'Select Aisha Rahman', exact: true })).toBeVisible()
  expect(await contactNames(page)).toHaveLength(10)
  await page.getByRole('checkbox', { name: 'Select Aisha Rahman', exact: true }).check()
  await page.getByRole('button', { name: 'Next page', exact: true }).click()
  await expect(page.getByRole('checkbox', { name: 'Select Aisha Rahman', exact: true })).toHaveCount(0)
  await page.getByRole('checkbox', { name: 'Select Maya Chen', exact: true }).check()
  await expect(page.getByText('1 selected on other pages; selected export includes them.', { exact: false })).toBeVisible()
  const selected = await downloadCsv(page, 'Export selected (2)')
  expect(selected.filename).toBe('shalimar-selected-contacts.csv')
  expect(selected.rows.slice(1).map(row => row[0])).toEqual(['Aisha Rahman', 'Maya Chen'])
  const all = await downloadCsv(page, 'Export contacts')
  expect(all.rows.slice(1)).toHaveLength(20)
  expect(all.rows.slice(1).map(row => row[0])).toContain('Zoe Anderson')
  await page.getByRole('button', { name: 'Previous page', exact: true }).click()
  await expect(page.getByRole('checkbox', { name: 'Select Aisha Rahman', exact: true })).toBeChecked()
  const nameSort = page.getByRole('columnheader').getByRole('button', { name: /^Name/ })
  await nameSort.click()
  await page.getByRole('button', { name: 'Columns', exact: true }).click()
  await page.getByRole('menuitemcheckbox', { name: 'Company', exact: true }).click()
  await page.keyboard.press('Escape')
  const reordered = await downloadCsv(page, 'Export selected (2)')
  expect(reordered.rows.slice(1).map(row => row[0])).toEqual(['Maya Chen', 'Aisha Rahman'])
  await nameSort.click()
  await expect(page.getByRole('checkbox', { name: 'Select Aisha Rahman', exact: true })).toBeChecked()
  await page.getByRole('checkbox', { name: 'Select all contacts on this page', exact: true }).check()
  await expect(page.getByRole('button', { name: 'Export selected (11)', exact: true })).toBeVisible()
  await page.getByLabel('Search contacts', { exact: true }).fill('Maya Chen')
  await expect(page.getByRole('checkbox', { name: 'Select Maya Chen', exact: true })).not.toBeChecked()
  await expect(page.getByRole('button', { name: /^Export selected/ })).toHaveCount(0)
  const filtered = await downloadCsv(page, 'Export contacts')
  expect(filtered.rows.slice(1).map(row => row[0])).toEqual(['Maya Chen'])
})

test('pointer dragging a deal changes its stage through a real mutation and persists after reload', async ({ page }) => {
  await page.setViewportSize({ width: 1600, height: 1200 })
  await navigate(page, '/pipeline', 'Sales pipeline')
  const name = 'Northstar team expansion'
  const handle = page.getByRole('button', { name: `Move ${name}`, exact: true })
  const destination = page.getByRole('region', { name: 'Proposal deals', exact: true })
  await handle.scrollIntoViewIfNeeded()
  const source = await handle.boundingBox()
  const target = await destination.boundingBox()
  expect(source).not.toBeNull(); expect(target).not.toBeNull()
  const pending = dealResponse(page)
  await page.mouse.move(source!.x + source!.width / 2, source!.y + source!.height / 2)
  await page.mouse.down()
  await page.mouse.move(source!.x + source!.width / 2 - 12, source!.y + source!.height / 2, { steps: 3 })
  await expect(page.getByText('Moving opportunity', { exact: true })).toBeVisible()
  await page.mouse.move(target!.x + target!.width / 2, target!.y + 80, { steps: 15 })
  await expect(page.getByText('Over Proposal. Drop to request this move.', { exact: true })).toHaveCount(1)
  await page.mouse.up()
  await assertSavedMove(pending, 'Proposal', 60)
  await expect(destination.getByRole('button', { name, exact: true })).toBeVisible()
  await expect(page.getByRole('meter', { name: `Win probability for ${name}`, exact: true })).toHaveAttribute('aria-valuenow', '60')
  await page.reload()
  await expect(destination.getByRole('button', { name, exact: true })).toBeVisible()
  await expect(page.getByRole('combobox', { name: `Stage for ${name}`, exact: true })).toHaveValue('Proposal')
})

test('keyboard drag saves a stage, restores the handle focus, and Escape cancels a second move', async ({ page }) => {
  await navigate(page, '/pipeline', 'Sales pipeline')
  const name = 'Meridian accessibility audit'
  const handle = page.getByRole('button', { name: `Move ${name}`, exact: true })
  const pending = dealResponse(page)
  await handle.focus()
  await page.keyboard.press('Space')
  await expect(page.getByText('Moving opportunity', { exact: true })).toBeVisible()
  await page.keyboard.press('ArrowLeft')
  await expect(page.getByText('Over Proposal. Drop to request this move.', { exact: true })).toHaveCount(1)
  await page.keyboard.press('Space')
  await assertSavedMove(pending, 'Proposal', 60)
  await expect(handle).toBeFocused()
  await expect(page.getByRole('combobox', { name: `Stage for ${name}`, exact: true })).toHaveValue('Proposal')
  let writes = 0
  page.on('request', request => { if (request.method() === 'POST') writes++ })
  await page.keyboard.press('Space')
  await page.keyboard.press('ArrowRight')
  await expect(page.getByText('Over Negotiation. Drop to request this move.', { exact: true })).toHaveCount(1)
  await page.keyboard.press('Escape')
  await expect(page.getByText('Moving opportunity', { exact: true })).toHaveCount(0)
  await expect(page.getByRole('combobox', { name: `Stage for ${name}`, exact: true })).toHaveValue('Proposal')
  await page.reload()
  await expect(page.getByRole('combobox', { name: `Stage for ${name}`, exact: true })).toHaveValue('Proposal')
  expect(writes).toBe(0)
})

test('a failed drag save keeps the original stage and permits an explicit retry', async ({ page }) => {
  await navigate(page, '/pipeline', 'Sales pipeline')
  const name = 'Meridian accessibility audit'
  const handle = page.getByRole('button', { name: `Move ${name}`, exact: true })
  let writes = 0
  await page.route('**/demo/deals', async route => { writes++; await route.abort('connectionfailed') })
  await handle.focus()
  await page.keyboard.press('Space')
  await expect(page.getByText('Moving opportunity', { exact: true })).toBeVisible()
  await page.keyboard.press('ArrowLeft')
  await expect(page.getByText('Over Proposal. Drop to request this move.', { exact: true })).toHaveCount(1)
  await page.keyboard.press('Space')
  await expect(page.getByText('Move not saved. Review the latest deal and try again.', { exact: true })).toBeVisible()
  expect(writes).toBe(1)
  await expect(page.getByRole('combobox', { name: `Stage for ${name}`, exact: true })).toHaveValue('Negotiation')
  await page.unroute('**/demo/deals')
  const pending = dealResponse(page)
  await handle.focus()
  await page.keyboard.press('Space')
  await page.keyboard.press('ArrowLeft')
  await expect(page.getByText('Over Proposal. Drop to request this move.', { exact: true })).toHaveCount(1)
  await page.keyboard.press('Space')
  await assertSavedMove(pending, 'Proposal', 60)
  await expect(page.getByRole('combobox', { name: `Stage for ${name}`, exact: true })).toHaveValue('Proposal')
})

test('an edit in another tab survives a stale or cancelled active drag', async ({ page, context }) => {
  await navigate(page, '/pipeline', 'Sales pipeline')
  const other = await context.newPage()
  const name = 'Meridian accessibility audit'
  let writesFromDraggingTab = 0
  page.on('request', request => { if (request.method() === 'POST') writesFromDraggingTab++ })
  try {
    await navigate(other, '/pipeline', 'Sales pipeline')
    await page.bringToFront()
    await page.getByRole('button', { name: `Move ${name}`, exact: true }).focus()
    await page.keyboard.press('Space')
    await expect(page.getByText('Moving opportunity', { exact: true })).toBeVisible()
    const changed = dealResponse(other)
    await other.getByRole('combobox', { name: `Stage for ${name}`, exact: true }).selectOption('Qualified')
    await assertSavedMove(changed, 'Qualified', 40)
    await expect(page.getByRole('combobox', { name: `Stage for ${name}`, exact: true })).toHaveValue('Qualified')
    await page.bringToFront()
    // Either cancellation on source removal or rejection at drop is safe; overwriting the fresh record is not.
    if (await page.getByText('Moving opportunity', { exact: true }).isVisible()) {
      await page.keyboard.press('ArrowLeft')
      await page.keyboard.press('Space')
      await expect(page.getByText('Moving opportunity', { exact: true })).toHaveCount(0)
    }
    await expect(page.getByRole('combobox', { name: `Stage for ${name}`, exact: true })).toHaveValue('Qualified')
    await page.reload()
    await expect(page.getByRole('combobox', { name: `Stage for ${name}`, exact: true })).toHaveValue('Qualified')
    expect(writesFromDraggingTab).toBe(0)
  } finally {
    await other.close()
  }
})

async function expectWorkbenchReady(page: Page, name: string) {
  const heading = name === 'contacts' ? 'Contacts' : name === 'pipeline' ? 'Sales pipeline' : 'Reports & insights'
  await expect(page.getByRole('heading', { level: 1, name: heading, exact: true })).toBeVisible()
  if (name === 'contacts') await expect(page.getByRole('button', { name: 'Columns', exact: true })).toBeVisible()
  else if (name === 'pipeline') await expect(page.getByRole('button', { name: 'Move Meridian accessibility audit', exact: true })).toBeVisible()
  else await expect(page.getByRole('tab', { name: 'Revenue', exact: true })).toBeVisible()
  await page.evaluate(() => document.fonts.ready)
}

test('workbench desktop and mobile controls fit the viewport and produce review artifacts', async ({ page }, testInfo) => {
  const directory = process.env.CRM_WORKBENCH_SCREENSHOT_DIR ?? testInfo.outputPath('workbench-screenshots')
  await mkdir(directory, { recursive: true })
  for (const [name, path] of [['contacts', '/contacts'], ['pipeline', '/pipeline'], ['reports', '/reports']]) {
    await page.goto(path!)
    await expectWorkbenchReady(page, name!)
    await noBodyOverflow(page)
    await page.screenshot({ path: `${directory}/desktop-${name}.png`, fullPage: true })
  }
  await page.getByRole('tab', { name: 'Team performance', exact: true }).click()
  await expect(page.getByRole('table', { name: 'Team performance data', exact: true })).toBeVisible()
  await page.screenshot({ path: `${directory}/desktop-reports-team.png`, fullPage: true })
  await page.setViewportSize({ width: 390, height: 844 })
  for (const [name, path] of [['contacts', '/contacts'], ['pipeline', '/pipeline'], ['reports', '/reports']]) {
    await page.goto(path!)
    await expectWorkbenchReady(page, name!)
    await noBodyOverflow(page)
    await page.screenshot({ path: `${directory}/mobile-${name}.png`, fullPage: true })
  }
  for (const width of [320, 390]) {
    await page.setViewportSize({ width, height: 844 })
    for (const [label, dataLabel, filename] of [
      ['Revenue', 'Revenue trend data', 'revenue'],
      ['Pipeline mix', 'Pipeline stage data', 'pipeline'],
      ['Team performance', 'Team performance data', 'team'],
    ]) {
      const tab = page.getByRole('tab', { name: label!, exact: true })
      await tab.focus()
      await page.keyboard.press('Enter')
      await expect(tab).toHaveAttribute('aria-selected', 'true')
      if (label === 'Team performance') await expect(page.getByRole('table', { name: dataLabel!, exact: true })).toBeVisible()
      else await chartTable(page, dataLabel!)
      await noBodyOverflow(page)
      await page.evaluate(() => window.scrollTo(0, 0))
      await page.screenshot({ path: `${directory}/mobile-${width}-reports-${filename}.png`, fullPage: true })
    }
  }
  await page.goto('/contacts')
  await page.getByRole('button', { name: 'Columns', exact: true }).click()
  await expect(page.getByRole('menu')).toBeVisible()
  await expect(page.getByRole('menu')).toBeInViewport()
  await noBodyOverflow(page)
  await page.screenshot({ path: `${directory}/mobile-columns-menu.png` })
  await page.keyboard.press('Escape')
})

async function chartTable(page: Page, label: string) {
  const details = page.locator('details').filter({ has: page.getByRole('table', { name: label, exact: true, includeHidden: true }) })
  if (await details.getAttribute('open') === null) await details.locator('summary').click()
  const table = page.getByRole('table', { name: label, exact: true })
  await expect(table).toBeVisible()
  return table
}

function csvObjects(rows: string[][]) {
  return rows.slice(1).map(row => Object.fromEntries(rows[0]!.map((header, index) => [header.replace(/^\uFEFF/, ''), row[index]])))
}

test('report tabs expose exact seeded period and owner totals through accessible tables and CSV', async ({ page }) => {
  await navigate(page, '/reports', 'Reports & insights')
  const revenue = page.getByRole('tab', { name: 'Revenue', exact: true })
  const pipeline = page.getByRole('tab', { name: 'Pipeline mix', exact: true })
  const team = page.getByRole('tab', { name: 'Team performance', exact: true })
  await expect(revenue).toHaveAttribute('aria-selected', 'true')
  let trend = await chartTable(page, 'Revenue trend data')
  await expect(trend.locator('tbody').getByRole('row')).toHaveCount(3)
  for (const [month, values] of [
    ['Apr 26', ['$18,500', '$0', '$0', '2']],
    ['May 26', ['$24,000', '$0', '$0', '2']],
    ['Jun 26', ['$48,800', '$166,500', '$137,750', '5']],
  ] as const) {
    const row = trend.getByRole('row').filter({ has: page.getByRole('rowheader', { name: month, exact: true }) })
    await expect(row.getByRole('cell')).toHaveText([...values])
  }
  await expect(page.getByRole('region', { name: 'Win rate', exact: true })).toContainText('67%')
  await revenue.focus()
  await page.keyboard.press('ArrowRight')
  await expect(pipeline).toHaveAttribute('aria-selected', 'true')
  await expect(page.getByRole('tabpanel', { name: 'Pipeline mix', exact: true })).toBeVisible()
  const stages = await chartTable(page, 'Pipeline stage data')
  await expect(stages.getByRole('row').filter({ has: page.getByRole('rowheader', { name: 'Negotiation', exact: true }) }).getByRole('cell')).toHaveText(['3', '$166,500', '$137,750'])
  await expect(stages.getByRole('row').filter({ has: page.getByRole('rowheader', { name: 'Won', exact: true }) }).getByRole('cell')).toHaveText(['4', '$91,300', '$0'])
  await pipeline.focus()
  await page.keyboard.press('ArrowRight')
  await expect(team).toHaveAttribute('aria-selected', 'true')
  const teamTable = page.getByRole('table', { name: 'Team performance data', exact: true })
  await expect(teamTable).toBeVisible()
  await page.getByRole('combobox', { name: 'Report owner', exact: true }).selectOption({ label: 'Alex Morgan' })
  await expect(teamTable.locator('tbody').getByRole('row')).toHaveCount(1)
  await expect(teamTable.getByRole('cell')).toHaveText(['2', '$58,000', '$24,000', '1', '100%'])
  let records = csvObjects((await downloadCsv(page, 'Export report')).rows)
  expect(records).toHaveLength(1)
  expect(records[0]).toMatchObject({ Owner: 'Alex Morgan', Deals: '2', 'Won revenue': '24000', 'Open pipeline': '58000', 'Weighted open pipeline': '49300' })
  await page.getByRole('combobox', { name: 'Report close-date window', exact: true }).selectOption('all')
  await expect(teamTable.getByRole('cell')).toHaveText(['5', '$107,500', '$66,000', '2', '100%'])
  records = csvObjects((await downloadCsv(page, 'Export report')).rows)
  expect(records[0]).toMatchObject({ Owner: 'Alex Morgan', Deals: '5', 'Won revenue': '66000', 'Weighted open pipeline': '66475' })
  await page.getByRole('combobox', { name: 'Report owner', exact: true }).selectOption('')
  records = csvObjects((await downloadCsv(page, 'Export report')).rows)
  expect(records).toHaveLength(4)
  expect(records.reduce((sum, row) => sum + Number(row['Won revenue']), 0)).toBe(133300)
  expect(records.reduce((sum, row) => sum + Number(row['Open pipeline']), 0)).toBe(528500)
  expect(records.reduce((sum, row) => sum + Number(row['Weighted open pipeline']), 0)).toBe(287675)
  expect(records.reduce((sum, row) => sum + Number(row.Deals), 0)).toBe(20)
  await team.focus()
  await page.keyboard.press('Home')
  await expect(revenue).toHaveAttribute('aria-selected', 'true')
  trend = await chartTable(page, 'Revenue trend data')
  await expect(trend.getByRole('row').filter({ has: page.getByRole('rowheader', { name: 'Mar 26', exact: true }) }).getByRole('cell')).toHaveText(['$42,000', '$0', '$0', '1'])
  await page.getByRole('combobox', { name: 'Report close-date window', exact: true }).selectOption('year')
  await expect(trend.locator('tbody').getByRole('row')).toHaveCount(12)
  await expect(trend.getByRole('row').filter({ has: page.getByRole('rowheader', { name: 'Jan 26', exact: true }) }).getByRole('cell')).toHaveText(['$0', '$0', '$0', '0'])
  await revenue.focus()
  await page.keyboard.press('End')
  await expect(team).toHaveAttribute('aria-selected', 'true')
  await expect(teamTable).toBeVisible()
})

test('reports recompute after a real stage edit and distinguish no closed deals from zero win rate', async ({ page }) => {
  await navigate(page, '/pipeline', 'Sales pipeline')
  await page.getByRole('combobox', { name: 'Deal stage filter', exact: true }).selectOption('all')
  await page.getByLabel('Search deals', { exact: true }).fill('Forma portfolio refresh')
  const pending = dealResponse(page)
  await page.getByRole('combobox', { name: 'Stage for Forma portfolio refresh', exact: true }).selectOption('Lead')
  await assertSavedMove(pending, 'Lead', 20)
  await navigate(page, '/reports', 'Reports & insights')
  await page.getByRole('combobox', { name: 'Report owner', exact: true }).selectOption({ label: 'Alex Morgan' })
  const winRate = page.getByRole('region', { name: 'Win rate', exact: true })
  await expect(winRate).toContainText('—')
  await expect(winRate).toContainText('0 won out of 0 closed deals')
  await expect(page.getByRole('region', { name: 'Average won deal', exact: true })).toContainText('—')
  const trend = await chartTable(page, 'Revenue trend data')
  await expect(trend.getByRole('row').filter({ has: page.getByRole('rowheader', { name: 'May 26', exact: true }) }).getByRole('cell')).toHaveText(['$0', '$24,000', '$4,800', '1'])
  const report = csvObjects((await downloadCsv(page, 'Export report')).rows)
  expect(report).toHaveLength(1)
  expect(report[0]).toMatchObject({ Owner: 'Alex Morgan', Deals: '2', 'Open pipeline': '82000', 'Won revenue': '0', 'Won deals': '0', 'Win rate (%)': 'No closed deals', 'Weighted open pipeline': '54100' })
})


test('standalone contacts remain searchable and exportable by their displayed Independent company', async ({ page }) => {
  await navigate(page, '/contacts', 'Contacts')
  await page.getByRole('button', { name: 'New contact', exact: true }).click()
  const dialog = page.getByRole('dialog')
  await dialog.getByLabel('Name', { exact: true }).fill('Rowan Vale')
  await dialog.getByLabel('Email', { exact: true }).fill('rowan.vale@example.test')
  await dialog.getByRole('combobox', { name: 'Company', exact: true }).selectOption('')
  const pending = page.waitForResponse(response => response.request().method() === 'POST' && new URL(response.url()).pathname.endsWith('/demo/contacts'))
  await dialog.getByRole('button', { name: 'Save contact', exact: true }).click()
  const response = await pending
  expect(response.status()).toBe(200)
  const envelope = await response.json()
  expect(envelope.kind).toBe('success')
  expect(envelope.data.companyId).toBeNull()
  await expect(dialog).not.toBeVisible()
  const row = page.getByRole('row').filter({ has: page.getByRole('button', { name: 'Rowan Vale', exact: true }) })
  await expect(row).toContainText('Independent')
  await page.getByLabel('Search contacts', { exact: true }).fill('Independent')
  await expect(row).toBeVisible()
  const exported = csvObjects((await downloadCsv(page, 'Export contacts')).rows)
  expect(exported).toContainEqual(expect.objectContaining({ Name: 'Rowan Vale', Email: 'rowan.vale@example.test', Company: 'Independent' }))
})
