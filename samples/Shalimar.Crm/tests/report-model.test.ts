import { describe, expect, test } from 'bun:test'
import { buildReport } from '../Features/Reports/report-model'
import type { ComponentProps } from '../Generated/shalimar-types.g'

type Snapshot = ComponentProps['reportsProps']['data']
type Deal = Snapshot['deals'][number]
const alice = '00000000-0000-0000-0000-000000000001'
const bob = '00000000-0000-0000-0000-000000000002'
const companyId = '00000000-0000-0000-0000-000000000003'
// Hand-calculated independent fixtures, not the production seed or a second DTO model.
function deal(id: string, changes: Partial<Deal> = {}): Deal {
    return { id, name: id, ownerId: alice, companyId, contactId: null,
        closeDate: '2024-05-10', stage: 'Lead', value: 100, probability: 20, notes: '', ...changes }
}
function snapshot(deals: Deal[] = [], today = '2024-05-15'): Snapshot {
    return { today, deals, contacts: [], tasks: [], activities: [],
        members: [{ id: alice, name: 'Alice', initials: 'A', color: 'Emerald' }, { id: bob, name: 'Bob', initials: 'B', color: 'Blue' }],
        companies: [{ id: companyId, name: 'Example', industry: 'Technology', ownerId: alice, website: 'https://example.test', location: 'Test', employees: 1, annualRevenue: 0 }],
        options: { contactStatuses: [], taskKinds: [], taskPriorities: [], activityKinds: [], memberColors: [], dealStages: [
            { value: 'Lead', label: 'Lead', isClosed: false, isWon: false, defaultProbability: 20 },
            { value: 'Qualified', label: 'Qualified', isClosed: false, isWon: false, defaultProbability: 40 },
            { value: 'Proposal', label: 'Proposal', isClosed: false, isWon: false, defaultProbability: 60 },
            { value: 'Negotiation', label: 'Negotiation', isClosed: false, isWon: false, defaultProbability: 80 },
            { value: 'Won', label: 'Won', isClosed: true, isWon: true, defaultProbability: 100 },
            { value: 'Lost', label: 'Lost', isClosed: true, isWon: false, defaultProbability: 0 },
        ] },
    }
}
const ids = (items: readonly Deal[]) => items.map(item => item.id).sort()
const total = (values: number[]) => values.reduce((a, b) => a + b, 0)

