import { useState } from 'react'
import {
    CircleDollarSign,
    Download,
    Gauge,
    Target,
    TrendingUp,
} from 'lucide-react'
import { useCrm } from '../store'
import {
    Avatar,
    Badge,
    Button,
    EmptyState,
    PageHeading,
    exportCsv,
    formatDate,
    formatMoney,
} from '../ui'
import {
    dateKey,
    MetricCard,
    SectionHeading,
    SelectInput,
    surfaceClass,
} from './view-utils'

export default function Reports() {
    const { data, notify } = useCrm()
    const [period, setPeriod] = useState('quarter')
    const today = new Date(`${dateKey(data.today)}T00:00:00Z`)
    const year = today.getUTCFullYear()
    const quarter = Math.floor(today.getUTCMonth() / 3)
    const start =
        period === 'quarter'
            ? new Date(Date.UTC(year, quarter * 3, 1))
                  .toISOString()
                  .slice(0, 10)
            : `${year}-01-01`
    const end =
        period === 'quarter'
            ? new Date(Date.UTC(year, quarter * 3 + 3, 0))
                  .toISOString()
                  .slice(0, 10)
            : `${year}-12-31`
    const deals = data.deals.filter(
        (deal) =>
            period === 'all' ||
            (dateKey(deal.closeDate) >= start &&
                dateKey(deal.closeDate) <= end),
    )
    const won = deals.filter((deal) =>
        data.options.dealStages.some(
            (stage) => stage.value === deal.stage && stage.isWon,
        ),
    )
    const lost = deals.filter((deal) =>
        data.options.dealStages.some(
            (stage) =>
                stage.value === deal.stage && stage.isClosed && !stage.isWon,
        ),
    )
    const open = deals.filter((deal) =>
        data.options.dealStages.some(
            (stage) => stage.value === deal.stage && !stage.isClosed,
        ),
    )
    const revenue = won.reduce((sum, deal) => sum + deal.value, 0)
    const weighted = open.reduce(
        (sum, deal) => sum + (deal.value * deal.probability) / 100,
        0,
    )
    const winRate =
        won.length + lost.length
            ? Math.round((won.length / (won.length + lost.length)) * 100)
            : null
    const stageRows = data.options.dealStages.map((stage) => ({
        stage: stage.value,
        label: stage.label,
        isClosed: stage.isClosed,
        isWon: stage.isWon,
        count: deals.filter((deal) => deal.stage === stage.value).length,
        value: deals
            .filter((deal) => deal.stage === stage.value)
            .reduce((sum, deal) => sum + deal.value, 0),
    }))
    const maximumCount = Math.max(...stageRows.map((row) => row.count), 1)
    const ownerIds = [
        ...new Set([
            ...data.members.map((member) => member.id),
            ...deals.map((deal) => deal.ownerId),
        ]),
    ]
    const owners = ownerIds
        .map((id) => {
            const own = deals.filter((deal) => deal.ownerId === id)
            const ownWon = own.filter((deal) =>
                data.options.dealStages.some(
                    (stage) => stage.value === deal.stage && stage.isWon,
                ),
            )
            const closed = own.filter((deal) =>
                data.options.dealStages.some(
                    (stage) => stage.value === deal.stage && stage.isClosed,
                ),
            )
            return {
                id,
                name:
                    data.members.find((member) => member.id === id)?.name ??
                    'Unassigned',
                count: own.length,
                openValue: own
                    .filter((deal) =>
                        data.options.dealStages.some(
                            (stage) =>
                                stage.value === deal.stage && !stage.isClosed,
                        ),
                    )
                    .reduce((sum, deal) => sum + deal.value, 0),
                revenue: ownWon.reduce((sum, deal) => sum + deal.value, 0),
                wins: ownWon.length,
                winRate: closed.length
                    ? Math.round((ownWon.length / closed.length) * 100)
                    : null,
            }
        })
        .sort(
            (a, b) =>
                b.revenue - a.revenue ||
                b.openValue - a.openValue ||
                a.name.localeCompare(b.name),
        )
    const industries = [
        ...new Set(
            won.map(
                (deal) =>
                    data.companies.find(
                        (company) => company.id === deal.companyId,
                    )?.industry ?? 'Independent',
            ),
        ),
    ]
        .map((industry) => ({
            industry,
            revenue: won
                .filter(
                    (deal) =>
                        (data.companies.find(
                            (company) => company.id === deal.companyId,
                        )?.industry ?? 'Independent') === industry,
                )
                .reduce((sum, deal) => sum + deal.value, 0),
        }))
        .sort((a, b) => b.revenue - a.revenue)
    function download() {
        exportCsv(
            'shalimar-performance-report.csv',
            [
                'Close-date window',
                'Owner',
                'Deals',
                'Open pipeline',
                'Won revenue',
                'Won deals',
                'Win rate (%)',
            ],
            owners.map((owner) => [
                period === 'all' ? 'All dates' : `${start} to ${end}`,
                owner.name,
                owner.count,
                owner.openValue,
                owner.revenue,
                owner.wins,
                owner.winRate ?? 'No closed deals',
            ]),
        )
        notify('Performance report exported')
    }
    return (
        <div className="space-y-6">
            <PageHeading
                eyebrow="INSIGHTS"
                title="Reports & insights"
                description="A useful perspective on your pipeline, people, and progress."
                actions={
                    <>
                        <SelectInput
                            label="Report close-date window"
                            value={period}
                            onChange={setPeriod}
                        >
                            <option value="quarter">This quarter</option>
                            <option value="year">This year</option>
                            <option value="all">All dates</option>
                        </SelectInput>
                        <Button variant="primary" onClick={download}>
                            <Download size={16} aria-hidden="true" /> Export
                            report
                        </Button>
                    </>
                }
            />
            <p className="text-xs text-slate-500">
                Close-date window:{' '}
                <span className="font-medium text-slate-700">
                    {period === 'all'
                        ? 'All recorded dates'
                        : `${formatDate(start)} – ${formatDate(end)}, ${year}`}
                </span>{' '}
                · {deals.length} deals · Demo reference:{' '}
                {formatDate(data.today)}, {year}
            </p>
            <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
                <MetricCard
                    label="Won revenue"
                    value={formatMoney(revenue, true)}
                    detail={`${won.length} won deals in this window`}
                    icon={<CircleDollarSign size={19} />}
                    accent
                />
                <MetricCard
                    label="Win rate"
                    value={winRate === null ? '—' : `${winRate}%`}
                    detail={`${won.length} won out of ${won.length + lost.length} closed deals`}
                    icon={<Target size={19} />}
                />
                <MetricCard
                    label="Average won deal"
                    value={
                        won.length
                            ? formatMoney(revenue / won.length, true)
                            : '—'
                    }
                    detail="Won revenue divided by won deals"
                    icon={<TrendingUp size={19} />}
                />
                <MetricCard
                    label="Weighted open pipeline"
                    value={formatMoney(weighted, true)}
                    detail={`${open.length} open deals, adjusted by probability`}
                    icon={<Gauge size={19} />}
                />
            </div>
            <div className="grid gap-6 xl:grid-cols-[1.35fr_1fr]">
                <section className={surfaceClass}>
                    <SectionHeading
                        title="Opportunity funnel"
                        detail="A snapshot of deals by their current stage"
                    />
                    <div className="space-y-5 p-5">
                        {stageRows.map((row) => (
                            <div key={row.stage}>
                                <div className="mb-2 flex justify-between gap-3 text-sm">
                                    <span className="font-medium text-slate-600">
                                        {row.label}
                                    </span>
                                    <span className="text-xs text-slate-500">
                                        {row.count}{' '}
                                        {row.count === 1 ? 'deal' : 'deals'}{' '}
                                        <span className="ml-3 font-semibold text-slate-700">
                                            {formatMoney(row.value, true)}
                                        </span>
                                    </span>
                                </div>
                                <div className="h-6 overflow-hidden rounded-md bg-slate-50">
                                    <div
                                        className={`flex h-full items-center rounded-md px-2 text-[10px] font-medium ${row.isWon ? 'bg-emerald-700 text-white' : row.isClosed ? 'bg-rose-200 text-rose-900' : 'bg-emerald-200 text-emerald-900'}`}
                                        style={{
                                            width: `${(row.count / maximumCount) * 100}%`,
                                            minWidth: row.count ? 26 : 0,
                                        }}
                                    >
                                        {row.count > 0 &&
                                            `${deals.length ? Math.round((row.count / deals.length) * 100) : 0}%`}
                                    </div>
                                </div>
                            </div>
                        ))}
                        <p className="pt-1 text-xs leading-5 text-slate-400">
                            Stage counts describe the selected snapshot. Win
                            rate uses only deals marked Won or Lost.
                        </p>
                    </div>
                </section>
                <section className={surfaceClass}>
                    <SectionHeading
                        title="Where revenue comes from"
                        detail="Won revenue by company industry"
                    />
                    {industries.length ? (
                        <div className="space-y-6 p-5">
                            {industries.map((row, index) => (
                                <div key={row.industry}>
                                    <div className="mb-2 flex items-center justify-between gap-3">
                                        <span className="flex items-center gap-2 text-sm text-slate-600">
                                            <span className="flex h-6 w-6 items-center justify-center rounded-md bg-slate-100 text-[11px] text-slate-400">
                                                {index + 1}
                                            </span>
                                            {row.industry}
                                        </span>
                                        <span className="text-sm font-semibold text-slate-800">
                                            {formatMoney(row.revenue, true)}
                                        </span>
                                    </div>
                                    <div className="ml-8 h-1.5 rounded-full bg-slate-100">
                                        <div
                                            className="h-full rounded-full bg-emerald-600"
                                            style={{
                                                width: `${revenue ? (row.revenue / revenue) * 100 : 0}%`,
                                            }}
                                        />
                                    </div>
                                    <p className="mt-1.5 text-right text-[11px] text-slate-400">
                                        {revenue
                                            ? Math.round(
                                                  (row.revenue / revenue) * 100,
                                              )
                                            : 0}
                                        % of won revenue
                                    </p>
                                </div>
                            ))}
                        </div>
                    ) : (
                        <EmptyState
                            title="No won deals in this window"
                            description="Try a wider close-date window to see your revenue mix."
                        />
                    )}
                </section>
            </div>
            <section className={`${surfaceClass} overflow-hidden`}>
                <SectionHeading
                    title="Team performance"
                    detail="Every owner's contribution, from the same deal records"
                    actions={
                        <Badge tone="emerald">
                            {owners.length} team members
                        </Badge>
                    }
                />
                <div className="overflow-x-auto">
                    <table className="w-full min-w-[740px] text-left text-sm">
                        <caption className="sr-only">
                            Team performance for the selected close-date window
                        </caption>
                        <thead className="border-b border-slate-100 bg-slate-50 text-xs text-slate-500">
                            <tr>
                                {[
                                    'Team member',
                                    'Deals',
                                    'Open pipeline',
                                    'Won revenue',
                                    'Won deals',
                                    'Win rate',
                                ].map((label) => (
                                    <th
                                        key={label}
                                        scope="col"
                                        className="px-5 py-3 font-medium"
                                    >
                                        {label}
                                    </th>
                                ))}
                            </tr>
                        </thead>
                        <tbody className="divide-y divide-slate-100">
                            {owners.map((owner) => (
                                <tr key={owner.id}>
                                    <th
                                        scope="row"
                                        className="px-5 py-4 font-medium"
                                    >
                                        <span className="flex items-center gap-3">
                                            <Avatar
                                                name={owner.name}
                                                size="sm"
                                            />
                                            {owner.name}
                                        </span>
                                    </th>
                                    <td className="px-5 py-4 text-slate-500">
                                        {owner.count}
                                    </td>
                                    <td className="px-5 py-4 text-slate-600">
                                        {formatMoney(owner.openValue, true)}
                                    </td>
                                    <td className="px-5 py-4 font-semibold text-emerald-800">
                                        {formatMoney(owner.revenue, true)}
                                    </td>
                                    <td className="px-5 py-4 text-slate-600">
                                        {owner.wins}
                                    </td>
                                    <td className="px-5 py-4">
                                        {owner.winRate === null ? (
                                            <span className="text-xs text-slate-400">
                                                No closed deals
                                            </span>
                                        ) : (
                                            <Badge
                                                tone={
                                                    owner.winRate >= 50
                                                        ? 'emerald'
                                                        : 'slate'
                                                }
                                            >
                                                {owner.winRate}%
                                            </Badge>
                                        )}
                                    </td>
                                </tr>
                            ))}
                        </tbody>
                    </table>
                </div>
            </section>
        </div>
    )
}
