import type { Table } from '@tanstack/react-table'
import {
    ChevronLeft,
    ChevronRight,
    ChevronsLeft,
    ChevronsRight,
} from 'lucide-react'
import type { Contact } from '../../Shared/store'
import { Button } from '../../Shared/ui'
const pageSizes = [10, 25, 50] as const
export function ContactPagination({
    table,
    totalContacts,
}: {
    table: Table<Contact>
    totalContacts: number
}) {
    const { pagination } = table.getState()
    const matchingCount = table.getPrePaginationRowModel().rows.length
    const pageCount = Math.max(1, table.getPageCount())
    const firstRow = matchingCount
        ? pagination.pageIndex * pagination.pageSize + 1
        : 0
    const lastRow = Math.min(
        matchingCount,
        pagination.pageIndex * pagination.pageSize +
            table.getRowModel().rows.length,
    )
    return (
        <div className="flex flex-wrap items-center justify-between gap-4 border-t border-slate-100 px-5 py-4 text-xs text-slate-500">
            <div>
                <p aria-live="polite">
                    Showing {firstRow}–{lastRow} of {matchingCount} matching
                    contacts
                </p>
                <p className="mt-1 text-[11px] text-slate-400">
                    {totalContacts} total · Changes stay in this browser
                </p>
            </div>
            <div className="flex flex-wrap items-center gap-3">
                <label className="flex items-center gap-2">
                    Rows per page
                    <select
                        className="h-8 rounded-md border border-slate-200 bg-white px-2 text-xs text-slate-700"
                        value={pagination.pageSize}
                        onChange={(event) => {
                            const size = pageSizes.find(
                                (value) => String(value) === event.target.value,
                            )
                            if (size !== undefined) table.setPageSize(size)
                        }}
                    >
                        {pageSizes.map((size) => (
                            <option key={size} value={size}>
                                {size}
                            </option>
                        ))}
                    </select>
                </label>
                <span className="whitespace-nowrap" aria-live="polite">
                    Page {pagination.pageIndex + 1} of {pageCount}
                </span>
                <div className="flex gap-1">
                    <Button
                        variant="ghost"
                        aria-label="First page"
                        disabled={!table.getCanPreviousPage()}
                        onClick={() => table.firstPage()}
                    >
                        <ChevronsLeft size={16} aria-hidden="true" />
                    </Button>
                    <Button
                        variant="ghost"
                        aria-label="Previous page"
                        disabled={!table.getCanPreviousPage()}
                        onClick={() => table.previousPage()}
                    >
                        <ChevronLeft size={16} aria-hidden="true" />
                    </Button>
                    <Button
                        variant="ghost"
                        aria-label="Next page"
                        disabled={!table.getCanNextPage()}
                        onClick={() => table.nextPage()}
                    >
                        <ChevronRight size={16} aria-hidden="true" />
                    </Button>
                    <Button
                        variant="ghost"
                        aria-label="Last page"
                        disabled={!table.getCanNextPage()}
                        onClick={() => table.lastPage()}
                    >
                        <ChevronsRight size={16} aria-hidden="true" />
                    </Button>
                </div>
            </div>
        </div>
    )
}
