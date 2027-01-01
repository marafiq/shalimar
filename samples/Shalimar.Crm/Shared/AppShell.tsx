import { SearchDialog } from './layout/SearchDialog'
import { WorkspaceNavigation, workspaceNavigation, insightNavigation } from './layout/WorkspaceNavigation'
import { useEffect, useRef, useState, type ReactNode } from 'react'
import { Link, useRouterState } from '@tanstack/react-router'
import { paths } from '@generated/shalimar-paths.g'
import {
    Activity,
    ArrowRight,
    ArrowUpRight,
    Bell,
    BookOpen,
    Check,
    ChevronRight,
    Command,
    Menu,
    Search,
    ShieldCheck,
    Sparkles,
    Users,
    X,
} from 'lucide-react'
import { useCrm, usePreferences, type CrmTask } from './store'
import { Modal, useEditor, useNativeDialog } from './editor'
import { Avatar, Badge, Button, EmptyState, formatDate } from './ui'

export function AppShell({ children }: { children: ReactNode }) {
    const { data, saveTask, feedback } = useCrm()
    const { preferences } = usePreferences()
    const { editTask } = useEditor()
    const pathname = useRouterState({
        select: (state) => state.location.pathname,
    })
    const [overlay, setOverlay] = useState<
        'search' | 'notifications' | 'help' | 'workspace' | null
    >(null)
    const [mobileOpen, setMobileOpen] = useState(false)
    const [query, setQuery] = useState('')
    const [savingTask, setSavingTask] = useState<CrmTask['id'] | null>(null)
    const [taskFailed, setTaskFailed] = useState(false)
    const navigationDialog = useRef<HTMLDialogElement>(null)
    const activePage =
        [...workspaceNavigation, ...insightNavigation].find(
            (item) => item.to === pathname,
        )?.label ?? 'Workspace'
    const dueTasks = data.tasks
        .filter((task) => !task.completed && task.dueDate <= data.today)
        .sort((a, b) => a.dueDate.localeCompare(b.dueDate))

    useEffect(() => {
        function keyboard(event: KeyboardEvent) {
            if (
                (event.metaKey || event.ctrlKey) &&
                event.key.toLowerCase() === 'k'
            ) {
                event.preventDefault()
                if (!document.querySelector('dialog[open]'))
                    setOverlay('search')
            }
        }
        window.addEventListener('keydown', keyboard)
        return () => window.removeEventListener('keydown', keyboard)
    }, [])
    useNativeDialog(navigationDialog, mobileOpen)
    useEffect(() => {
        const media = window.matchMedia('(min-width: 1024px)')
        const closeOnDesktop = () => {
            if (media.matches) setMobileOpen(false)
        }
        media.addEventListener('change', closeOnDesktop)
        return () => media.removeEventListener('change', closeOnDesktop)
    }, [])
    function openOverlay(value: NonNullable<typeof overlay>) {
        setMobileOpen(false)
        setTaskFailed(false)
        setOverlay(value)
    }
    async function completeTask(task: CrmTask) {
        setSavingTask(task.id)
        setTaskFailed(false)
        try {
            if ((await saveTask({ ...task, completed: true }, task)).kind !== 'success')
                setTaskFailed(true)
        } finally {
            setSavingTask(null)
        }
    }
    return (
        <div className="crm-app">
            <a href="#main-content" className="skip-link">
                Skip to content
            </a>
            <aside className="desktop-sidebar"><WorkspaceNavigation close={() => {}} openOverlay={openOverlay} pathname={pathname} workspaceName={preferences.workspaceName} dueTaskCount={dueTasks.length} /></aside>
            {mobileOpen && (
                <dialog
                    ref={navigationDialog}
                    className="mobile-navigation-dialog"
                    aria-label="Main navigation"
                    onCancel={(event) => {
                        event.preventDefault()
                        setMobileOpen(false)
                    }}
                    onClick={(event) => {
                        if (event.target === event.currentTarget) {
                            const bounds =
                                event.currentTarget.getBoundingClientRect()
                            if (
                                event.clientX > bounds.right ||
                                event.clientY > bounds.bottom
                            )
                                setMobileOpen(false)
                        }
                    }}
                >
                    <button
                        type="button"
                        aria-label="Close navigation"
                        onClick={() => setMobileOpen(false)}
                        className="mobile-navigation-close icon-button"
                    >
                        <X size={19} />
                    </button>
                    <WorkspaceNavigation close={() => setMobileOpen(false)} openOverlay={openOverlay} pathname={pathname} workspaceName={preferences.workspaceName} dueTaskCount={dueTasks.length} />
                </dialog>
            )}
            <div className="crm-main-column">
                <header className="topbar">
                    <div className="flex min-w-0 items-center gap-3">
                        <button
                            type="button"
                            className="icon-button mobile-navigation-toggle"
                            aria-label="Open navigation"
                            aria-haspopup="dialog"
                            onClick={() => setMobileOpen(true)}
                        >
                            <Menu size={21} />
                        </button>
                        <div className="breadcrumb">
                            <span className="hidden text-slate-400 sm:inline">
                                Workspace
                            </span>
                            <ChevronRight
                                size={13}
                                className="hidden text-slate-300 sm:inline"
                                aria-hidden="true"
                            />
                            <span className="truncate font-medium text-slate-700">
                                {activePage}
                            </span>
                        </div>
                    </div>
                    <div className="flex items-center gap-2 sm:gap-4">
                        <button
                            type="button"
                            className="topbar-search"
                            onClick={() => openOverlay('search')}
                            aria-label="Search workspace"
                            aria-haspopup="dialog"
                        >
                            <Search size={17} aria-hidden="true" />
                            <span className="hidden md:inline">
                                Search anything…
                            </span>
                            <span className="search-shortcut hidden md:inline-flex">
                                <Command size={10} aria-hidden="true" /> K
                            </span>
                        </button>
                        <span className="hidden h-6 w-px bg-slate-200 sm:block" />
                        <button
                            type="button"
                            className="icon-button relative"
                            onClick={() => openOverlay('notifications')}
                            aria-label={`Notifications, ${dueTasks.length} due tasks`}
                            aria-haspopup="dialog"
                        >
                            <Bell size={19} />
                            {dueTasks.length > 0 && (
                                <span
                                    className="notification-dot"
                                    aria-hidden="true"
                                />
                            )}
                        </button>
                        <Link
                            to={paths.settingsProps()}
                            aria-label="Open profile settings"
                            className="profile-link"
                        >
                            <Avatar name={preferences.displayName} size="sm" />
                            <span className="hidden text-xs font-medium text-slate-600 xl:inline">
                                {preferences.displayName}
                            </span>
                        </Link>
                    </div>
                </header>
                <main id="main-content" className="crm-main" tabIndex={-1}>
                    {children}
                </main>
                <footer className="crm-footer">
                    <p>Thoughtful relationships. Meaningful progress.</p>
                    <a
                        href="https://github.com/marafiq/shalimar"
                        target="_blank"
                        rel="noreferrer"
                        className="inline-flex items-center gap-1.5"
                    >
                        Built with Shalimar{' '}
                        <ArrowUpRight size={12} aria-hidden="true" />
                    </a>
                </footer>
            </div>
            {overlay === 'search' && <SearchDialog query={query} setQuery={setQuery} close={() => setOverlay(null)} />}
            {overlay === 'notifications' && (
                <Modal
                    title="Your follow-up list"
                    close={() => setOverlay(null)}
                >
                    <div className="px-6 pb-2 pt-4">
                        <p className="text-sm text-slate-500">
                            {dueTasks.length} open tasks due on or before{' '}
                            {formatDate(data.today)}.
                        </p>
                        <p className="mt-1 text-xs text-slate-400">
                            Based on the demo reference date, across all owners.
                        </p>
                    </div>
                    {taskFailed && (
                        <p
                            role="alert"
                            className="mx-6 mt-3 rounded-lg bg-rose-50 p-3 text-sm text-rose-800"
                        >
                            {feedback || 'The task could not be updated.'}
                        </p>
                    )}
                    {dueTasks.length ? (
                        <ul className="divide-y divide-slate-100 px-6">
                            {dueTasks.slice(0, 10).map((task) => (
                                <li
                                    key={task.id}
                                    className="flex items-start gap-3 py-4"
                                >
                                    <button
                                        type="button"
                                        disabled={savingTask !== null}
                                        onClick={() => void completeTask(task)}
                                        aria-label={`Complete ${task.title}`}
                                        className="mt-0.5 flex h-5 w-5 shrink-0 items-center justify-center rounded border border-slate-300 text-slate-300 hover:border-emerald-700 hover:text-emerald-700 disabled:opacity-50"
                                    >
                                        <Check size={13} />
                                    </button>
                                    <div className="min-w-0 flex-1">
                                        <button
                                            type="button"
                                            onClick={() => {
                                                setOverlay(null)
                                                editTask(task)
                                            }}
                                            className="text-left text-sm font-medium text-slate-800 hover:text-emerald-800"
                                        >
                                            {task.title}
                                        </button>
                                        <p className="mt-1 text-xs text-slate-400">
                                            {
                                                data.members.find(
                                                    (member) =>
                                                        member.id ===
                                                        task.ownerId,
                                                )?.name
                                            }
                                        </p>
                                    </div>
                                    <Badge
                                        tone={
                                            task.dueDate < data.today
                                                ? 'rose'
                                                : 'emerald'
                                        }
                                    >
                                        {task.dueDate === data.today
                                            ? 'Today'
                                            : formatDate(task.dueDate)}
                                    </Badge>
                                </li>
                            ))}
                        </ul>
                    ) : (
                        <EmptyState
                            title="You're all caught up"
                            description="No open tasks are due yet. A good moment to plan your next conversation."
                        />
                    )}
                    <div className="dialog-footer">
                        <Link
                            to={paths.tasksProps()}
                            onClick={() => setOverlay(null)}
                            className="btn btn-primary"
                        >
                            View all tasks{' '}
                            <ArrowRight size={15} aria-hidden="true" />
                        </Link>
                    </div>
                </Modal>
            )}
            {overlay === 'workspace' && (
                <Modal title="Your workspace" close={() => setOverlay(null)}>
                    <div className="space-y-5 p-6">
                        <div className="flex items-center gap-4">
                            <span className="workspace-mark h-14 w-14 text-xl">
                                {preferences.workspaceName
                                    .trim()
                                    .slice(0, 1)
                                    .toUpperCase()}
                            </span>
                            <div>
                                <h3 className="text-lg font-semibold">
                                    {preferences.workspaceName}
                                </h3>
                                <p className="mt-1 text-sm text-slate-500">
                                    A personal browser-local demo
                                </p>
                            </div>
                        </div>
                        <div className="grid grid-cols-3 gap-3 rounded-xl bg-slate-50 p-4 text-center">
                            {[
                                {
                                    label: 'Contacts',
                                    value: data.contacts.length,
                                },
                                {
                                    label: 'Companies',
                                    value: data.companies.length,
                                },
                                { label: 'Deals', value: data.deals.length },
                            ].map((item) => (
                                <div key={item.label}>
                                    <p className="text-xl font-semibold">
                                        {item.value}
                                    </p>
                                    <p className="mt-1 text-xs text-slate-500">
                                        {item.label}
                                    </p>
                                </div>
                            ))}
                        </div>
                        <p className="text-sm leading-6 text-slate-500">
                            This demo has one workspace. Rename it in settings,
                            try the sample workflows, and reset your local data
                            whenever you want a fresh start.
                        </p>
                    </div>
                    <div className="dialog-footer">
                        <Link
                            to={paths.settingsProps()}
                            onClick={() => setOverlay(null)}
                            className="btn btn-primary"
                        >
                            Workspace settings{' '}
                            <ArrowRight size={15} aria-hidden="true" />
                        </Link>
                    </div>
                </Modal>
            )}
            {overlay === 'help' && (
                <Modal
                    title="A little room to explore"
                    close={() => setOverlay(null)}
                >
                    <div className="space-y-5 p-6">
                        <div className="flex h-12 w-12 items-center justify-center rounded-xl bg-emerald-50 text-emerald-700">
                            <Sparkles size={25} aria-hidden="true" />
                        </div>
                        <p className="text-sm leading-6 text-slate-600">
                            Welcome to Shalimar CRM, a working showcase for
                            thoughtful customer relationships. Everything here
                            is fictional. Your changes belong to this browser.
                        </p>
                        <div className="space-y-4">
                            {[
                                {
                                    icon: Users,
                                    title: 'Start with a relationship',
                                    description:
                                        'Open a contact, add a note, or create someone new.',
                                },
                                {
                                    icon: Activity,
                                    title: 'Move an opportunity forward',
                                    description:
                                        'Change a deal stage, complete a task, and watch your reports respond.',
                                },
                                {
                                    icon: ShieldCheck,
                                    title: 'Explore with confidence',
                                    description:
                                        'Forms validate your changes. There is no shared database or email sending.',
                                },
                                {
                                    icon: BookOpen,
                                    title: 'Begin again when you like',
                                    description:
                                        'Export your records or restore the sample workspace in Settings.',
                                },
                            ].map((item) => (
                                <div key={item.title} className="flex gap-3">
                                    <item.icon
                                        size={18}
                                        className="mt-0.5 shrink-0 text-emerald-700"
                                        aria-hidden="true"
                                    />
                                    <div>
                                        <h3 className="text-sm font-semibold text-slate-700">
                                            {item.title}
                                        </h3>
                                        <p className="mt-1 text-xs leading-5 text-slate-500">
                                            {item.description}
                                        </p>
                                    </div>
                                </div>
                            ))}
                        </div>
                    </div>
                    <div className="dialog-footer">
                        <a
                            href="https://github.com/marafiq/shalimar"
                            target="_blank"
                            rel="noreferrer"
                            className="btn btn-secondary"
                        >
                            Explore Shalimar{' '}
                            <ArrowUpRight size={14} aria-hidden="true" />
                        </a>
                        <Button
                            variant="primary"
                            onClick={() => setOverlay(null)}
                        >
                            Let's explore
                        </Button>
                    </div>
                </Modal>
            )}
        </div>
    )
}
