import { useMemo, useState } from 'react'
import * as Tabs from '@radix-ui/react-tabs'
import {
    ArrowUpRight,
    CircleDollarSign,
    Download,
    Gauge,
    Target,
    TrendingUp,
    SlidersHorizontal,
} from 'lucide-react'
import { useCrm, type Deal, type TeamMember } from '../../Shared/store'
import { useEditor } from '../../Shared/editor'
import {
    Avatar,
    Badge,
    Button,
    EmptyState,
    PageHeading,
    exportCsv,
    formatDate,
    formatMoney,
} from '../../Shared/ui'
import {
    ChoiceFilter,
    MetricCard,
    SectionHeading,
    SelectInput,
    statusTone,
    surfaceClass,
} from '../../Shared/view-utils'
import { buildReport, reportPeriods, type ReportPeriod } from './report-model'
import {
    ChartData,
    IndustryChart,
    RevenueChart,
    StageChart,
    TeamChart,
    ReportTable,
    reportCell as cell,
    reportPalette,
} from './report-ui'

export default function Reports() {
    const { data, notify } = useCrm()
    const { editDeal } = useEditor()
    const [period, setPeriod] = useState<ReportPeriod>('quarter')
    const [owner, setOwner] = useState<TeamMember['id'] | null>(null)
    const [ledgerStage, setLedgerStage] = useState<Deal['stage'] | null>(null)
    const report = useMemo(
        () => buildReport(data, period, owner),
        [data, period, owner],
    )
    const ledger = report.deals
        .filter((deal) => ledgerStage === null || deal.stage === ledgerStage)
        .toSorted(
            (a, b) =>
                a.closeDate.localeCompare(b.closeDate) ||
                a.name.localeCompare(b.name),
        )
    const windowLabel =
        period === 'all'
            ? 'All recorded dates'
            : `${formatDate(report.start)} – ${formatDate(report.end)}, ${report.start.slice(0, 4)}`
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
                'Weighted open pipeline',
            ],
            report.owners.map((item) => [
                windowLabel,
                item.name,
                item.count,
                item.openValue,
                item.revenue,
                item.wins,
                item.winRate ?? 'No closed deals',
                item.weighted,
            ]),
        )
        notify('Performance report exported')
    }
    return (
        <div className="min-w-0 space-y-6">
            <PageHeading
                eyebrow="REVENUE INTELLIGENCE"
                title="Reports & insights"
                description="Explore the numbers. Find the next move. Build a more predictable pipeline."
                actions={
                    <Button variant="primary" onClick={download}>
                        <Download size={16} aria-hidden="true" />
                        Export report
                    </Button>
                }
            />
            <div
                className={`${surfaceClass} flex flex-wrap items-center gap-3 p-4`}
            >
                <span className="mr-1 flex items-center gap-2 text-xs font-semibold text-slate-500">
                    <SlidersHorizontal size={16} />
                    Report filters
                </span>
                <SelectInput
                    label="Report close-date window"
                    value={period}
                    onChange={(value) => {
                        const choice = reportPeriods.find(
                            (item) => item.value === value,
                        )
                        if (choice) setPeriod(choice.value)
                    }}
                >
                    {reportPeriods.map((item) => (
                        <option key={item.value} value={item.value}>
                            {item.label}
                        </option>
                    ))}
                </SelectInput>
                <ChoiceFilter
                    label="Report owner"
                    value={owner}
                    onChange={setOwner}
                    options={data.members.map((member) => ({
                        value: member.id,
                        label: member.name,
                    }))}
                    allLabel="All owners"
                />
                <p className="min-w-0 text-xs text-slate-500 sm:ml-auto">
                    {report.deals.length} deals · {windowLabel}
                </p>
            </div>
            <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
                <MetricCard
                    label="Won revenue"
                    value={formatMoney(report.revenue, true)}
                    detail={`${report.won.length} won deals in this window`}
                    icon={<CircleDollarSign size={19} />}
                    accent
                />
                <MetricCard
                    label="Win rate"
                    value={
                        report.winRate === null
                            ? '—'
                            : `${Math.round(report.winRate)}%`
                    }
                    detail={`${report.won.length} won out of ${report.closedCount} closed deals`}
                    icon={<Target size={19} />}
                />
                <MetricCard
                    label="Average won deal"
                    value={
                        report.averageWon === null
                            ? '—'
                            : formatMoney(report.averageWon, true)
                    }
                    detail="Won revenue divided by won deals"
                    icon={<TrendingUp size={19} />}
                />
                <MetricCard
                    label="Weighted open pipeline"
                    value={formatMoney(report.weighted, true)}
                    detail={`${report.open.length} open deals, adjusted by probability`}
                    icon={<Gauge size={19} />}
                />
            </div>
            <Tabs.Root defaultValue="revenue" className="min-w-0">
                <Tabs.List
                    aria-label="Report views"
                    className="mb-5 flex max-w-full flex-wrap gap-1 rounded-xl border border-slate-200 bg-white p-1.5 sm:w-fit"
                >
                    {(
                        [
                            { value: 'revenue', label: 'Revenue' },
                            { value: 'pipeline', label: 'Pipeline mix' },
                            { value: 'team', label: 'Team performance' },
                        ] as const
                    ).map((tab) => (
                        <Tabs.Trigger
                            key={tab.value}
                            value={tab.value}
                            className="min-h-10 rounded-lg px-4 text-sm font-medium text-slate-500 outline-none transition hover:bg-slate-50 focus-visible:ring-2 focus-visible:ring-emerald-600 data-[state=active]:bg-emerald-800 data-[state=active]:text-white"
                        >
                            {tab.label}
                        </Tabs.Trigger>
                    ))}
                </Tabs.List>
                <Tabs.Content
                    value="revenue"
                    className="min-w-0 space-y-5 outline-none"
                >
                    <div className="grid min-w-0 gap-5 xl:grid-cols-[minmax(0,1.7fr)_minmax(0,1fr)]">
                        <section className={`${surfaceClass} min-w-0`}>
                            <SectionHeading
                                title="Revenue & opportunity outlook"
                                detail="Won revenue and open deal value, grouped by close month"
                            />
                            <div className="min-w-0 p-3 sm:p-5">
                                {report.trend.length ? (
                                    <RevenueChart rows={report.trend} />
                                ) : (
                                    <EmptyState
                                        title="No deals in this window"
                                        description="Try another owner or a wider reporting period."
                                    />
                                )}
                                <p className="mt-3 text-xs leading-5 text-slate-500">
                                    Weighted open value = deal value × recorded
                                    probability. This is a snapshot of current
                                    deals, not a historical forecast or
                                    guaranteed revenue.
                                </p>
                            </div>
                            <ChartData>
                                <ReportTable
                                    label="Revenue trend data"
                                    headings={[
                                        'Month',
                                        'Won revenue',
                                        'Open pipeline',
                                        'Weighted open',
                                        'Deals',
                                    ]}
                                >
                                    {report.trend.map((row) => (
                                        <tr key={row.key}>
                                            <th scope="row" className={cell}>
                                                {row.label}
                                            </th>
                                            <td className={cell}>
                                                {formatMoney(row.revenue)}
                                            </td>
                                            <td className={cell}>
                                                {formatMoney(row.open)}
                                            </td>
                                            <td className={cell}>
                                                {formatMoney(row.weighted)}
                                            </td>
                                            <td className={cell}>
                                                {row.count}
                                            </td>
                                        </tr>
                                    ))}
                                </ReportTable>
                            </ChartData>
                        </section>
                        <section className={`${surfaceClass} min-w-0`}>
                            <SectionHeading
                                title="Revenue by industry"
                                detail="Where the selected won deals came from"
                            />
                            {report.industries.length ? (
                                <div className="p-5">
                                    <IndustryChart
                                        rows={report.industries}
                                        revenue={report.revenue}
                                    />
                                    <ul
                                        aria-label="Revenue by industry"
                                        className="space-y-3"
                                    >
                                        {report.industries.map(
                                            (item, index) => (
                                                <li
                                                    key={item.name}
                                                    className="flex items-center justify-between gap-3 text-xs"
                                                >
                                                    <span className="flex min-w-0 items-center gap-2 text-slate-600">
                                                        <span
                                                            className="h-2 w-2 shrink-0 rounded-full"
                                                            style={{
                                                                background:
                                                                    reportPalette[
                                                                        index %
                                                                            reportPalette.length
                                                                    ],
                                                            }}
                                                        />
                                                        {item.name}
                                                    </span>
                                                    <span className="shrink-0 font-semibold tabular-nums">
                                                        {formatMoney(
                                                            item.value,
                                                        )}
                                                    </span>
                                                </li>
                                            ),
                                        )}
                                    </ul>
                                </div>
                            ) : (
                                <EmptyState
                                    title="No won revenue yet"
                                    description="Won deals will appear here for this report window."
                                />
                            )}
                        </section>
                    </div>
                </Tabs.Content>
                <Tabs.Content
                    value="pipeline"
                    className="min-w-0 space-y-5 outline-none"
                >
                    <section className={`${surfaceClass} min-w-0`}>
                        <SectionHeading
                            title="Pipeline composition"
                            detail="Current stage distribution by face value; this is not a conversion funnel"
                        />
                        <div className="min-w-0 p-3 sm:p-5">
                            <StageChart rows={report.stageRows} />
                        </div>
                        <ChartData>
                            <ReportTable
                                label="Pipeline stage data"
                                headings={[
                                    'Stage',
                                    'Deals',
                                    'Face value',
                                    'Weighted open value',
                                ]}
                            >
                                {report.stageRows.map((row) => (
                                    <tr key={row.label}>
                                        <th scope="row" className={cell}>
                                            {row.label}
                                        </th>
                                        <td className={cell}>{row.count}</td>
                                        <td className={cell}>
                                            {formatMoney(row.value)}
                                        </td>
                                        <td className={cell}>
                                            {formatMoney(row.weighted)}
                                        </td>
                                    </tr>
                                ))}
                            </ReportTable>
                        </ChartData>
                    </section>
                    <div className="grid gap-4 sm:grid-cols-3">
                        <MetricCard
                            label="Past close date"
                            value={report.overdue.length}
                            detail="Open deals due before the demo reference date"
                            icon={<Target size={18} />}
                        />
                        <MetricCard
                            label="Low-confidence opportunities"
                            value={report.lowConfidence.length}
                            detail="Open deals with a recorded probability below 40%"
                            icon={<Gauge size={18} />}
                        />
                        <MetricCard
                            label="Missing a contact"
                            value={report.missingContact.length}
                            detail="Open deals without a linked contact"
                            icon={<SlidersHorizontal size={18} />}
                        />
                    </div>
                </Tabs.Content>
                <Tabs.Content
                    value="team"
                    className="min-w-0 space-y-5 outline-none"
                >
                    <section className={`${surfaceClass} min-w-0`}>
                        <SectionHeading
                            title="Team performance"
                            detail="Compare won revenue with probability-weighted open value"
                        />
                        <div className="min-w-0 p-3 sm:p-5">
                            <TeamChart rows={report.owners} />
                        </div>
                        <ReportTable
                            label="Team performance data"
                            headings={[
                                'Team member',
                                'Deals',
                                'Open pipeline',
                                'Won revenue',
                                'Won deals',
                                'Win rate',
                            ]}
                        >
                            {report.owners.map((item) => (
                                <tr key={item.id}>
                                    <th scope="row" className={cell}>
                                        <button
                                            className="flex items-center gap-2 font-medium text-emerald-800 hover:underline"
                                            aria-label={`Inspect ${item.name}`}
                                            onClick={() => setOwner(item.id)}
                                        >
                                            <Avatar
                                                name={item.name}
                                                size="sm"
                                                color={item.color}
                                            />
                                            {item.name}
                                        </button>
                                    </th>
                                    <td className={cell}>{item.count}</td>
                                    <td className={cell}>
                                        {formatMoney(item.openValue)}
                                    </td>
                                    <td
                                        className={`${cell} font-semibold text-emerald-800`}
                                    >
                                        {formatMoney(item.revenue)}
                                    </td>
                                    <td className={cell}>{item.wins}</td>
                                    <td className={cell}>
                                        {item.winRate === null
                                            ? 'No closed deals'
                                            : `${Math.round(item.winRate)}%`}
                                    </td>
                                </tr>
                            ))}
                        </ReportTable>
                    </section>
                </Tabs.Content>
            </Tabs.Root>
            <section className={`${surfaceClass} min-w-0`}>
                <SectionHeading
                    title="Opportunity ledger"
                    detail={`${ledger.length} matching deals. Stage selection below only filters this drilldown.`}
                    actions={
                        <ChoiceFilter
                            label="Ledger stage"
                            value={ledgerStage}
                            onChange={setLedgerStage}
                            options={data.options.dealStages}
                            allLabel="All stages"
                        />
                    }
                />
                {ledger.length ? (
                    <ReportTable
                        label="Opportunity ledger"
                        headings={[
                            'Opportunity',
                            'Stage',
                            'Value',
                            'Probability',
                            'Close date',
                        ]}
                    >
                        {ledger.map((deal) => (
                            <tr key={deal.id}>
                                <th scope="row" className={cell}>
                                    <button
                                        onClick={() => editDeal(deal)}
                                        className="flex items-center gap-2 text-left font-medium text-slate-900 hover:text-emerald-800"
                                    >
                                        {deal.name}
                                        <ArrowUpRight
                                            className="shrink-0 text-slate-400"
                                            size={14}
                                        />
                                    </button>
                                </th>
                                <td className={cell}>
                                    <Badge tone={statusTone(deal.stage)}>
                                        {
                                            data.options.dealStages.find(
                                                (stage) =>
                                                    stage.value === deal.stage,
                                            )?.label
                                        }
                                    </Badge>
                                </td>
                                <td className={cell}>
                                    {formatMoney(deal.value)}
                                </td>
                                <td className={cell}>{deal.probability}%</td>
                                <td className={cell}>
                                    {formatDate(deal.closeDate)}
                                </td>
                            </tr>
                        ))}
                    </ReportTable>
                ) : (
                    <EmptyState
                        title="No matching opportunities"
                        description="Choose another stage or adjust the report filters."
                    />
                )}
            </section>
            <p className="text-xs leading-5 text-slate-500">
                USD · Based on current browser-local records · Demo reference:{' '}
                {data.today}. Changes made in the CRM immediately update these
                reports.
            </p>
        </div>
    )
}
