import { useState } from 'react'
import {
    ArrowDown,
    ArrowUp,
    Download,
    Pencil,
    Plus,
    Trash2,
    Users,
} from 'lucide-react'
import { useCrm, usePreferences, type Contact, type TeamMember } from '../store'
import { useEditor } from '../forms'
import {
    Avatar,
    Badge,
    Button,
    EmptyState,
    PageHeading,
    exportCsv,
    formatDate,
} from '../ui'
import {
    SearchInput,
    ChoiceFilter,
    statusTone,
    surfaceClass,
} from './view-utils'

type SortKey = 'name' | 'company' | 'status' | 'lastContact'
export default function Contacts() {
    const { data, removeContact, notify } = useCrm()
    const { preferences } = usePreferences()
    const { editContact, showContact, showCompany } = useEditor()
    const [search, setSearch] = useState('')
    const [status, setStatus] = useState<Contact['status'] | null>(null)
    const [owner, setOwner] = useState<TeamMember['id'] | null>(null)
    const [sort, setSort] = useState<SortKey>('name')
    const [ascending, setAscending] = useState(true)
    const companyName = (id: Contact['companyId']) =>
        data.companies.find((company) => company.id === id)?.name ??
        'Independent'
    const ownerName = (id: Contact['ownerId']) =>
        data.members.find((member) => member.id === id)?.name ?? 'Unassigned'
    const query = search.trim().toLocaleLowerCase()
    const contacts = data.contacts
        .filter(
            (contact) =>
                (status === null || contact.status === status) &&
                (owner === null || contact.ownerId === owner) &&
                (!query ||
                    [
                        contact.name,
                        contact.email,
                        contact.role,
                        companyName(contact.companyId),
                        ...contact.tags,
                    ]
                        .join(' ')
                        .toLocaleLowerCase()
                        .includes(query)),
        )
        .sort(
            (a, b) =>
                ((sort === 'company'
                    ? companyName(a.companyId).localeCompare(
                          companyName(b.companyId),
                      )
                    : a[sort].localeCompare(b[sort])) ||
                    a.name.localeCompare(b.name)) * (ascending ? 1 : -1),
        )
    function sortBy(key: SortKey) {
        if (sort === key) setAscending(!ascending)
        else {
            setSort(key)
            setAscending(true)
        }
    }
    function clearFilters() {
        setSearch('')
        setStatus(null)
        setOwner(null)
    }
    function download() {
        exportCsv(
            'shalimar-contacts.csv',
            [
                'Name',
                'Email',
                'Phone',
                'Role',
                'Company',
                'Status',
                'Owner',
                'Last contact',
                'Tags',
                'Notes',
            ],
            contacts.map((contact) => [
                contact.name,
                contact.email,
                contact.phone,
                contact.role,
                companyName(contact.companyId),
                contact.status,
                ownerName(contact.ownerId),
                contact.lastContact,
                contact.tags.join('; '),
                contact.notes,
            ]),
        )
        notify(`Exported ${contacts.length} contacts`)
    }
    const padding = preferences.compactRows ? 'px-5 py-2.5' : 'px-5 py-4'
    const headers: { key: SortKey; label: string }[] = [
        { key: 'name', label: 'Name' },
        { key: 'company', label: 'Company' },
        { key: 'status', label: 'Status' },
    ]
    return (
        <div className="space-y-6">
            <PageHeading
                eyebrow="WORKSPACE"
                title="Contacts"
                description="Good relationships start with remembering the little things."
                actions={
                    <>
                        <Button
                            variant="secondary"
                            onClick={download}
                            disabled={!contacts.length}
                        >
                            <Download size={16} aria-hidden="true" /> Export
                            contacts
                        </Button>
                        <Button variant="primary" onClick={() => editContact()}>
                            <Plus size={16} aria-hidden="true" /> New contact
                        </Button>
                    </>
                }
            />
            <div className="flex flex-wrap items-center gap-x-6 gap-y-2 text-sm text-slate-500">
                <span className="flex items-center gap-2">
                    <Users size={16} aria-hidden="true" />
                    <strong className="font-semibold text-slate-800">
                        {data.contacts.length}
                    </strong>{' '}
                    total contacts
                </span>
                {data.options.contactStatuses.map((option) => (
                    <span key={option.value}>
                        <strong className="font-semibold text-slate-800">
                            {
                                data.contacts.filter(
                                    (contact) =>
                                        contact.status === option.value,
                                ).length
                            }
                        </strong>{' '}
                        {option.label.toLowerCase()}
                    </span>
                ))}
            </div>
            <section
                className={`${surfaceClass} min-w-0`}
                aria-label="Contact directory"
            >
                <div className="flex flex-wrap gap-3 border-b border-slate-100 p-4">
                    <SearchInput
                        label="Search contacts"
                        value={search}
                        onChange={setSearch}
                        placeholder="Search names, companies, or tags…"
                    />
                    <ChoiceFilter
                        label="Contact status"
                        value={status}
                        onChange={setStatus}
                        options={data.options.contactStatuses}
                        allLabel="All statuses"
                    />
                    <ChoiceFilter
                        label="Contact owner"
                        value={owner}
                        onChange={setOwner}
                        options={data.members.map((member) => ({
                            value: member.id,
                            label: member.name,
                        }))}
                        allLabel="All owners"
                    />
                    {(search || status !== null || owner !== null) && (
                        <Button variant="ghost" onClick={clearFilters}>
                            Clear filters
                        </Button>
                    )}
                </div>
                {contacts.length ? (
                    <div className="overflow-x-auto">
                        <table className="w-full min-w-[840px] text-left text-sm">
                            <caption className="sr-only">
                                Contacts matching your filters. Select a name to
                                view details.
                            </caption>
                            <thead className="border-b border-slate-100 bg-slate-50/60 text-xs text-slate-500">
                                <tr>
                                    {headers.map((header) => (
                                        <th
                                            key={header.key}
                                            scope="col"
                                            aria-sort={
                                                sort === header.key
                                                    ? ascending
                                                        ? 'ascending'
                                                        : 'descending'
                                                    : 'none'
                                            }
                                            className="px-5 py-3 font-medium"
                                        >
                                            <button
                                                type="button"
                                                onClick={() =>
                                                    sortBy(header.key)
                                                }
                                                className="inline-flex items-center gap-2"
                                            >
                                                {header.label}
                                                {sort === header.key &&
                                                    (ascending ? (
                                                        <ArrowUp
                                                            size={13}
                                                            aria-hidden="true"
                                                        />
                                                    ) : (
                                                        <ArrowDown
                                                            size={13}
                                                            aria-hidden="true"
                                                        />
                                                    ))}
                                            </button>
                                        </th>
                                    ))}
                                    <th
                                        scope="col"
                                        className="px-5 py-3 font-medium"
                                    >
                                        Owner
                                    </th>
                                    <th
                                        scope="col"
                                        aria-sort={
                                            sort === 'lastContact'
                                                ? ascending
                                                    ? 'ascending'
                                                    : 'descending'
                                                : 'none'
                                        }
                                        className="px-5 py-3 font-medium"
                                    >
                                        <button
                                            type="button"
                                            onClick={() =>
                                                sortBy('lastContact')
                                            }
                                            className="inline-flex items-center gap-2"
                                        >
                                            Last contact
                                            {sort === 'lastContact' &&
                                                (ascending ? (
                                                    <ArrowUp
                                                        size={13}
                                                        aria-hidden="true"
                                                    />
                                                ) : (
                                                    <ArrowDown
                                                        size={13}
                                                        aria-hidden="true"
                                                    />
                                                ))}
                                        </button>
                                    </th>
                                    <th scope="col" className="px-5 py-3">
                                        <span className="sr-only">Actions</span>
                                    </th>
                                </tr>
                            </thead>
                            <tbody className="divide-y divide-slate-100">
                                {contacts.map((contact) => {
                                    const company = data.companies.find(
                                        (item) => item.id === contact.companyId,
                                    )
                                    return (
                                        <tr
                                            key={contact.id}
                                            className="transition hover:bg-emerald-50/25"
                                        >
                                            <td className={padding}>
                                                <div className="flex items-center gap-3">
                                                    <Avatar
                                                        name={contact.name}
                                                    />
                                                    <div>
                                                        <button
                                                            type="button"
                                                            onClick={() =>
                                                                showContact(
                                                                    contact,
                                                                )
                                                            }
                                                            className="font-semibold text-slate-800 hover:text-emerald-800 hover:underline"
                                                        >
                                                            {contact.name}
                                                        </button>
                                                        <p className="mt-0.5 text-xs text-slate-500">
                                                            {contact.email}
                                                        </p>
                                                        {contact.tags.length >
                                                            0 && (
                                                            <div className="mt-1.5 flex gap-1">
                                                                {contact.tags
                                                                    .slice(0, 2)
                                                                    .map(
                                                                        (
                                                                            tag,
                                                                        ) => (
                                                                            <span
                                                                                key={
                                                                                    tag
                                                                                }
                                                                                className="rounded bg-slate-100 px-1.5 py-0.5 text-[10px] text-slate-500"
                                                                            >
                                                                                {
                                                                                    tag
                                                                                }
                                                                            </span>
                                                                        ),
                                                                    )}
                                                            </div>
                                                        )}
                                                    </div>
                                                </div>
                                            </td>
                                            <td className={padding}>
                                                {company ? (
                                                    <button
                                                        type="button"
                                                        onClick={() =>
                                                            showCompany(company)
                                                        }
                                                        className="text-slate-700 hover:text-emerald-800 hover:underline"
                                                    >
                                                        {company.name}
                                                    </button>
                                                ) : (
                                                    <span className="text-slate-400">
                                                        Independent
                                                    </span>
                                                )}
                                                <p className="mt-1 text-xs text-slate-400">
                                                    {contact.role}
                                                </p>
                                            </td>
                                            <td className={padding}>
                                                <Badge
                                                    tone={statusTone(
                                                        contact.status,
                                                    )}
                                                >
                                                    {
                                                        data.options.contactStatuses.find(
                                                            (option) =>
                                                                option.value ===
                                                                contact.status,
                                                        )?.label
                                                    }
                                                </Badge>
                                            </td>
                                            <td className={padding}>
                                                <span className="whitespace-nowrap text-xs text-slate-600">
                                                    {ownerName(contact.ownerId)}
                                                </span>
                                            </td>
                                            <td
                                                className={`${padding} whitespace-nowrap text-xs text-slate-500`}
                                            >
                                                {contact.lastContact
                                                    ? formatDate(
                                                          contact.lastContact,
                                                      )
                                                    : 'Not contacted'}
                                            </td>
                                            <td className={padding}>
                                                <div className="flex justify-end gap-1">
                                                    <Button
                                                        variant="ghost"
                                                        aria-label={`Edit ${contact.name}`}
                                                        onClick={() =>
                                                            editContact(contact)
                                                        }
                                                    >
                                                        <Pencil
                                                            size={15}
                                                            aria-hidden="true"
                                                        />
                                                    </Button>
                                                    <Button
                                                        variant="ghost"
                                                        aria-label={`Delete ${contact.name}`}
                                                        onClick={() =>
                                                            removeContact(
                                                                contact.id,
                                                            )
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
                                    )
                                })}
                            </tbody>
                        </table>
                    </div>
                ) : (
                    <div className="p-10">
                        <EmptyState
                            title="No contacts found"
                            description={
                                data.contacts.length
                                    ? 'Try a different name, status, or owner.'
                                    : 'Add your first contact to start building your network.'
                            }
                            action={
                                <Button
                                    variant="secondary"
                                    onClick={
                                        data.contacts.length
                                            ? clearFilters
                                            : () => editContact()
                                    }
                                >
                                    {data.contacts.length
                                        ? 'Clear filters'
                                        : 'New contact'}
                                </Button>
                            }
                        />
                    </div>
                )}
                <div className="flex flex-wrap justify-between gap-2 border-t border-slate-100 px-5 py-3 text-xs text-slate-500">
                    <p aria-live="polite">
                        Showing {contacts.length} of {data.contacts.length}{' '}
                        contacts
                    </p>
                    <p>Changes stay in this browser</p>
                </div>
            </section>
        </div>
    )
}
