import { useState } from 'react'
import { Link } from '@tanstack/react-router'
import {
    ArrowUpRight,
    CircleDollarSign,
    BriefcaseBusiness,
    Users,
    ListTodo,
    Check,
    Activity as ActivityIcon,
} from 'lucide-react'
import { useCrm, type CrmTask } from '../../Shared/store'
import { useEditor } from '../../Shared/editor'
import {
    Avatar,
    Badge,
    Button,
    EmptyState,
    PageHeading,
    formatDate,
    formatMoney,
} from '../../Shared/ui'
import { dateKey, MetricCard, SectionHeading, surfaceClass } from '../../Shared/view-utils'

export default function Dashboard() {
    const { data, saveTask } = useCrm()
    const { editDeal, editTask, showContact, showCompany } = useEditor()
    const [months, setMonths] = useState(6)
    const [saving, setSaving] = useState<CrmTask['id'] | null>(null)
    const today = dateKey(data.today)
    const openDeals = data.deals.filter((deal) =>
        data.options.dealStages.some(
            (stage) => stage.value === deal.stage && !stage.isClosed,
        ),
    )
    const wonDeals = data.deals.filter(
        (deal) =>
            data.options.dealStages.some(
                (stage) => stage.value === deal.stage && stage.isWon,
            ) && dateKey(deal.closeDate) <= today,
    )
    const openTasks = data.tasks.filter((task) => !task.completed)
    const overdue = openTasks.filter((task) => dateKey(task.dueDate) < today)
    const reference = new Date(`${today}T00:00:00Z`)
    const buckets = Array.from({ length: months }, (_, index) => {
        const date = new Date(
            Date.UTC(
                reference.getUTCFullYear(),
                reference.getUTCMonth() - months + index + 1,
                1,
            ),
        )
        const key = date.toISOString().slice(0, 7)
        return {
            key,
            label: date.toLocaleDateString('en-US', {
                month: 'short',
                timeZone: 'UTC',
            }),
            value: wonDeals
                .filter((deal) => deal.closeDate.startsWith(key))
                .reduce((sum, deal) => sum + deal.value, 0),
        }
    })
    const maximum = Math.max(...buckets.map((bucket) => bucket.value), 1)
    const chartTotal = buckets.reduce((sum, bucket) => sum + bucket.value, 0)
    const nextTasks = [...openTasks]
        .sort(
            (a, b) =>
                a.dueDate.localeCompare(b.dueDate) ||
                Number(b.priority === 'High') - Number(a.priority === 'High'),
        )
        .slice(0, 5)
    const activities = [...data.activities]
        .sort((a, b) => b.date.localeCompare(a.date))
        .slice(0, 5)
    return (
        <div className="space-y-6">
            <PageHeading
                eyebrow="YOUR WORKSPACE, AT A GLANCE"
                title="A little clarity. A lot of possibility."
                description={`Here's where your relationships stand on ${formatDate(data.today)}.`}
                actions={
                    <Button variant="primary" onClick={() => editDeal()}>
                        <BriefcaseBusiness size={16} aria-hidden="true" /> New
                        deal
                    </Button>
                }
            />
            <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
                <MetricCard
                    label="Open pipeline"
                    value={formatMoney(
                        openDeals.reduce((sum, deal) => sum + deal.value, 0),
                        true,
                    )}
                    detail={`${openDeals.length} opportunities in progress`}
                    icon={<BriefcaseBusiness size={19} />}
                    accent
                />
                <MetricCard
                    label="Revenue won"
                    value={formatMoney(
                        wonDeals.reduce((sum, deal) => sum + deal.value, 0),
                        true,
                    )}
                    detail={`${wonDeals.length} deals won through the demo date`}
                    icon={<CircleDollarSign size={19} />}
                />
                <MetricCard
                    label="People in your network"
                    value={data.contacts.length}
                    detail={`${data.contacts.filter((contact) => contact.status === 'Customer').length} customers · ${data.contacts.filter((contact) => contact.status === 'Qualified').length} qualified contacts`}
                    icon={<Users size={19} />}
                />
                <MetricCard
                    label="Tasks to move forward"
                    value={openTasks.length}
                    detail={`${overdue.length} overdue · ${openTasks.filter((task) => dateKey(task.dueDate) === today).length} due today`}
                    icon={<ListTodo size={19} />}
                />
            </div>
            <div className="grid gap-6 xl:grid-cols-[1.7fr_1fr]">
                <section className={`${surfaceClass} min-w-0`}>
                    <SectionHeading
                        title="Revenue, in perspective"
                        detail="Closed-won opportunities by close month"
                        actions={
                            <div
                                className="flex rounded-lg bg-slate-100 p-1"
                                aria-label="Revenue chart period"
                            >
                                {[3, 6].map((value) => (
                                    <button
                                        type="button"
                                        key={value}
                                        aria-pressed={months === value}
                                        onClick={() => setMonths(value)}
                                        className={`rounded-md px-3 py-1.5 text-xs font-medium ${months === value ? 'bg-white text-emerald-800 shadow-sm' : 'text-slate-500'}`}
                                    >
                                        {value} months
                                    </button>
                                ))}
                            </div>
                        }
                    />
                    <div className="px-5 pt-5">
                        <p className="text-3xl font-semibold tracking-tight text-slate-900">
                            {formatMoney(chartTotal)}
                        </p>
                        <p className="mt-1 text-xs text-slate-500">
                            Total won in the selected period
                        </p>
                    </div>
                    <div className="px-5 pb-4 pt-2">
                        <svg
                            viewBox="0 0 620 225"
                            className="w-full"
                            role="img"
                            aria-label={`Monthly won revenue: ${buckets.map((bucket) => `${bucket.label} ${formatMoney(bucket.value)}`).join(', ')}`}
                        >
                            {[0, 1, 2, 3].map((row) => (
                                <g key={row}>
                                    <line
                                        x1="62"
                                        x2="606"
                                        y1={30 + row * 48}
                                        y2={30 + row * 48}
                                        stroke="#e8edeb"
                                        strokeDasharray="3 5"
                                    />
                                    <text
                                        x="50"
                                        y={34 + row * 48}
                                        textAnchor="end"
                                        fill="#64756b"
                                        fontSize="10"
                                    >
                                        {formatMoney(
                                            maximum * (1 - row / 3),
                                            true,
                                        )}
                                    </text>
                                </g>
                            ))}
                            {buckets.map((bucket, index) => {
                                const width = 530 / months
                                const height = (bucket.value / maximum) * 144
                                return (
                                    <g key={bucket.key}>
                                        <rect
                                            x={72 + index * width + width * 0.2}
                                            y={174 - height}
                                            width={width * 0.5}
                                            height={Math.max(height, 2)}
                                            rx="5"
                                            fill={
                                                index === buckets.length - 1
                                                    ? '#146c52'
                                                    : '#c0e1d3'
                                            }
                                        />
                                        <text
                                            x={
                                                72 +
                                                index * width +
                                                width * 0.45
                                            }
                                            y="204"
                                            textAnchor="middle"
                                            fill="#68786f"
                                            fontSize="11"
                                        >
                                            {bucket.label}
                                        </text>
                                    </g>
                                )
                            })}
                        </svg>
                        <p className="text-xs text-slate-400">
                            Based on deal records. Demo reference date:{' '}
                            {formatDate(data.today)}.
                        </p>
                    </div>
                </section>
                <section className={surfaceClass}>
                    <SectionHeading
                        title="Your pipeline"
                        detail="A clear view of what's next"
                        actions={
                            <Link
                                to="/pipeline"
                                className="inline-flex items-center gap-1 text-xs font-semibold text-emerald-800"
                            >
                                View board{' '}
                                <ArrowUpRight size={14} aria-hidden="true" />
                            </Link>
                        }
                    />
                    <div className="space-y-5 p-5">
                        {data.options.dealStages
                            .filter((stage) => !stage.isClosed)
                            .map((stage, index) => {
                                const deals = openDeals.filter(
                                    (deal) => deal.stage === stage.value,
                                )
                                const value = deals.reduce(
                                    (sum, deal) => sum + deal.value,
                                    0,
                                )
                                return (
                                    <div key={stage.value}>
                                        <div className="mb-2 flex items-center justify-between text-sm">
                                            <span className="flex items-center gap-2">
                                                <span
                                                    className={`h-2 w-2 rounded-full ${['bg-slate-400', 'bg-blue-400', 'bg-amber-400', 'bg-emerald-600'][index]}`}
                                                    aria-hidden="true"
                                                />
                                                {stage.label}
                                                <span className="text-xs text-slate-400">
                                                    {deals.length}
                                                </span>
                                            </span>
                                            <span className="font-semibold text-slate-700">
                                                {formatMoney(value, true)}
                                            </span>
                                        </div>
                                        <div className="h-1.5 overflow-hidden rounded-full bg-slate-100">
                                            <div
                                                className="h-full rounded-full bg-emerald-600/70"
                                                style={{
                                                    width: `${openDeals.length ? (deals.length / openDeals.length) * 100 : 0}%`,
                                                }}
                                            />
                                        </div>
                                    </div>
                                )
                            })}
                        <div className="rounded-lg bg-emerald-50 px-4 py-3">
                            <p className="text-xs text-emerald-800">
                                Weighted pipeline
                            </p>
                            <p className="mt-1 text-xl font-semibold text-emerald-950">
                                {formatMoney(
                                    openDeals.reduce(
                                        (sum, deal) =>
                                            sum +
                                            (deal.value * deal.probability) /
                                                100,
                                        0,
                                    ),
                                    true,
                                )}
                            </p>
                            <p className="mt-1 text-xs text-emerald-700">
                                Deal value × recorded probability
                            </p>
                        </div>
                    </div>
                </section>
            </div>
            <div className="grid gap-6 xl:grid-cols-2">
                <section className={surfaceClass}>
                    <SectionHeading
                        title="Make the next move"
                        detail="Your earliest open tasks"
                        actions={
                            <Button variant="ghost" onClick={() => editTask()}>
                                Add task
                            </Button>
                        }
                    />
                    {nextTasks.length ? (
                        <ul className="divide-y divide-slate-100">
                            {nextTasks.map((task) => {
                                const contact = data.contacts.find(
                                    (item) => item.id === task.contactId,
                                )
                                return (
                                    <li
                                        key={task.id}
                                        className="flex items-start gap-3 px-5 py-4"
                                    >
                                        <button
                                            type="button"
                                            disabled={saving !== null}
                                            aria-label={`Complete ${task.title}`}
                                            onClick={async () => {
                                                setSaving(task.id)
                                                try {
                                                    await saveTask(
                                                        {
                                                            ...task,
                                                            completed: true,
                                                        },
                                                        task,
                                                    )
                                                } finally {
                                                    setSaving(null)
                                                }
                                            }}
                                            className="mt-0.5 flex h-5 w-5 shrink-0 items-center justify-center rounded border border-slate-300 text-transparent transition hover:border-emerald-700 hover:text-emerald-700 focus-visible:text-emerald-700 disabled:opacity-50"
                                        >
                                            <Check size={14} />
                                        </button>
                                        <div className="min-w-0 flex-1">
                                            <button
                                                type="button"
                                                onClick={() => editTask(task)}
                                                className="text-left text-sm font-medium text-slate-800 hover:text-emerald-800"
                                            >
                                                {task.title}
                                            </button>
                                            <p className="mt-1 text-xs text-slate-500">
                                                {contact?.name ??
                                                    'Workspace task'}{' '}
                                                · {task.type}
                                            </p>
                                        </div>
                                        <Badge
                                            tone={
                                                dateKey(task.dueDate) < today
                                                    ? 'rose'
                                                    : 'slate'
                                            }
                                        >
                                            {dateKey(task.dueDate) === today
                                                ? 'Today'
                                                : formatDate(task.dueDate)}
                                        </Badge>
                                    </li>
                                )
                            })}
                        </ul>
                    ) : (
                        <div className="p-5">
                            <EmptyState
                                title="A clear to-do list"
                                description="Add your next follow-up when you're ready."
                            />
                        </div>
                    )}
                    <Link
                        to="/tasks"
                        className="flex items-center justify-center gap-2 border-t border-slate-100 py-3 text-xs font-semibold text-emerald-800"
                    >
                        View all tasks{' '}
                        <ArrowUpRight size={14} aria-hidden="true" />
                    </Link>
                </section>
                <section className={surfaceClass}>
                    <SectionHeading
                        title="The latest conversations"
                        detail="Activity from the seeded workspace"
                    />
                    {activities.length ? (
                        <ul className="divide-y divide-slate-100">
                            {activities.map((activity) => {
                                const member = data.members.find(
                                    (item) => item.id === activity.ownerId,
                                )
                                const contact = data.contacts.find(
                                    (item) => item.id === activity.contactId,
                                )
                                const company = data.companies.find(
                                    (item) => item.id === activity.companyId,
                                )
                                return (
                                    <li
                                        key={activity.id}
                                        className="flex gap-3 px-5 py-4"
                                    >
                                        <span className="mt-0.5 flex h-8 w-8 shrink-0 items-center justify-center rounded-full bg-slate-50 text-slate-500">
                                            <ActivityIcon
                                                size={15}
                                                aria-hidden="true"
                                            />
                                        </span>
                                        <div className="min-w-0 flex-1">
                                            <p className="text-sm font-medium text-slate-800">
                                                {activity.title}
                                            </p>
                                            <p className="mt-1 text-xs leading-5 text-slate-500">
                                                {activity.detail}
                                            </p>
                                            <div className="mt-2 flex flex-wrap items-center gap-2 text-xs text-slate-400">
                                                {contact ? (
                                                    <button
                                                        type="button"
                                                        className="text-emerald-800 hover:underline"
                                                        onClick={() =>
                                                            showContact(contact)
                                                        }
                                                    >
                                                        {contact.name}
                                                    </button>
                                                ) : company ? (
                                                    <button
                                                        type="button"
                                                        className="text-emerald-800 hover:underline"
                                                        onClick={() =>
                                                            showCompany(company)
                                                        }
                                                    >
                                                        {company.name}
                                                    </button>
                                                ) : null}
                                                <span>
                                                    {formatDate(activity.date)}
                                                </span>
                                                {member && (
                                                    <span>· {member.name}</span>
                                                )}
                                            </div>
                                        </div>
                                        {member && (
                                            <Avatar
                                                name={member.name}
                                                size="sm"
                                            />
                                        )}
                                    </li>
                                )
                            })}
                        </ul>
                    ) : (
                        <div className="p-5">
                            <EmptyState
                                title="No activity yet"
                                description="Your workspace activity will appear here."
                            />
                        </div>
                    )}
                </section>
            </div>
        </div>
    )
}
