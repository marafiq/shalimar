import { useState } from 'react'
import {
    Building2,
    Download,
    LayoutGrid,
    List,
    MapPin,
    Pencil,
    Plus,
    Trash2,
    Users,
} from 'lucide-react'
import { useCrm } from '../../Shared/store'
import { useEditor } from '../../Shared/editor'
import {
    Avatar,
    Badge,
    Button,
    EmptyState,
    PageHeading,
    exportCsv,
    formatMoney,
} from '../../Shared/ui'
import { SearchInput, SelectInput, surfaceClass } from '../../Shared/view-utils'

export default function Companies() {
    const { data, removeCompany, notify } = useCrm()
    const { editCompany, showCompany } = useEditor()
    const [search, setSearch] = useState('')
    const [industry, setIndustry] = useState('all')
    const [sort, setSort] = useState('name')
    const [view, setView] = useState<'cards' | 'table'>('cards')
    const industries = [
        ...new Set(data.companies.map((company) => company.industry)),
    ].sort()
    const query = search.trim().toLocaleLowerCase()
    const companies = data.companies
        .filter(
            (company) =>
                (industry === 'all' || company.industry === industry) &&
                (!query ||
                    [
                        company.name,
                        company.industry,
                        company.location,
                        company.website,
                    ]
                        .join(' ')
                        .toLocaleLowerCase()
                        .includes(query)),
        )
        .sort((a, b) =>
            sort === 'revenue'
                ? b.annualRevenue - a.annualRevenue ||
                  a.name.localeCompare(b.name)
                : sort === 'employees'
                  ? b.employees - a.employees || a.name.localeCompare(b.name)
                  : a.name.localeCompare(b.name),
        )
    function clear() {
        setSearch('')
        setIndustry('all')
    }
    function download() {
        exportCsv(
            'shalimar-companies.csv',
            [
                'Company',
                'Industry',
                'Website',
                'Location',
                'Employees',
                'Annual revenue',
                'Owner',
            ],
            companies.map((company) => [
                company.name,
                company.industry,
                company.website,
                company.location,
                company.employees,
                company.annualRevenue,
                data.members.find((member) => member.id === company.ownerId)
                    ?.name ?? 'Unassigned',
            ]),
        )
        notify(`Exported ${companies.length} companies`)
    }
    return (
        <div className="space-y-6">
            <PageHeading
                eyebrow="WORKSPACE"
                title="Companies"
                description="The organizations behind your strongest relationships."
                actions={
                    <>
                        <Button
                            variant="secondary"
                            onClick={download}
                            disabled={!companies.length}
                        >
                            <Download size={16} aria-hidden="true" /> Export
                            companies
                        </Button>
                        <Button variant="primary" onClick={() => editCompany()}>
                            <Plus size={16} aria-hidden="true" /> New company
                        </Button>
                    </>
                }
            />
            <div className="flex flex-wrap gap-3">
                <SearchInput
                    label="Search companies"
                    value={search}
                    onChange={setSearch}
                    placeholder="Find a company, industry, or city…"
                />
                <SelectInput
                    label="Company industry"
                    value={industry}
                    onChange={setIndustry}
                >
                    <option value="all">All industries</option>
                    {industries.map((value) => (
                        <option key={value}>{value}</option>
                    ))}
                </SelectInput>
                <SelectInput
                    label="Sort companies"
                    value={sort}
                    onChange={setSort}
                >
                    <option value="name">Name: A–Z</option>
                    <option value="revenue">Highest revenue</option>
                    <option value="employees">Largest team</option>
                </SelectInput>
                <div
                    className="inline-flex rounded-lg border border-slate-200 bg-white p-1"
                    aria-label="Company view"
                >
                    <button
                        type="button"
                        aria-label="Company card view"
                        aria-pressed={view === 'cards'}
                        onClick={() => setView('cards')}
                        className={`rounded-md px-3 ${view === 'cards' ? 'bg-emerald-50 text-emerald-800' : 'text-slate-400'}`}
                    >
                        <LayoutGrid size={17} />
                    </button>
                    <button
                        type="button"
                        aria-label="Company table view"
                        aria-pressed={view === 'table'}
                        onClick={() => setView('table')}
                        className={`rounded-md px-3 ${view === 'table' ? 'bg-emerald-50 text-emerald-800' : 'text-slate-400'}`}
                    >
                        <List size={18} />
                    </button>
                </div>
            </div>
            <p className="text-xs text-slate-500" aria-live="polite">
                {companies.length} companies
                {industry !== 'all' && ` in ${industry}`}
            </p>
            {!companies.length ? (
                <div className={`${surfaceClass} p-10`}>
                    <EmptyState
                        title="No companies found"
                        description="Try another search, or add an organization to your workspace."
                        action={
                            <Button
                                variant="secondary"
                                onClick={
                                    data.companies.length
                                        ? clear
                                        : () => editCompany()
                                }
                            >
                                {data.companies.length
                                    ? 'Clear filters'
                                    : 'New company'}
                            </Button>
                        }
                    />
                </div>
            ) : view === 'cards' ? (
                <div className="grid gap-5 md:grid-cols-2 2xl:grid-cols-3">
                    {companies.map((company) => {
                        const contacts = data.contacts.filter(
                            (contact) => contact.companyId === company.id,
                        )
                        const deals = data.deals.filter(
                            (deal) =>
                                deal.companyId === company.id &&
                                data.options.dealStages.some(
                                    (stage) =>
                                        stage.value === deal.stage &&
                                        !stage.isClosed,
                                ),
                        )
                        const owner = data.members.find(
                            (member) => member.id === company.ownerId,
                        )
                        return (
                            <article
                                key={company.id}
                                className={`${surfaceClass} flex min-w-0 flex-col transition hover:border-emerald-200 hover:shadow-md`}
                            >
                                <div className="p-5">
                                    <div className="flex items-start justify-between gap-3">
                                        <div className="flex h-12 w-12 items-center justify-center rounded-xl bg-emerald-50 text-emerald-800">
                                            <Building2
                                                size={24}
                                                aria-hidden="true"
                                            />
                                        </div>
                                        <Badge tone="slate">
                                            {company.industry}
                                        </Badge>
                                    </div>
                                    <h2 className="mt-4 text-lg font-semibold tracking-tight text-slate-900">
                                        <button
                                            type="button"
                                            onClick={() => showCompany(company)}
                                            className="text-left hover:text-emerald-800 hover:underline"
                                        >
                                            {company.name}
                                        </button>
                                    </h2>
                                    <p className="mt-1 truncate text-xs text-slate-400">
                                        {company.website
                                            .replace(/^https?:\/\//, '')
                                            .replace(/\/$/, '')}
                                    </p>
                                    <p className="mt-4 flex items-center gap-1.5 text-xs text-slate-500">
                                        <MapPin size={14} aria-hidden="true" />
                                        {company.location}
                                    </p>
                                    <div className="mt-5 grid grid-cols-2 gap-4 border-t border-slate-100 pt-4">
                                        <div>
                                            <p className="text-[11px] uppercase tracking-wide text-slate-400">
                                                Team size
                                            </p>
                                            <p className="mt-1 text-sm font-semibold text-slate-700">
                                                {company.employees.toLocaleString()}{' '}
                                                people
                                            </p>
                                        </div>
                                        <div>
                                            <p className="text-[11px] uppercase tracking-wide text-slate-400">
                                                Annual revenue
                                            </p>
                                            <p className="mt-1 text-sm font-semibold text-slate-700">
                                                {formatMoney(
                                                    company.annualRevenue,
                                                    true,
                                                )}
                                            </p>
                                        </div>
                                    </div>
                                    <div className="mt-4 flex items-center justify-between rounded-lg bg-slate-50 px-3 py-2.5 text-xs text-slate-500">
                                        <span className="flex items-center gap-1.5">
                                            <Users
                                                size={14}
                                                aria-hidden="true"
                                            />
                                            {contacts.length} contacts
                                        </span>
                                        <span>
                                            {deals.length} open deals ·{' '}
                                            {formatMoney(
                                                deals.reduce(
                                                    (sum, deal) =>
                                                        sum + deal.value,
                                                    0,
                                                ),
                                                true,
                                            )}
                                        </span>
                                    </div>
                                </div>
                                <div className="mt-auto flex items-center justify-between border-t border-slate-100 px-5 py-3">
                                    <div className="flex min-w-0 items-center gap-2">
                                        <Avatar
                                            name={owner?.name ?? 'Unassigned'}
                                            size="sm"
                                        />
                                        <span className="truncate text-xs text-slate-500">
                                            {owner?.name ?? 'Unassigned'}
                                        </span>
                                    </div>
                                    <div className="flex gap-1">
                                        <Button
                                            variant="ghost"
                                            aria-label={`Edit ${company.name}`}
                                            onClick={() => editCompany(company)}
                                        >
                                            <Pencil
                                                size={15}
                                                aria-hidden="true"
                                            />
                                        </Button>
                                        <Button
                                            variant="ghost"
                                            aria-label={`Delete ${company.name}`}
                                            onClick={() =>
                                                removeCompany(company.id)
                                            }
                                        >
                                            <Trash2
                                                size={15}
                                                aria-hidden="true"
                                            />
                                        </Button>
                                    </div>
                                </div>
                            </article>
                        )
                    })}
                </div>
            ) : (
                <div className={`${surfaceClass} overflow-x-auto`}>
                    <table className="w-full min-w-[780px] text-left text-sm">
                        <caption className="sr-only">
                            Companies matching your filters
                        </caption>
                        <thead className="border-b border-slate-100 bg-slate-50 text-xs text-slate-500">
                            <tr>
                                {[
                                    'Company',
                                    'Industry',
                                    'Location',
                                    'Employees',
                                    'Annual revenue',
                                    'Actions',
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
                            {companies.map((company) => (
                                <tr
                                    key={company.id}
                                    className="hover:bg-emerald-50/25"
                                >
                                    <td className="px-5 py-4">
                                        <button
                                            type="button"
                                            onClick={() => showCompany(company)}
                                            className="font-semibold text-slate-800 hover:text-emerald-800 hover:underline"
                                        >
                                            {company.name}
                                        </button>
                                    </td>
                                    <td className="px-5 py-4">
                                        <Badge tone="slate">
                                            {company.industry}
                                        </Badge>
                                    </td>
                                    <td className="px-5 py-4 text-slate-500">
                                        {company.location}
                                    </td>
                                    <td className="px-5 py-4 text-slate-600">
                                        {company.employees.toLocaleString()}
                                    </td>
                                    <td className="px-5 py-4 font-medium text-slate-700">
                                        {formatMoney(
                                            company.annualRevenue,
                                            true,
                                        )}
                                    </td>
                                    <td className="px-5 py-4">
                                        <div className="flex gap-1">
                                            <Button
                                                variant="ghost"
                                                aria-label={`Edit ${company.name}`}
                                                onClick={() =>
                                                    editCompany(company)
                                                }
                                            >
                                                <Pencil
                                                    size={15}
                                                    aria-hidden="true"
                                                />
                                            </Button>
                                            <Button
                                                variant="ghost"
                                                aria-label={`Delete ${company.name}`}
                                                onClick={() =>
                                                    removeCompany(company.id)
                                                }
                                            >
                                                <Trash2
                                                    size={15}
                                                    aria-hidden="true"
                                                />
                                            </Button>
                                        </div>
                                    </td>
                                </tr>
                            ))}
                        </tbody>
                    </table>
                </div>
            )}
        </div>
    )
}