describe('calendar windows', () => {
    test.each([
        ['2024-02-29', '2024-01-01', '2024-03-31', '2023-12-31', '2024-04-01'],
        ['2024-06-30', '2024-04-01', '2024-06-30', '2024-03-31', '2024-07-01'],
        ['2024-07-01', '2024-07-01', '2024-09-30', '2024-06-30', '2024-10-01'],
        ['2024-12-31', '2024-10-01', '2024-12-31', '2024-09-30', '2025-01-01'],
    ])('quarter containing %s includes both endpoints', (today, start, end, before, after) => {
        const report = buildReport(snapshot([deal('first', { closeDate: start }), deal('last', { closeDate: end }), deal('before', { closeDate: before }), deal('after', { closeDate: after })], today), 'quarter', null)
        expect([report.start, report.end]).toEqual([start, end])
        expect(ids(report.deals)).toEqual(['first', 'last'])
        expect(report.trend).toHaveLength(3)
        expect(total(report.trend.map(row => row.count))).toBe(2)
    })
    test('annual buckets include leap day and year endpoints, excluding adjacent years', () => {
        const report = buildReport(snapshot([
            deal('first', { closeDate: '2024-01-01' }), deal('leap', { closeDate: '2024-02-29' }), deal('last', { closeDate: '2024-12-31' }),
            deal('prior', { closeDate: '2023-12-31' }), deal('next', { closeDate: '2025-01-01' }),
        ], '2024-02-29'), 'year', null)
        expect(ids(report.deals)).toEqual(['first', 'last', 'leap'])
        expect(report.trend.map(row => row.key)).toEqual(['2024-01', '2024-02', '2024-03', '2024-04', '2024-05', '2024-06', '2024-07', '2024-08', '2024-09', '2024-10', '2024-11', '2024-12'])
        expect(report.trend[1]?.count).toBe(1)
        expect(report.trend[2]?.count).toBe(0)
    })
    test('all dates sorts sparse months across years', () => {
        const report = buildReport(snapshot([deal('later', { closeDate: '2025-01-31' }), deal('middle', { closeDate: '2024-01-01' }), deal('earlier', { closeDate: '2023-12-31' }), deal('same-month', { closeDate: '2024-01-31' })]), 'all', null)
        expect(report.trend.map(row => [row.key, row.count])).toEqual([['2023-12', 1], ['2024-01', 2], ['2025-01', 1]])
        expect(report.trend[0]?.label).toMatch(/^Dec.*23$/)
        expect(report.trend[1]?.label).toMatch(/^Jan.*24$/)
        expect(report.trend[2]?.label).toMatch(/^Jan.*25$/)
    })
    test.each([
        ['0001-02-01', '0001-01-01', '0001-03-31', '0001-02-28'],
        ['0004-02-29', '0004-01-01', '0004-03-31', '0004-02-29'],
        ['0099-02-01', '0099-01-01', '0099-03-31', '0099-02-28'],
    ])('DateOnly year in %s is not remapped to the twentieth century', (today, start, end, closeDate) => {
        const report = buildReport(snapshot([deal('ancient', { closeDate })], today), 'quarter', null)
        expect([report.start, report.end]).toEqual([start, end])
        expect(ids(report.deals)).toEqual(['ancient'])
        expect(report.trend.map(row => row.key)).toEqual([`${today.slice(0, 4)}-01`, `${today.slice(0, 4)}-02`, `${today.slice(0, 4)}-03`])
    })
    test('maximum DateOnly year has correct fourth-quarter and annual endpoints', () => {
        const data = snapshot([deal('last', { closeDate: '9999-12-31' }), deal('first', { closeDate: '9999-01-01' })], '9999-12-31')
        const quarter = buildReport(data, 'quarter', null)
        expect([quarter.start, quarter.end]).toEqual(['9999-10-01', '9999-12-31'])
        expect(ids(quarter.deals)).toEqual(['last'])
        expect(quarter.trend.map(row => row.key)).toEqual(['9999-10', '9999-11', '9999-12'])
        const year = buildReport(data, 'year', null)
        expect([year.start, year.end]).toEqual(['9999-01-01', '9999-12-31'])
        expect(ids(year.deals)).toEqual(['first', 'last'])
        expect(year.trend).toHaveLength(12)
    })
})
function portfolio(): Snapshot {
    return snapshot([
        deal('a-win', { stage: 'Won', value: 100, probability: 13 }), deal('a-loss', { stage: 'Lost', value: 500, probability: 100 }),
        deal('a-lead', { value: 200, probability: 25 }), deal('a-proposal', { stage: 'Proposal', value: 300, probability: 80 }),
        deal('b-win', { ownerId: bob, companyId: null, stage: 'Won', value: 400, probability: 1 }), deal('b-loss', { ownerId: bob, stage: 'Lost', value: 1000, probability: 99 }),
        deal('b-open', { ownerId: bob, value: 100, probability: 50 }), deal('excluded', { closeDate: '2024-07-01', stage: 'Won', value: 9999 }),
    ])
}
describe('financial definitions and shared filter scope', () => {
    test('wins use closed-deal denominator; probabilities apply only to open value', () => {
        const report = buildReport(portfolio(), 'quarter', null)
        expect([report.deals.length, report.revenue, report.closedCount, report.winRate, report.averageWon, report.openValue, report.weighted]).toEqual([7, 500, 4, 50, 250, 600, 340])
        expect(report.stageRows.filter(row => row.isClosed).map(row => row.weighted)).toEqual([0, 0])
        expect(report.industries).toEqual([{ name: 'Independent', value: 400 }, { name: 'Technology', value: 100 }])
    })
    test.each([[null, 7, 500, 600, 340, 2], [alice, 4, 100, 500, 290, 1], [bob, 3, 400, 100, 50, 1]] as const)('owner %s scopes every aggregate', (owner, count, revenue, open, weighted, wins) => {
        const report = buildReport(portfolio(), 'quarter', owner)
        expect([report.deals.length, report.revenue, report.openValue, report.weighted, report.won.length]).toEqual([count, revenue, open, weighted, wins])
        expect(total(report.trend.map(row => row.count))).toBe(count)
        expect(total(report.trend.map(row => row.revenue))).toBe(revenue)
        expect(total(report.trend.map(row => row.open))).toBe(open)
        expect(total(report.trend.map(row => row.weighted))).toBe(weighted)
        expect(total(report.stageRows.map(row => row.count))).toBe(count)
        expect(total(report.stageRows.map(row => row.weighted))).toBe(weighted)
        expect(total(report.owners.map(row => row.count))).toBe(count)
        expect(total(report.owners.map(row => row.revenue))).toBe(revenue)
        expect(total(report.owners.map(row => row.openValue))).toBe(open)
        expect(total(report.owners.map(row => row.weighted))).toBe(weighted)
        expect(total(report.industries.map(row => row.value))).toBe(revenue)
        expect(report.winRate).toBe(50)
        expect(report.owners.map(row => row.id)).toEqual(owner ? [owner] : [bob, alice])
    })
    test('server metadata defines won semantics, not English stage names', () => {
        const data = snapshot([deal('semantic', { stage: 'Proposal', value: 70, probability: 15 })])
        data.options.dealStages = data.options.dealStages.map(stage => stage.value === 'Proposal' ? { ...stage, isWon: true, isClosed: true } : stage)
        const report = buildReport(data, 'all', null)
        expect([report.revenue, report.weighted, report.winRate]).toEqual([70, 0, 100])
    })
    test('risk lists use strict thresholds and exclude closed or other-owner deals', () => {
        const report = buildReport(snapshot([deal('past', { closeDate: '2024-05-14', probability: 39 }), deal('today', { closeDate: '2024-05-15', probability: 40, contactId: companyId }), deal('future', { closeDate: '2024-05-16', probability: 0, ownerId: bob }), deal('closed', { closeDate: '2024-05-01', stage: 'Lost', probability: 0 })]), 'quarter', alice)
        expect(ids(report.overdue)).toEqual(['past'])
        expect(ids(report.lowConfidence)).toEqual(['past'])
        expect(ids(report.missingContact)).toEqual(['past'])
    })
    test('does not mutate input records, arrays, or metadata', () => {
        const data = portfolio(), before = structuredClone(data)
        buildReport(data, 'quarter', bob)
        expect(data).toEqual(before)
    })
})
describe('empty and zero denominators', () => {
    test('empty quarter has null rates, zero values and complete month buckets', () => {
        const report = buildReport(snapshot(), 'quarter', null)
        expect([report.revenue, report.openValue, report.weighted, report.closedCount]).toEqual([0, 0, 0, 0])
        expect([report.winRate, report.averageWon]).toEqual([null, null])
        expect(report.owners.every(row => row.winRate === null)).toBe(true)
        expect(report.trend.map(row => [row.key, row.revenue, row.open])).toEqual([['2024-04', 0, 0], ['2024-05', 0, 0], ['2024-06', 0, 0]])
        expect(buildReport(snapshot(), 'all', null).trend).toEqual([])
    })
    test('open-only data has no win rate despite having deals', () => {
        const report = buildReport(snapshot([deal('open')]), 'all', null)
        expect([report.winRate, report.averageWon]).toEqual([null, null])
    })
    test('zero-dollar win is a real win; loss-only data has a zero rate', () => {
        const won = buildReport(snapshot([deal('zero', { stage: 'Won', value: 0 })]), 'all', null)
        expect([won.revenue, won.averageWon, won.winRate]).toEqual([0, 0, 100])
        const lost = buildReport(snapshot([deal('lost', { stage: 'Lost' })]), 'all', null)
        expect([lost.revenue, lost.averageWon, lost.winRate]).toEqual([0, null, 0])
    })
    test('owner with no deals has empty scoped results and null rate', () => {
        const report = buildReport(snapshot([deal('alice-only')]), 'all', bob)
        expect(report.deals).toEqual([])
        expect(report.owners).toHaveLength(1)
        expect(report.owners[0]?.winRate).toBeNull()
        expect(report.trend).toEqual([])
        expect(report.industries).toEqual([])
    })
})
