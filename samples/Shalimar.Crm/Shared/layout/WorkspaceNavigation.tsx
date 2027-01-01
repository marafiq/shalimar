import { Link } from '@tanstack/react-router'
import { paths } from '@generated/shalimar-paths.g'
import { ArrowUpRight, BriefcaseBusiness, Building2, ChartNoAxesCombined, ChevronDown, CircleHelp, LayoutDashboard, Leaf, ListTodo, Settings2, Users } from 'lucide-react'

export const workspaceNavigation = [
    { label: 'Overview', to: paths.dashboardProps(), icon: LayoutDashboard },
    { label: 'Contacts', to: paths.contactsProps(), icon: Users },
    { label: 'Companies', to: paths.companiesProps(), icon: Building2 },
    { label: 'Pipeline', to: paths.pipelineProps(), icon: BriefcaseBusiness },
    { label: 'Tasks', to: paths.tasksProps(), icon: ListTodo },
]
export const insightNavigation = [
    { label: 'Reports', to: paths.reportsProps(), icon: ChartNoAxesCombined },
    { label: 'Settings', to: paths.settingsProps(), icon: Settings2 },
]

export function WorkspaceNavigation({ close, openOverlay, pathname, workspaceName, dueTaskCount }: { close: () => void; openOverlay: (value: 'help' | 'workspace') => void; pathname: string; workspaceName: string; dueTaskCount: number }) {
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
                        {workspaceName
                            .trim()
                            .slice(0, 1)
                            .toUpperCase() || 'A'}
                    </span>
                    <span className="min-w-0 flex-1 text-left">
                        <span className="block truncate text-[13px] font-semibold text-slate-800">
                            {workspaceName}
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
                                dueTaskCount > 0 && (
                                    <span className="nav-count">
                                        {dueTaskCount}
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
