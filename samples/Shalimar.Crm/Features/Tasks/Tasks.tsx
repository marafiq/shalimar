import { useState } from 'react'
import {
    CalendarDays,
    CheckCircle2,
    Clock3,
    Download,
    Mail,
    Pencil,
    Phone,
    Plus,
    RotateCw,
    Trash2,
    Users,
} from 'lucide-react'
import { useCrm, usePreferences, type CrmTask, type TeamMember } from '../../Shared/store'
import { useEditor } from '../../Shared/editor'
import {
    Avatar,
    Badge,
    Button,
    EmptyState,
    PageHeading,
    exportCsv,
    formatDate,
} from '../../Shared/ui'
import {
    dateKey,
    SearchInput,
    ChoiceFilter,
    statusTone,
    surfaceClass,
} from '../../Shared/view-utils'

type TaskFilter = 'open' | 'overdue' | 'today' | 'completed' | 'week' | 'all'
export default function Tasks() {
    const { data, saveTask, removeTask, notify } = useCrm()
    const { editTask, showContact } = useEditor()
    const { preferences } = usePreferences()
    const [filter, setFilter] = useState<TaskFilter>('open')
    const [search, setSearch] = useState('')
    const [owner, setOwner] = useState<TeamMember['id'] | null>(null)
    const [priority, setPriority] = useState<CrmTask['priority'] | null>(null)
    const [kind, setKind] = useState<CrmTask['type'] | null>(null)
    const [saving, setSaving] = useState<CrmTask['id'] | null>(null)
    const today = dateKey(data.today)
    const weekStart = new Date(`${today}T00:00:00Z`)
    weekStart.setUTCDate(
        weekStart.getUTCDate() -
            ((weekStart.getUTCDay() -
                (preferences.weekStart === 'Monday' ? 1 : 0) +
                7) %
                7),
    )
    const weekEnd = new Date(weekStart)
    weekEnd.setUTCDate(weekEnd.getUTCDate() + 6)
    const inWeek = (task: CrmTask) =>
        !task.completed &&
        dateKey(task.dueDate) >= weekStart.toISOString().slice(0, 10) &&
        dateKey(task.dueDate) <= weekEnd.toISOString().slice(0, 10)
    const contactName = (id: CrmTask['contactId']) =>
        data.contacts.find((contact) => contact.id === id)?.name ?? ''
    const ownerName = (id: CrmTask['ownerId']) =>
        data.members.find((member) => member.id === id)?.name ?? 'Unassigned'
    const query = search.trim().toLocaleLowerCase()
    const isOverdue = (task: CrmTask) =>
        !task.completed && dateKey(task.dueDate) < today
    const tabs = [
        {
            key: 'open',
            label: 'Open',
            count: data.tasks.filter((task) => !task.completed).length,
        },
        {
            key: 'overdue',
            label: 'Overdue',
            count: data.tasks.filter(isOverdue).length,
        },
        {
            key: 'today',
            label: 'Today',
            count: data.tasks.filter(
                (task) => !task.completed && dateKey(task.dueDate) === today,
            ).length,
        },
        {
            key: 'completed',
            label: 'Completed',
            count: data.tasks.filter((task) => task.completed).length,
        },
        {
            key: 'week',
            label: 'This week',
            count: data.tasks.filter(inWeek).length,
        },
        { key: 'all', label: 'All tasks', count: data.tasks.length },
    ] satisfies { key: TaskFilter; label: string; count: number }[]
    const tasks = data.tasks
        .filter(
            (task) =>
                (filter === 'all' ||
                    (filter === 'week' && inWeek(task)) ||
                    (filter === 'open' && !task.completed) ||
                    (filter === 'completed' && task.completed) ||
                    (filter === 'overdue' && isOverdue(task)) ||
                    (filter === 'today' &&
                        !task.completed &&
                        dateKey(task.dueDate) === today)) &&
                (owner === null || task.ownerId === owner) &&
                (priority === null || task.priority === priority) &&
                (kind === null || task.type === kind) &&
                (!query ||
                    `${task.title} ${contactName(task.contactId)} ${task.type}`
                        .toLocaleLowerCase()
                        .includes(query)),
        )
        .sort(
            (a, b) =>
                Number(a.completed) - Number(b.completed) ||
                a.dueDate.localeCompare(b.dueDate) ||
                data.options.taskPriorities.findIndex(
                    (option) => option.value === b.priority,
                ) -
                    data.options.taskPriorities.findIndex(
                        (option) => option.value === a.priority,
                    ),
        )
    async function toggle(task: CrmTask) {
        setSaving(task.id)
        try {
            await saveTask({ ...task, completed: !task.completed }, task)
        } finally {
            setSaving(null)
        }
    }
    function clear() {
        setSearch('')
        setOwner(null)
        setPriority(null)
        setKind(null)
        setFilter('all')
    }
    function download() {
        exportCsv(
            'shalimar-tasks.csv',
            [
                'Task',
                'Type',
                'Priority',
                'Due date',
                'Contact',
                'Owner',
                'Completed',
            ],
            tasks.map((task) => [
                task.title,
                task.type,
                task.priority,
                task.dueDate,
                contactName(task.contactId),
                ownerName(task.ownerId),
                task.completed,
            ]),
        )
        notify(`Exported ${tasks.length} tasks`)
    }
    return (
        <div className="space-y-6">
            <PageHeading
                eyebrow="WORKSPACE"
                title="Tasks & follow-ups"
                description="Small actions. Stronger relationships. Keep the important ones moving."
                actions={
                    <>
                        <Button
                            variant="secondary"
                            disabled={!tasks.length}
                            onClick={download}
                        >
                            <Download size={16} aria-hidden="true" /> Export
                            tasks
                        </Button>
                        <Button variant="primary" onClick={() => editTask()}>
                            <Plus size={16} aria-hidden="true" /> New task
                        </Button>
                    </>
                }
            />
            <div className="grid gap-4 sm:grid-cols-3">
                <div className={`${surfaceClass} flex items-center gap-4 p-4`}>
                    <span className="rounded-lg bg-emerald-50 p-2.5 text-emerald-700">
                        <CalendarDays size={20} aria-hidden="true" />
                    </span>
                    <div>
                        <p className="text-xs text-slate-500">Due today</p>
                        <p className="mt-1 text-2xl font-semibold text-slate-800">
                            {tabs[2].count}
                        </p>
                    </div>
                </div>
                <div className={`${surfaceClass} flex items-center gap-4 p-4`}>
                    <span className="rounded-lg bg-rose-50 p-2.5 text-rose-500">
                        <Clock3 size={20} aria-hidden="true" />
                    </span>
                    <div>
                        <p className="text-xs text-slate-500">
                            Need a little attention
                        </p>
                        <p className="mt-1 text-2xl font-semibold text-slate-800">
                            {tabs[1].count}
                        </p>
                    </div>
                </div>
                <div className={`${surfaceClass} flex items-center gap-4 p-4`}>
                    <span className="rounded-lg bg-blue-50 p-2.5 text-blue-600">
                        <CheckCircle2 size={20} aria-hidden="true" />
                    </span>
                    <div>
                        <p className="text-xs text-slate-500">Completed</p>
                        <p className="mt-1 text-2xl font-semibold text-slate-800">
                            {tabs[3].count}
                        </p>
                    </div>
                </div>
            </div>
            <section className={surfaceClass} aria-label="Task list">
                <div
                    className="flex gap-1 overflow-x-auto border-b border-slate-100 px-4 pt-2"
                    aria-label="Task status filters"
                >
                    {tabs.map((tab) => (
                        <button
                            type="button"
                            key={tab.key}
                            onClick={() => setFilter(tab.key)}
                            aria-pressed={filter === tab.key}
                            className={`flex shrink-0 items-center gap-2 border-b-2 px-3 py-3 text-sm ${filter === tab.key ? 'border-emerald-700 font-semibold text-emerald-800' : 'border-transparent text-slate-500 hover:text-slate-800'}`}
                        >
                            {tab.label}
                            <span
                                className={`rounded px-1.5 py-0.5 text-[10px] ${filter === tab.key ? 'bg-emerald-50' : 'bg-slate-100'}`}
                            >
                                {tab.count}
                            </span>
                        </button>
                    ))}
                </div>
                <div className="flex flex-wrap gap-3 border-b border-slate-100 p-4">
                    <SearchInput
                        label="Search tasks"
                        value={search}
                        onChange={setSearch}
                        placeholder="Find a task or contact…"
                    />
                    <ChoiceFilter
                        label="Task owner"
                        value={owner}
                        onChange={setOwner}
                        options={data.members.map((member) => ({
                            value: member.id,
                            label: member.name,
                        }))}
                        allLabel="All owners"
                    />
                    <ChoiceFilter
                        label="Task priority"
                        value={priority}
                        onChange={setPriority}
                        options={data.options.taskPriorities}
                        allLabel="All priorities"
                    />
                    <ChoiceFilter
                        label="Task type"
                        value={kind}
                        onChange={setKind}
                        options={data.options.taskKinds}
                        allLabel="All types"
                    />
                </div>
                {tasks.length ? (
                    <ul className="divide-y divide-slate-100">
                        {tasks.map((task) => {
                            const contact = data.contacts.find(
                                (item) => item.id === task.contactId,
                            )
                            const Icon =
                                task.type === 'Call'
                                    ? Phone
                                    : task.type === 'Email'
                                      ? Mail
                                      : task.type === 'Meeting'
                                        ? Users
                                        : RotateCw
                            return (
                                <li
                                    key={task.id}
                                    className="flex flex-wrap items-start gap-3 px-5 py-4 transition hover:bg-emerald-50/20 sm:items-center"
                                >
                                    <input
                                        type="checkbox"
                                        className="mt-1 h-4 w-4 shrink-0 accent-emerald-700 sm:mt-0"
                                        checked={task.completed}
                                        disabled={saving !== null}
                                        onChange={() => void toggle(task)}
                                        aria-label={`${task.completed ? 'Reopen' : 'Complete'} ${task.title}`}
                                    />
                                    <span className="hidden rounded-lg bg-slate-50 p-2 text-slate-400 sm:inline-flex">
                                        <Icon size={17} aria-hidden="true" />
                                    </span>
                                    <div className="min-w-0 flex-1 basis-44">
                                        <button
                                            type="button"
                                            onClick={() => editTask(task)}
                                            className={`text-left text-sm font-medium ${task.completed ? 'text-slate-400 line-through' : 'text-slate-800 hover:text-emerald-800 hover:underline'}`}
                                        >
                                            {task.title}
                                        </button>
                                        <div className="mt-1.5 flex flex-wrap items-center gap-2 text-xs text-slate-400">
                                            <span>
                                                {
                                                    data.options.taskKinds.find(
                                                        (option) =>
                                                            option.value ===
                                                            task.type,
                                                    )?.label
                                                }
                                            </span>
                                            <span aria-hidden="true">·</span>
                                            {contact ? (
                                                <button
                                                    type="button"
                                                    onClick={() =>
                                                        showContact(contact)
                                                    }
                                                    className="text-slate-500 hover:text-emerald-800 hover:underline"
                                                >
                                                    {contact.name}
                                                </button>
                                            ) : (
                                                <span>Workspace task</span>
                                            )}
                                        </div>
                                    </div>
                                    <div className="flex flex-wrap items-center gap-3 pl-7 sm:pl-0">
                                        <Badge tone={statusTone(task.priority)}>
                                            {
                                                data.options.taskPriorities.find(
                                                    (option) =>
                                                        option.value ===
                                                        task.priority,
                                                )?.label
                                            }
                                        </Badge>
                                        <span
                                            className={`w-20 text-xs ${isOverdue(task) ? 'font-medium text-rose-600' : 'text-slate-500'}`}
                                        >
                                            {dateKey(task.dueDate) === today
                                                ? 'Today'
                                                : formatDate(task.dueDate)}
                                            {isOverdue(task) && (
                                                <span className="block text-[10px]">
                                                    Overdue
                                                </span>
                                            )}
                                        </span>
                                        <span title={ownerName(task.ownerId)}>
                                            <Avatar
                                                name={ownerName(task.ownerId)}
                                                size="sm"
                                            />
                                            <span className="sr-only">
                                                Assigned to{' '}
                                                {ownerName(task.ownerId)}
                                            </span>
                                        </span>
                                        <div className="flex gap-1">
                                            <Button
                                                variant="ghost"
                                                aria-label={`Edit ${task.title}`}
                                                onClick={() => editTask(task)}
                                            >
                                                <Pencil
                                                    size={15}
                                                    aria-hidden="true"
                                                />
                                            </Button>
                                            <Button
                                                variant="ghost"
                                                aria-label={`Delete ${task.title}`}
                                                onClick={() =>
                                                    removeTask(task.id)
                                                }
                                            >
                                                <Trash2
                                                    size={15}
                                                    aria-hidden="true"
                                                />
                                            </Button>
                                        </div>
                                    </div>
                                </li>
                            )
                        })}
                    </ul>
                ) : (
                    <div className="p-6">
                        <EmptyState
                            title={
                                filter === 'overdue'
                                    ? 'Nothing overdue. Nice work.'
                                    : 'No tasks to show'
                            }
                            description="Change your filters to see other tasks, or create a new follow-up."
                            action={
                                <Button variant="secondary" onClick={clear}>
                                    Show all tasks
                                </Button>
                            }
                        />
                    </div>
                )}
                <div className="flex flex-wrap justify-between gap-2 border-t border-slate-100 px-5 py-3 text-xs text-slate-400">
                    <p aria-live="polite">
                        {saving
                            ? 'Saving task…'
                            : `${tasks.length} matching tasks`}
                    </p>
                    <p>Today in this demo: {formatDate(data.today)}</p>
                </div>
            </section>
        </div>
    )
}
