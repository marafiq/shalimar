import { useEffect, useMemo, useState } from 'react'
import {
    flexRender,
    getCoreRowModel,
    getPaginationRowModel,
    getSortedRowModel,
    useReactTable,
    type ColumnDef,
    type PaginationState,
    type RowSelectionState,
    type SortingState,
    type VisibilityState,
} from '@tanstack/react-table'
import { Download, Pencil, Plus, Trash2, Users, X } from 'lucide-react'
import { useCrm, usePreferences, type Contact, type TeamMember } from '../../Shared/store'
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
    SearchInput,
    ChoiceFilter,
    statusTone,
    surfaceClass,
} from '../../Shared/view-utils'
import { ContactSelectionCheckbox } from './ContactSelectionCheckbox'
import {
    ContactColumnsMenu,
    defaultContactVisibility,
} from './ContactColumnsMenu'
import { ContactTableHead } from './ContactTableHead'
import { ContactPagination } from './ContactPagination'

export default function Contacts() {
    const { data, removeContact, notify } = useCrm()
    const { preferences } = usePreferences()
    const { editContact, showContact, showCompany } = useEditor()
    const [search, setSearch] = useState('')
    const [status, setStatus] = useState<Contact['status'] | null>(null)
    const [owner, setOwner] = useState<TeamMember['id'] | null>(null)
    const [sorting, setSorting] = useState<SortingState>([
        { id: 'name', desc: false },
    ])
    const [columnVisibility, setColumnVisibility] = useState<VisibilityState>(
        defaultContactVisibility,
    )
    const [rowSelection, setRowSelection] = useState<RowSelectionState>({})
    const [pagination, setPagination] = useState<PaginationState>({
        pageIndex: 0,
        pageSize: 25,
    })
    const companies = useMemo(
        () => new Map(data.companies.map((company) => [company.id, company])),
        [data.companies],
    )
    const members = useMemo(
        () => new Map(data.members.map((member) => [member.id, member])),
        [data.members],
    )
    const contacts = useMemo(() => {
        const query = search.trim().toLocaleLowerCase()
        return data.contacts.filter(
            (contact) =>
                (status === null || contact.status === status) &&
                (owner === null || contact.ownerId === owner) &&
                (!query ||
                    [
                        contact.name,
                        contact.email,
                        contact.role,
                        contact.companyId
                            ? (companies.get(contact.companyId)?.name ??
                              'Independent')
                            : 'Independent',
                        ...contact.tags,
                    ]
                        .join(' ')
                        .toLocaleLowerCase()
                        .includes(query)),
        )
    }, [data.contacts, companies, search, status, owner])

    // A saved edit/delete may change the current result set without a filter gesture.
    // Never resurrect selection for records which no longer match or no longer exist.
    useEffect(() => {
        const matchingIds = new Set(contacts.map((contact) => contact.id))
        setRowSelection((previous) => {
            const selected = Object.entries(previous).filter(
                ([id, value]) => value && matchingIds.has(id),
            )
            return selected.length === Object.keys(previous).length
                ? previous
                : Object.fromEntries(selected)
        })
    }, [contacts])

    const columns = useMemo<ColumnDef<Contact>[]>(
        () => [
            {
                id: 'name',
                accessorKey: 'name',
                header: 'Name',
                enableHiding: false,
                sortingFn: 'alphanumeric',
                cell: ({ row }) => (
                    <div className="flex items-center gap-3">
                        <ContactSelectionCheckbox
                            checked={row.getIsSelected()}
                            onChange={(value) => row.toggleSelected(value)}
                            label={`Select ${row.original.name}`}
                        />
                        <Avatar name={row.original.name} />
                        <div className="min-w-0">
                            <button
                                type="button"
                                onClick={() => showContact(row.original)}
                                className="text-left font-semibold text-slate-800 hover:text-emerald-800 hover:underline"
                            >
                                {row.original.name}
                            </button>
                            <p className="mt-0.5 text-xs text-slate-500">
                                {row.original.email}
                            </p>
                        </div>
                    </div>
                ),
            },
            {
                id: 'company',
                accessorFn: (contact) =>
                    contact.companyId
                        ? (companies.get(contact.companyId)?.name ??
                          'Independent')
                        : 'Independent',
                header: 'Company',
                cell: ({ row }) => {
                    const company = row.original.companyId
                        ? companies.get(row.original.companyId)
                        : undefined
                    return (
                        <div>
                            {company ? (
                                <button
                                    type="button"
                                    onClick={() => showCompany(company)}
                                    className="text-left text-slate-700 hover:text-emerald-800 hover:underline"
                                >
                                    {company.name}
                                </button>
                            ) : (
                                <span className="text-slate-400">
                                    Independent
                                </span>
                            )}
                            <p className="mt-1 text-xs text-slate-400">
                                {row.original.role}
                            </p>
                        </div>
                    )
                },
            },
            {
                id: 'status',
                accessorKey: 'status',
                header: 'Status',
                cell: ({ row }) => (
                    <Badge tone={statusTone(row.original.status)}>
                        {
                            data.options.contactStatuses.find(
                                (option) =>
                                    option.value === row.original.status,
                            )?.label
                        }
                    </Badge>
                ),
            },
            {
                id: 'owner',
                accessorFn: (contact) =>
                    members.get(contact.ownerId)?.name ?? 'Unassigned',
                header: 'Owner',
                cell: ({ row }) => (
                    <span className="whitespace-nowrap text-xs text-slate-600">
                        {members.get(row.original.ownerId)?.name ??
                            'Unassigned'}
                    </span>
                ),
            },
            {
                id: 'lastContact',
                accessorKey: 'lastContact',
                header: 'Last contact',
                sortDescFirst: true,
                cell: ({ row }) => (
                    <span className="whitespace-nowrap text-xs text-slate-500">
                        {formatDate(row.original.lastContact)}
                    </span>
                ),
            },
            {
                id: 'role',
                accessorKey: 'role',
                header: 'Role',
                cell: ({ row }) => (
                    <span className="text-xs text-slate-600">
                        {row.original.role || 'Not specified'}
                    </span>
                ),
            },
            {
                id: 'phone',
                accessorKey: 'phone',
                header: 'Phone',
                cell: ({ row }) => (
                    <span className="whitespace-nowrap text-xs text-slate-600">
                        {row.original.phone || 'Not specified'}
                    </span>
                ),
            },
            {
                id: 'tags',
                accessorFn: (contact) => contact.tags.join(', '),
                header: 'Tags',
                cell: ({ row }) => (
                    <div className="flex max-w-56 flex-wrap gap-1">
                        {row.original.tags.length ? (
                            row.original.tags.map((tag) => (
                                <Badge key={tag} tone="slate">
                                    {tag}
                                </Badge>
                            ))
                        ) : (
                            <span className="text-xs text-slate-400">
                                No tags
                            </span>
                        )}
                    </div>
                ),
            },
            {
                id: 'actions',
                header: 'Actions',
                enableHiding: false,
                enableSorting: false,
                cell: ({ row }) => (
                    <div className="flex justify-end gap-1">
                        <Button
                            variant="ghost"
                            aria-label={`Edit ${row.original.name}`}
                            onClick={() => editContact(row.original)}
                        >
                            <Pencil size={15} aria-hidden="true" />
                        </Button>
                        <Button
                            variant="ghost"
                            aria-label={`Delete ${row.original.name}`}
                            onClick={() => removeContact(row.original.id)}
                        >
                            <Trash2 size={15} aria-hidden="true" />
                        </Button>
                    </div>
                ),
            },
        ],
        [
            companies,
            members,
            data.options.contactStatuses,
            showContact,
            showCompany,
            editContact,
            removeContact,
        ],
    )

    const table = useReactTable({
        data: contacts,
        columns,
        getRowId: (contact) => contact.id,
        state: { sorting, columnVisibility, rowSelection, pagination },
        onSortingChange: setSorting,
        onColumnVisibilityChange: setColumnVisibility,
        onRowSelectionChange: setRowSelection,
        onPaginationChange: setPagination,
        getCoreRowModel: getCoreRowModel(),
        getSortedRowModel: getSortedRowModel(),
        getPaginationRowModel: getPaginationRowModel(),
        enableRowSelection: true,
        enableMultiSort: true,
        enableSortingRemoval: false,
        autoResetPageIndex: true,
    })
    const matchingRows = table.getPrePaginationRowModel().rows
    const selectedRows = matchingRows.filter((row) => row.getIsSelected())
    const pageRows = table.getRowModel().rows
    const selectedOnPage = pageRows.filter((row) => row.getIsSelected()).length
    const offPageSelected = selectedRows.length - selectedOnPage
    const padding = preferences.compactRows ? 'px-5 py-2.5' : 'px-5 py-4'

    function resetFilterContext() {
        setRowSelection({})
        table.setPageIndex(0)
    }
    function clearFilters() {
        setSearch('')
        setStatus(null)
        setOwner(null)
        resetFilterContext()
    }
    function download(selectedOnly: boolean) {
        const exported = (selectedOnly ? selectedRows : matchingRows).map(
            (row) => row.original,
        )
        if (!exported.length) return
        exportCsv(
            selectedOnly
                ? 'shalimar-selected-contacts.csv'
                : 'shalimar-contacts.csv',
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
            exported.map((contact) => [
                contact.name,
                contact.email,
                contact.phone,
                contact.role,
                contact.companyId
                    ? (companies.get(contact.companyId)?.name ?? 'Independent')
                    : 'Independent',
                contact.status,
                members.get(contact.ownerId)?.name ?? 'Unassigned',
                contact.lastContact,
                contact.tags.join('; '),
                contact.notes,
            ]),
        )
        notify(
            `Exported ${exported.length} ${selectedOnly ? 'selected matching' : 'matching'} contacts`,
        )
    }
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
                            onClick={() => download(false)}
                            disabled={!contacts.length}
                            title="Export every matching contact, across all result pages"
                        >
                            <Download size={16} aria-hidden="true" />
                            Export contacts
                        </Button>
                        <Button variant="primary" onClick={() => editContact()}>
                            <Plus size={16} aria-hidden="true" />
                            New contact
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
                        onChange={(value) => {
                            setSearch(value)
                            resetFilterContext()
                        }}
                        placeholder="Search names, companies, or tags…"
                    />
                    <ChoiceFilter
                        label="Contact status"
                        value={status}
                        onChange={(value) => {
                            setStatus(value)
                            resetFilterContext()
                        }}
                        options={data.options.contactStatuses}
                        allLabel="All statuses"
                    />
                    <ChoiceFilter
                        label="Contact owner"
                        value={owner}
                        onChange={(value) => {
                            setOwner(value)
                            resetFilterContext()
                        }}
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
                    <ContactColumnsMenu table={table} />
                </div>
                <div className="flex flex-wrap items-center justify-between gap-2 border-b border-slate-100 px-5 py-3 text-xs text-slate-500">
                    <div>
                        <p id="contact-sort-help">
                            Shift-click a column to combine sorts. CSV exports
                            include full contact details across matching pages.
                        </p>
                        {sorting.length > 0 && (
                            <p
                                className="mt-1 text-emerald-800"
                                aria-live="polite"
                            >
                                Sorted by{' '}
                                {sorting
                                    .map((entry, index) => {
                                        const label = table.getColumn(entry.id)
                                            ?.columnDef.header
                                        return `${index + 1}. ${typeof label === 'string' ? label : entry.id} ${entry.desc ? 'descending' : 'ascending'}`
                                    })
                                    .join(' · ')}
                            </p>
                        )}
                    </div>
                    {sorting.length > 0 && (
                        <button
                            type="button"
                            onClick={() => setSorting([])}
                            className="inline-flex items-center gap-1 rounded px-1 py-0.5 text-emerald-800 hover:bg-emerald-50"
                        >
                            <X size={12} aria-hidden="true" />
                            Clear sorting ({sorting.length})
                        </button>
                    )}
                </div>
                {selectedRows.length > 0 && (
                    <div className="flex flex-wrap items-center justify-between gap-3 border-b border-emerald-100 bg-emerald-50/70 px-5 py-3">
                        <div
                            className="text-xs text-emerald-900"
                            aria-live="polite"
                        >
                            <strong>
                                {selectedRows.length} selected in matching
                                results
                            </strong>
                            <p className="mt-1">
                                {offPageSelected
                                    ? `${offPageSelected} selected on other pages; selected export includes them.`
                                    : 'All selected contacts are on this page.'}{' '}
                                Changing filters clears selection.
                            </p>
                        </div>
                        <div className="flex flex-wrap gap-2">
                            <Button
                                variant="secondary"
                                onClick={() => setRowSelection({})}
                            >
                                Clear selection
                            </Button>
                            <Button
                                variant="primary"
                                onClick={() => download(true)}
                            >
                                <Download size={14} aria-hidden="true" />
                                Export selected ({selectedRows.length})
                            </Button>
                        </div>
                    </div>
                )}
                {contacts.length ? (
                    <div
                        className="max-w-full overflow-x-auto"
                        role="region"
                        aria-label="Scrollable contact table"
                        tabIndex={0}
                    >
                        <table className="w-full min-w-[840px] text-left text-sm">
                            <caption className="sr-only">
                                Contacts matching your filters. Select a name
                                for details. Row selections use contact IDs and
                                may span result pages.
                            </caption>
                            <ContactTableHead table={table} />
                            <tbody className="divide-y divide-slate-100">
                                {pageRows.map((row) => (
                                    <tr
                                        key={row.id}
                                        data-selected={row.getIsSelected()}
                                        className="transition hover:bg-emerald-50/30 data-[selected=true]:bg-emerald-50/70"
                                    >
                                        {row.getVisibleCells().map((cell) => (
                                            <td
                                                key={cell.id}
                                                className={padding}
                                            >
                                                {flexRender(
                                                    cell.column.columnDef.cell,
                                                    cell.getContext(),
                                                )}
                                            </td>
                                        ))}
                                    </tr>
                                ))}
                            </tbody>
                        </table>
                    </div>
                ) : (
                    <div className="p-6 sm:p-10">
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
                <ContactPagination
                    table={table}
                    totalContacts={data.contacts.length}
                />
            </section>
        </div>
    )
}
