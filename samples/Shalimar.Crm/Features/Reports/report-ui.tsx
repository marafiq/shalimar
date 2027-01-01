import type { ReactNode } from 'react'
import {
    Bar,
    BarChart,
    CartesianGrid,
    Cell,
    ComposedChart,
    Legend,
    Line,
    Pie,
    PieChart,
    ResponsiveContainer,
    Tooltip,
    XAxis,
    YAxis,
} from 'recharts'
import { formatMoney } from '../../Shared/ui'
import type { buildReport } from './report-model'

type Report = ReturnType<typeof buildReport>
const axis = { fontSize: 11, fill: '#64756b' }
const tooltipStyle = {
    borderRadius: 12,
    border: '1px solid #e6ebe8',
    boxShadow: '0 8px 24px #17221e12',
    fontSize: 12,
}
const money = (
    value: number | string | ReadonlyArray<number | string> | undefined,
) => (typeof value === 'number' ? formatMoney(value) : String(value ?? ''))
const tickMoney = (value: number) => formatMoney(value, true)
export const reportPalette = [
    '#146c52',
    '#4f83b5',
    '#b78327',
    '#8b6aaf',
    '#d27b67',
    '#6e9390',
    '#9b7d5e',
    '#6c85a5',
]
export const reportCell = 'px-5 py-3 text-slate-600 tabular-nums'

