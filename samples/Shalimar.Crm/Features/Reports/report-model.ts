import type { CrmSnapshot, Deal, TeamMember } from '../../Shared/store'

export const reportPeriods = [
    { value: 'quarter', label: 'This quarter' },
    { value: 'year', label: 'This year' },
    { value: 'all', label: 'All dates' },
] as const
export type ReportPeriod = (typeof reportPeriods)[number]['value']

function calendarDate(year: number, month: number, day: number) {
    // Date.UTC treats 0–99 as 1900–1999; DateOnly preserves the actual year.
    const date = new Date(0)
    date.setUTCFullYear(year, month, day)
    date.setUTCHours(0, 0, 0, 0)
    return date
}

/** Pure projections of the generated C# snapshot; no second domain model. */
export function buildReport(
    data: CrmSnapshot,
    period: ReportPeriod,
    ownerId: TeamMember['id'] | null,
) {
    const year = Number(data.today.slice(0, 4))
    const month = Number(data.today.slice(5, 7)) - 1
    const firstMonth = period === 'quarter' ? Math.floor(month / 3) * 3 : 0
    const monthCount = period === 'quarter' ? 3 : 12
    const start = calendarDate(year, firstMonth, 1).toISOString().slice(0, 10)
    const end = calendarDate(year, firstMonth + monthCount, 0)
        .toISOString()
        .slice(0, 10)
    const stages = new Map(
        data.options.dealStages.map((stage) => [stage.value, stage]),
    )
    const deals = data.deals.filter(
        (deal) =>
            (ownerId === null || deal.ownerId === ownerId) &&
            (period === 'all' ||
                (deal.closeDate >= start && deal.closeDate <= end)),
    )
    const isWon = (deal: Deal) => stages.get(deal.stage)?.isWon === true
    const isOpen = (deal: Deal) => stages.get(deal.stage)?.isClosed === false
    const sum = (items: readonly Deal[]) =>
        items.reduce((total, deal) => total + deal.value, 0)
    const weight = (items: readonly Deal[]) =>
        items.reduce(
            (total, deal) => total + (deal.value * deal.probability) / 100,
            0,
        )
    const won = deals.filter(isWon)
    const open = deals.filter(isOpen)
    const closed = deals.filter(
        (deal) => stages.get(deal.stage)?.isClosed === true,
    )
    const revenue = sum(won)
    const stageRows = data.options.dealStages.map((stage) => {
        const items = deals.filter((deal) => deal.stage === stage.value)
        return {
            ...stage,
            count: items.length,
            value: sum(items),
            weighted: stage.isClosed ? 0 : weight(items),
        }
    })
    const months =
        period === 'all'
            ? [
                  ...new Set(deals.map((deal) => deal.closeDate.slice(0, 7))),
              ].sort()
            : Array.from({ length: monthCount }, (_, index) =>
                  calendarDate(year, firstMonth + index, 1)
                      .toISOString()
                      .slice(0, 7),
              )
    const trend = months.map((key) => {
        const items = deals.filter((deal) => deal.closeDate.startsWith(key))
        const openItems = items.filter(isOpen)
        return {
            key,
            label: new Date(`${key}-01T00:00:00Z`).toLocaleDateString('en-US', {
                month: 'short',
                year: '2-digit',
                timeZone: 'UTC',
            }),
            revenue: sum(items.filter(isWon)),
            open: sum(openItems),
            weighted: weight(openItems),
            count: items.length,
        }
    })
    const owners = data.members
        .filter((member) => ownerId === null || member.id === ownerId)
        .map((member) => {
            const items = deals.filter((deal) => deal.ownerId === member.id)
            const wins = items.filter(isWon)
            const resolved = items.filter(
                (deal) => stages.get(deal.stage)?.isClosed === true,
            )
            return {
                ...member,
                count: items.length,
                revenue: sum(wins),
                openValue: sum(items.filter(isOpen)),
                weighted: weight(items.filter(isOpen)),
                wins: wins.length,
                winRate: resolved.length
                    ? (wins.length / resolved.length) * 100
                    : null,
            }
        })
        .sort(
            (a, b) =>
                b.revenue - a.revenue ||
                b.openValue - a.openValue ||
                a.name.localeCompare(b.name),
        )
    const industryTotals = new Map<string, number>()
    for (const deal of won) {
        const industry =
            data.companies.find((company) => company.id === deal.companyId)
                ?.industry ?? 'Independent'
        industryTotals.set(
            industry,
            (industryTotals.get(industry) ?? 0) + deal.value,
        )
    }
    return {
        start,
        end,
        deals,
        won,
        open,
        revenue,
        weighted: weight(open),
        openValue: sum(open),
        averageWon: won.length ? revenue / won.length : null,
        winRate: closed.length ? (won.length / closed.length) * 100 : null,
        closedCount: closed.length,
        stageRows,
        trend,
        owners,
        industries: [...industryTotals]
            .map(([name, value]) => ({ name, value }))
            .sort((a, b) => b.value - a.value || a.name.localeCompare(b.name)),
        overdue: open.filter((deal) => deal.closeDate < data.today),
        lowConfidence: open.filter((deal) => deal.probability < 40),
        missingContact: open.filter((deal) => deal.contactId === null),
    }
}
