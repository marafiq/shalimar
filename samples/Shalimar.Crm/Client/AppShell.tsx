import { useEffect, useRef, useState, type ReactNode } from 'react'
import { Link, useRouterState } from '@tanstack/react-router'
import { paths } from '@generated/shalimar-paths.g'
import {
    Activity,
    ArrowRight,
    ArrowUpRight,
    Bell,
    BookOpen,
    BriefcaseBusiness,
    Building2,
    Check,
    ChevronDown,
    ChevronRight,
    CircleHelp,
    Command,
    LayoutDashboard,
    Leaf,
    ListTodo,
    Menu,
    Search,
    Settings2,
    ShieldCheck,
    Sparkles,
    Users,
    X,
    ChartNoAxesCombined,
} from 'lucide-react'
import { useCrm, usePreferences, type CrmTask } from './store'
import { Modal, useEditor, useNativeDialog } from './forms'
import { Avatar, Badge, Button, EmptyState, formatDate } from './ui'

const workspaceNavigation = [
    { label: 'Overview', to: paths.dashboardProps(), icon: LayoutDashboard },
    { label: 'Contacts', to: paths.contactsProps(), icon: Users },
    { label: 'Companies', to: paths.companiesProps(), icon: Building2 },
    { label: 'Pipeline', to: paths.pipelineProps(), icon: BriefcaseBusiness },
    { label: 'Tasks', to: paths.tasksProps(), icon: ListTodo },
]
const insightNavigation = [
    { label: 'Reports', to: paths.reportsProps(), icon: ChartNoAxesCombined },
    { label: 'Settings', to: paths.settingsProps(), icon: Settings2 },
]