export function ReportTable({
    label,
    headings,
    children,
}: {
    label: string
    headings: string[]
    children: ReactNode
}) {
    return (
        <div className="max-w-full overflow-x-auto">
            <table
                aria-label={label}
                className="w-full min-w-[560px] text-left text-sm"
            >
                <thead className="border-y border-slate-100 bg-slate-50 text-xs text-slate-500">
                    <tr>
                        {headings.map((heading) => (
                            <th
                                key={heading}
                                scope="col"
                                className="px-5 py-3 font-medium"
                            >
                                {heading}
                            </th>
                        ))}
                    </tr>
                </thead>
                <tbody className="divide-y divide-slate-100">{children}</tbody>
            </table>
        </div>
    )
}
export function ChartData({ children }: { children: ReactNode }) {
    return (
        <details className="border-t border-slate-100">
            <summary className="cursor-pointer px-5 py-3 text-xs font-semibold text-emerald-800">
                View chart data
            </summary>
            {children}
        </details>
    )
}
export function RevenueChart({ rows }: { rows: Report['trend'] }) {
    return (
        <ResponsiveContainer
            width="100%"
            height={300}
            minWidth={0}
            initialDimension={{ width: 600, height: 300 }}
        >
            <ComposedChart
                data={rows}
                margin={{ top: 12, right: 12, bottom: 4, left: 0 }}
                accessibilityLayer
            >
                <CartesianGrid
                    stroke="#e6ebe8"
                    strokeDasharray="3 5"
                    vertical={false}
                />
                <XAxis
                    dataKey="label"
                    tick={axis}
                    tickLine={false}
                    axisLine={false}
                    minTickGap={16}
                />
                <YAxis
                    tick={axis}
                    tickLine={false}
                    axisLine={false}
                    width={56}
                    tickFormatter={tickMoney}
                />
                <Tooltip formatter={money} contentStyle={tooltipStyle} />
                <Legend
                    formatter={(label) => (
                        <span className="text-slate-600">{label}</span>
                    )}
                    wrapperStyle={{ fontSize: 11, paddingTop: 12 }}
                />
                <Bar
                    dataKey="revenue"
                    name="Won revenue"
                    stackId="value"
                    fill="#146c52"
                    maxBarSize={46}
                    isAnimationActive={false}
                />
                <Bar
                    dataKey="open"
                    name="Open pipeline"
                    stackId="value"
                    fill="#c0e1d3"
                    radius={[5, 5, 0, 0]}
                    maxBarSize={46}
                    isAnimationActive={false}
                />
                <Line
                    dataKey="weighted"
                    name="Weighted open"
                    stroke="#b78327"
                    strokeWidth={2.5}
                    dot={{ r: 4, strokeWidth: 2, fill: '#fff' }}
                    isAnimationActive={false}
                />
            </ComposedChart>
        </ResponsiveContainer>
    )
}
export function IndustryChart({
    rows,
    revenue,
}: {
    rows: Report['industries']
    revenue: number
}) {
    return (
        <div className="relative min-w-0">
            <ResponsiveContainer
                width="100%"
                height={220}
                minWidth={0}
                initialDimension={{ width: 300, height: 220 }}
            >
                <PieChart accessibilityLayer>
                    <Pie
                        data={rows}
                        dataKey="value"
                        nameKey="name"
                        innerRadius="62%"
                        outerRadius="85%"
                        paddingAngle={3}
                        stroke="none"
                        isAnimationActive={false}
                    >
                        {rows.map((item, index) => (
                            <Cell
                                key={item.name}
                                fill={
                                    reportPalette[index % reportPalette.length]
                                }
                            />
                        ))}
                    </Pie>
                    <Tooltip formatter={money} contentStyle={tooltipStyle} />
                </PieChart>
            </ResponsiveContainer>
            <div className="pointer-events-none absolute inset-0 flex flex-col items-center justify-center">
                <span className="text-2xl font-semibold tracking-tight">
                    {formatMoney(revenue, true)}
                </span>
                <span className="text-xs text-slate-500">Won revenue</span>
            </div>
        </div>
    )
}
export function StageChart({ rows }: { rows: Report['stageRows'] }) {
    return (
        <ResponsiveContainer
            width="100%"
            height={310}
            minWidth={0}
            initialDimension={{ width: 700, height: 310 }}
        >
            <BarChart
                data={rows}
                layout="vertical"
                margin={{ top: 4, right: 20, bottom: 0, left: 0 }}
                accessibilityLayer
            >
                <CartesianGrid
                    horizontal={false}
                    stroke="#e6ebe8"
                    strokeDasharray="3 5"
                />
                <XAxis
                    type="number"
                    tick={axis}
                    tickFormatter={tickMoney}
                    axisLine={false}
                    tickLine={false}
                />
                <YAxis
                    type="category"
                    dataKey="label"
                    width={95}
                    tick={axis}
                    axisLine={false}
                    tickLine={false}
                />
                <Tooltip formatter={money} contentStyle={tooltipStyle} />
                <Bar
                    dataKey="value"
                    name="Deal value"
                    radius={[0, 5, 5, 0]}
                    maxBarSize={24}
                    isAnimationActive={false}
                >
                    {rows.map((row) => (
                        <Cell
                            key={row.label}
                            fill={
                                row.isWon
                                    ? '#146c52'
                                    : row.isClosed
                                      ? '#d27b67'
                                      : '#75ac99'
                            }
                        />
                    ))}
                </Bar>
            </BarChart>
        </ResponsiveContainer>
    )
}
export function TeamChart({ rows }: { rows: Report['owners'] }) {
    return (
        <ResponsiveContainer
            width="100%"
            height={280}
            minWidth={0}
            initialDimension={{ width: 700, height: 280 }}
        >
            <BarChart
                data={rows}
                layout="vertical"
                margin={{ right: 20 }}
                accessibilityLayer
            >
                <CartesianGrid
                    horizontal={false}
                    stroke="#e6ebe8"
                    strokeDasharray="3 5"
                />
                <XAxis
                    type="number"
                    tick={axis}
                    tickFormatter={tickMoney}
                    tickLine={false}
                    axisLine={false}
                />
                <YAxis
                    type="category"
                    dataKey="name"
                    width={105}
                    tick={axis}
                    tickLine={false}
                    axisLine={false}
                />
                <Tooltip formatter={money} contentStyle={tooltipStyle} />
                <Legend
                    formatter={(label) => (
                        <span className="text-slate-600">{label}</span>
                    )}
                    wrapperStyle={{ fontSize: 11, paddingTop: 12 }}
                />
                <Bar
                    dataKey="revenue"
                    name="Won revenue"
                    fill="#146c52"
                    radius={[0, 4, 4, 0]}
                    maxBarSize={18}
                    isAnimationActive={false}
                />
                <Bar
                    dataKey="weighted"
                    name="Weighted open"
                    fill="#a9cfc1"
                    radius={[0, 4, 4, 0]}
                    maxBarSize={18}
                    isAnimationActive={false}
                />
            </BarChart>
        </ResponsiveContainer>
    )
}
