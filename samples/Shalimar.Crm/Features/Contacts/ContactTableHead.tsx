import { flexRender, type Table } from '@tanstack/react-table'
import { ArrowDown, ArrowUp, ArrowUpDown } from 'lucide-react'
import type { Contact } from '../../Shared/store'
import { ContactSelectionCheckbox } from './ContactSelectionCheckbox'
export function ContactTableHead({ table }: { table: Table<Contact> }) {
    const sorting = table.getState().sorting
    return (
        <thead className="border-b border-slate-100 bg-slate-50/60 text-xs text-slate-500">
            {table.getHeaderGroups().map((group) => (
                <tr key={group.id}>
                    {group.headers.map((header) => {
                        const direction = header.column.getIsSorted()
                        const priority = header.column.getSortIndex()
                        return (
                            <th
                                key={header.id}
                                scope="col"
                                aria-sort={
                                    priority === 0
                                        ? direction === 'asc'
                                            ? 'ascending'
                                            : direction === 'desc'
                                              ? 'descending'
                                              : undefined
                                        : undefined
                                }
                                className="whitespace-nowrap px-5 py-3 font-medium"
                            >
                                <div className="flex items-center gap-3">
                                    {header.column.id === 'name' && (
                                        <ContactSelectionCheckbox
                                            checked={table.getIsAllPageRowsSelected()}
                                            mixed={
                                                table.getIsSomePageRowsSelected() &&
                                                !table.getIsAllPageRowsSelected()
                                            }
                                            onChange={(value) =>
                                                table.toggleAllPageRowsSelected(
                                                    value,
                                                )
                                            }
                                            label="Select all contacts on this page"
                                        />
                                    )}
                                    {header.column.getCanSort() ? (
                                        <button
                                            type="button"
                                            onClick={header.column.getToggleSortingHandler()}
                                            aria-label={
                                                typeof header.column.columnDef
                                                    .header === 'string'
                                                    ? header.column.columnDef
                                                          .header
                                                    : undefined
                                            }
                                            aria-description={
                                                direction
                                                    ? `Sort priority ${priority + 1}, ${direction === 'asc' ? 'ascending' : 'descending'}`
                                                    : 'Not currently sorted'
                                            }
                                            aria-describedby="contact-sort-help"
                                            className="inline-flex items-center gap-2 rounded py-1 hover:text-emerald-800"
                                        >
                                            {flexRender(
                                                header.column.columnDef.header,
                                                header.getContext(),
                                            )}
                                            {direction ? (
                                                direction === 'asc' ? (
                                                    <ArrowUp
                                                        size={13}
                                                        aria-hidden="true"
                                                    />
                                                ) : (
                                                    <ArrowDown
                                                        size={13}
                                                        aria-hidden="true"
                                                    />
                                                )
                                            ) : (
                                                <ArrowUpDown
                                                    size={12}
                                                    aria-hidden="true"
                                                    className="text-slate-400"
                                                />
                                            )}
                                            {direction &&
                                                sorting.length > 1 && (
                                                    <>
                                                        <span
                                                            className="rounded bg-emerald-100 px-1 text-[10px] text-emerald-800"
                                                            aria-hidden="true"
                                                        >
                                                            {priority + 1}
                                                        </span>
                                                        <span className="sr-only">
                                                            Sort priority{' '}
                                                            {priority + 1},{' '}
                                                            {direction === 'asc'
                                                                ? 'ascending'
                                                                : 'descending'}
                                                        </span>
                                                    </>
                                                )}
                                        </button>
                                    ) : (
                                        <span
                                            className={
                                                header.column.id === 'actions'
                                                    ? 'sr-only'
                                                    : ''
                                            }
                                        >
                                            {flexRender(
                                                header.column.columnDef.header,
                                                header.getContext(),
                                            )}
                                        </span>
                                    )}
                                </div>
                            </th>
                        )
                    })}
                </tr>
            ))}
        </thead>
    )
}
