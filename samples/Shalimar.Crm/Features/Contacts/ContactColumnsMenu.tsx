import * as DropdownMenu from '@radix-ui/react-dropdown-menu'
import type { Table } from '@tanstack/react-table'
import { Check, ChevronDown, Columns3 } from 'lucide-react'
import type { Contact } from '../../Shared/store'
import { Button } from '../../Shared/ui'
export const defaultContactVisibility = {
    role: false,
    phone: false,
    tags: false,
}
export function ContactColumnsMenu({ table }: { table: Table<Contact> }) {
    return (
        <DropdownMenu.Root>
            <DropdownMenu.Trigger asChild>
                <Button variant="secondary">
                    <Columns3 size={16} aria-hidden="true" />
                    Columns
                    <ChevronDown size={13} aria-hidden="true" />
                </Button>
            </DropdownMenu.Trigger>
            <DropdownMenu.Portal>
                <DropdownMenu.Content
                    sideOffset={8}
                    align="end"
                    collisionPadding={12}
                    className="z-[80] max-h-[var(--radix-dropdown-menu-content-available-height)] min-w-52 max-w-[calc(100vw-24px)] overflow-y-auto rounded-xl border border-slate-200 bg-white p-1.5 text-sm text-slate-700 shadow-xl"
                >
                    <DropdownMenu.Label className="px-3 py-2 text-xs font-semibold text-slate-500">
                        Visible columns
                    </DropdownMenu.Label>
                    {table.getAllLeafColumns().map((column) => (
                        <DropdownMenu.CheckboxItem
                            key={column.id}
                            checked={column.getIsVisible()}
                            disabled={!column.getCanHide()}
                            onCheckedChange={(checked) =>
                                column.toggleVisibility(checked === true)
                            }
                            onSelect={(event) => event.preventDefault()}
                            className="relative flex cursor-pointer select-none items-center rounded-md py-2 pl-9 pr-3 text-xs outline-none data-[disabled]:cursor-default data-[disabled]:text-slate-400 data-[highlighted]:bg-emerald-50 data-[highlighted]:text-emerald-900"
                        >
                            <DropdownMenu.ItemIndicator className="absolute left-3">
                                <Check size={14} aria-hidden="true" />
                            </DropdownMenu.ItemIndicator>
                            {typeof column.columnDef.header === 'string'
                                ? column.columnDef.header
                                : column.id}
                            {!column.getCanHide() && (
                                <span className="ml-auto pl-4 text-[10px]">
                                    Fixed
                                </span>
                            )}
                        </DropdownMenu.CheckboxItem>
                    ))}
                    <DropdownMenu.Separator className="my-1 h-px bg-slate-100" />
                    <DropdownMenu.Item
                        onSelect={() =>
                            table.setColumnVisibility(defaultContactVisibility)
                        }
                        className="cursor-pointer rounded-md px-3 py-2 text-xs outline-none data-[highlighted]:bg-emerald-50"
                    >
                        Restore default columns
                    </DropdownMenu.Item>
                </DropdownMenu.Content>
            </DropdownMenu.Portal>
        </DropdownMenu.Root>
    )
}
