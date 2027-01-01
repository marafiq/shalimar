import type { ReactNode } from 'react'
import { Search } from 'lucide-react'
import type { Contact, Deal, CrmTask } from '../store'
export const fieldClass =
    'min-h-10 rounded-lg border border-slate-200 bg-white px-3 text-sm text-slate-700 outline-none transition focus:border-emerald-700 focus:ring-2 focus:ring-emerald-100'
export const surfaceClass =
    'rounded-xl border border-slate-200/80 bg-white shadow-sm'
export type Tone = 'emerald' | 'blue' | 'amber' | 'rose' | 'slate'
const statusTones = {
    Customer: 'emerald',
    Qualified: 'blue',
    Lead: 'amber',
    Inactive: 'slate',
    Won: 'emerald',
    Lost: 'rose',
    Proposal: 'blue',
    Negotiation: 'amber',
    High: 'rose',
    Medium: 'amber',
    Low: 'slate',
} satisfies Record<
    Contact['status'] | Deal['stage'] | CrmTask['priority'],
    Tone
>
export function statusTone(
    status: Contact['status'] | Deal['stage'] | CrmTask['priority'],
): Tone {
    return statusTones[status]
}

/** Narrow native select strings by looking up the actual server-provided choice. */
export function ChoiceFilter<const T extends string>({
    label,
    value,
    onChange,
    options,
    allLabel,
}: {
    label: string
    value: NoInfer<T> | null
    onChange(value: NoInfer<T> | null): void
    options: readonly { value: T; label: string }[]
    allLabel: string
}) {
    return (
        <SelectInput
            label={label}
            value={value ?? ''}
            onChange={(raw) => {
                if (raw === '') onChange(null)
                else {
                    const option = options.find((item) => item.value === raw)
                    if (option) onChange(option.value)
                }
            }}
        >
            <option value="">{allLabel}</option>
            {options.map((option) => (
                <option key={option.value} value={option.value}>
                    {option.label}
                </option>
            ))}
        </SelectInput>
    )
}
export const dateKey = (date: string) => date.slice(0, 10)
export function SearchInput({
    label,
    value,
    onChange,
    placeholder,
}: {
    label: string
    value: string
    onChange(value: string): void
    placeholder?: string
}) {
    return (
        <label className="relative block min-w-0 flex-1 sm:min-w-56">
            <span className="sr-only">{label}</span>
            <Search
                aria-hidden="true"
                size={17}
                className="pointer-events-none absolute left-3 top-3 text-slate-400"
            />
            <input
                type="search"
                value={value}
                onChange={(event) => onChange(event.target.value)}
                placeholder={placeholder ?? label}
                className={`${fieldClass} w-full pl-10`}
            />
        </label>
    )
}
export function SelectInput({
    label,
    value,
    onChange,
    children,
}: {
    label: string
    value: string
    onChange(value: string): void
    children: ReactNode
}) {
    return (
        <label className="flex min-w-0 items-center gap-2 text-xs font-medium text-slate-500">
            <span className="sr-only">{label}</span>
            <select
                aria-label={label}
                className={`${fieldClass} max-w-full`}
                value={value}
                onChange={(event) => onChange(event.target.value)}
            >
                {children}
            </select>
        </label>
    )
}
export function MetricCard({
    label,
    value,
    detail,
    icon,
    accent = false,
}: {
    label: string
    value: ReactNode
    detail: ReactNode
    icon: ReactNode
    accent?: boolean
}) {
    return (
        <section
            className={`${surfaceClass} p-5 ${accent ? 'border-emerald-200 bg-emerald-50/40' : ''}`}
            aria-label={label}
        >
            <div className="flex items-center justify-between gap-3">
                <h2 className="text-sm font-medium text-slate-500">{label}</h2>
                <span
                    aria-hidden="true"
                    className={`rounded-lg p-2 ${accent ? 'bg-emerald-100 text-emerald-800' : 'bg-slate-50 text-slate-500'}`}
                >
                    {icon}
                </span>
            </div>
            <p className="mt-3 text-3xl font-semibold tracking-tight text-slate-900">
                {value}
            </p>
            <p className="mt-2 text-xs leading-5 text-slate-500">{detail}</p>
        </section>
    )
}
export function SectionHeading({
    title,
    detail,
    actions,
}: {
    title: string
    detail?: string
    actions?: ReactNode
}) {
    return (
        <div className="flex flex-wrap items-start justify-between gap-3 border-b border-slate-100 px-5 py-4">
            <div>
                <h2 className="text-sm font-semibold text-slate-900">
                    {title}
                </h2>
                {detail && (
                    <p className="mt-1 text-xs text-slate-500">{detail}</p>
                )}
            </div>
            {actions}
        </div>
    )
}