export function AppShell({ children }: { children: ReactNode }) {
    const { data, saveTask, feedback } = useCrm()
    const { preferences } = usePreferences()
    const { showContact, showCompany, editDeal, editTask } = useEditor()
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
    const searchText = query.trim().toLocaleLowerCase()
    const foundContacts = data.contacts.filter(
        (contact) =>
            !searchText ||
            `${contact.name} ${contact.email} ${contact.role}`
                .toLocaleLowerCase()
                .includes(searchText),
    )
    const foundCompanies = data.companies.filter(
        (company) =>
            !searchText ||
            `${company.name} ${company.industry} ${company.location}`
                .toLocaleLowerCase()
                .includes(searchText),
    )
    const foundDeals = data.deals.filter(
        (deal) =>
            !searchText ||
            `${deal.name} ${data.companies.find((company) => company.id === deal.companyId)?.name ?? ''}`
                .toLocaleLowerCase()
                .includes(searchText),
    )
    const foundCount =
        foundContacts.length + foundCompanies.length + foundDeals.length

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
            if (!(await saveTask({ ...task, completed: true }, task)))
                setTaskFailed(true)
        } finally {
            setSavingTask(null)
        }
    }
    function navigation(close: () => void) {
        return (
            <>
                <Link
                    to={paths.dashboardProps()}
                    onClick={close}
                    className="crm-brand"
                    aria-label="Shalimar CRM overview"
                >
                    <span className="brand-mark">
                        <Leaf size={21} strokeWidth={1.8} aria-hidden="true" />
                    </span>
                    <span>
                        shalimar<span className="brand-product">CRM</span>
                    </span>
                </Link>
                <button
                    type="button"
                    className="workspace-button"
                    onClick={() => openOverlay('workspace')}
                    aria-label="Workspace details"
                >
                    <span className="workspace-mark">
                        {preferences.workspaceName
                            .trim()
                            .slice(0, 1)
                            .toUpperCase() || 'A'}
                    </span>
                    <span className="min-w-0 flex-1 text-left">
                        <span className="block truncate text-[13px] font-semibold text-slate-800">
                            {preferences.workspaceName}
                        </span>
                        <span className="mt-0.5 block text-[11px] text-slate-400">
                            Demo workspace
                        </span>
                    </span>
                    <ChevronDown
                        size={15}
                        className="text-slate-400"
                        aria-hidden="true"
                    />
                </button>
                <nav
                    className="sidebar-navigation"
                    aria-label="Main navigation"
                >
                    <p className="nav-section-label">Workspace</p>
                    {workspaceNavigation.map((item) => (
                        <Link
                            key={item.to}
                            to={item.to}
                            onClick={close}
                            className={`nav-item ${pathname === item.to ? 'nav-item-active' : ''}`}
                            aria-current={
                                pathname === item.to ? 'page' : undefined
                            }
                        >
                            <item.icon
                                size={18}
                                strokeWidth={1.7}
                                aria-hidden="true"
                            />
                            <span>{item.label}</span>
                            {item.to === paths.tasksProps() &&
                                dueTasks.length > 0 && (
                                    <span className="nav-count">
                                        {dueTasks.length}
                                    </span>
                                )}
                        </Link>
                    ))}
                    <p className="nav-section-label mt-7">Insights</p>
                    {insightNavigation.map((item) => (
                        <Link
                            key={item.to}
                            to={item.to}
                            onClick={close}
                            className={`nav-item ${pathname === item.to ? 'nav-item-active' : ''}`}
                            aria-current={
                                pathname === item.to ? 'page' : undefined
                            }
                        >
                            <item.icon
                                size={18}
                                strokeWidth={1.7}
                                aria-hidden="true"
                            />
                            <span>{item.label}</span>
                        </Link>
                    ))}
                </nav>
                <div className="sidebar-bottom">
                    <div className="demo-card">
                        <span className="demo-card-label">
                            <span className="h-1.5 w-1.5 rounded-full bg-emerald-600" />
                            Live demo
                        </span>
                        <p className="mt-2 text-sm font-semibold text-emerald-950">
                            Make it your own.
                        </p>
                        <p className="mt-2 text-xs leading-5 text-emerald-800/80">
                            Explore freely. Changes stay in this browser.
                        </p>
                        <button
                            type="button"
                            onClick={() => openOverlay('help')}
                            className="mt-3 inline-flex items-center gap-1 text-xs font-semibold text-emerald-800"
                        >
                            About this demo{' '}
                            <ArrowUpRight size={13} aria-hidden="true" />
                        </button>
                    </div>
                    <button
                        type="button"
                        className="sidebar-help"
                        onClick={() => openOverlay('help')}
                    >
                        <CircleHelp size={17} aria-hidden="true" />
                        <span>A little help</span>
                    </button>
                </div>
            </>
        )
    }
    return (
        <div className="crm-app">
            <a href="#main-content" className="skip-link">
                Skip to content
            </a>
            <aside className="desktop-sidebar">{navigation(() => {})}</aside>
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
                    {navigation(() => setMobileOpen(false))}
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
            {overlay === 'search' && (
                <Modal
                    title="Search your workspace"
                    close={() => setOverlay(null)}
                    wide
                >
                    <div className="border-b border-slate-100 px-5">
                        <div className="flex items-center gap-3">
                            <Search
                                size={20}
                                className="shrink-0 text-slate-400"
                                aria-hidden="true"
                            />
                            <input
                                type="search"
                                autoFocus
                                className="search-field"
                                aria-label="Global search"
                                value={query}
                                onChange={(event) =>
                                    setQuery(event.target.value)
                                }
                                placeholder="A person, company, or opportunity…"
                            />
                        </div>
                    </div>
                    <div className="search-results">
                        <p
                            className="px-1 pb-3 text-xs text-slate-400"
                            aria-live="polite"
                        >
                            {searchText
                                ? `${foundCount} matching records · up to 5 shown per section`
                                : 'Quick access · start typing to find a specific record'}
                        </p>
                        {foundContacts.length > 0 && (
                            <section aria-label="Contact search results">
                                <h3 className="search-group-heading">
                                    Contacts <span>{foundContacts.length}</span>
                                </h3>
                                {foundContacts.slice(0, 5).map((contact) => (
                                    <button
                                        type="button"
                                        className="search-result"
                                        key={contact.id}
                                        onClick={() => {
                                            setOverlay(null)
                                            showContact(contact)
                                        }}
                                    >
                                        <Avatar name={contact.name} size="sm" />
                                        <span className="min-w-0 flex-1 text-left">
                                            <span className="block text-sm font-medium">
                                                {contact.name}
                                            </span>
                                            <span className="block truncate text-xs text-slate-400">
                                                {contact.email}
                                            </span>
                                        </span>
                                        <ArrowUpRight
                                            size={14}
                                            className="text-slate-400"
                                            aria-hidden="true"
                                        />
                                    </button>
                                ))}
                            </section>
                        )}
                        {foundCompanies.length > 0 && (
                            <section aria-label="Company search results">
                                <h3 className="search-group-heading">
                                    Companies{' '}
                                    <span>{foundCompanies.length}</span>
                                </h3>
                                {foundCompanies.slice(0, 5).map((company) => (
                                    <button
                                        type="button"
                                        className="search-result"
                                        key={company.id}
                                        onClick={() => {
                                            setOverlay(null)
                                            showCompany(company)
                                        }}
                                    >
                                        <span className="search-result-icon">
                                            <Building2
                                                size={17}
                                                aria-hidden="true"
                                            />
                                        </span>
                                        <span className="min-w-0 flex-1 text-left">
                                            <span className="block text-sm font-medium">
                                                {company.name}
                                            </span>
                                            <span className="block truncate text-xs text-slate-400">
                                                {company.industry} ·{' '}
                                                {company.location}
                                            </span>
                                        </span>
                                        <ArrowUpRight
                                            size={14}
                                            className="text-slate-400"
                                            aria-hidden="true"
                                        />
                                    </button>
                                ))}
                            </section>
                        )}
                        {foundDeals.length > 0 && (
                            <section aria-label="Deal search results">
                                <h3 className="search-group-heading">
                                    Deals <span>{foundDeals.length}</span>
                                </h3>
                                {foundDeals.slice(0, 5).map((deal) => (
                                    <button
                                        type="button"
                                        className="search-result"
                                        key={deal.id}
                                        onClick={() => {
                                            setOverlay(null)
                                            editDeal(deal)
                                        }}
                                    >
                                        <span className="search-result-icon">
                                            <BriefcaseBusiness
                                                size={17}
                                                aria-hidden="true"
                                            />
                                        </span>
                                        <span className="min-w-0 flex-1 text-left">
                                            <span className="block text-sm font-medium">
                                                {deal.name}
                                            </span>
                                            <span className="block text-xs text-slate-400">
                                                {
                                                    data.options.dealStages.find(
                                                        (stage) =>
                                                            stage.value ===
                                                            deal.stage,
                                                    )?.label
                                                }
                                            </span>
                                        </span>
                                        <ArrowUpRight
                                            size={14}
                                            className="text-slate-400"
                                            aria-hidden="true"
                                        />
                                    </button>
                                ))}
                            </section>
                        )}
                        {foundCount === 0 && (
                            <EmptyState
                                title="No matching records"
                                description="Try a name, email, company, or deal title."
                            />
                        )}
                    </div>
                    <div className="dialog-footer text-xs text-slate-400">
                        <span>
                            <kbd>Tab</kbd> to browse results
                        </span>
                        <span className="ml-auto">
                            <kbd>Esc</kbd> to close
                        </span>
                    </div>
                </Modal>
            )}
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
