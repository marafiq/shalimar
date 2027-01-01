import type { ButtonHTMLAttributes, ReactNode } from 'react'
import { Inbox } from 'lucide-react'
import type { TeamMember } from './store'
export function Button({
    variant = 'secondary',
    className = '',
    ...props
}: ButtonHTMLAttributes<HTMLButtonElement> & {
    variant?: 'primary' | 'secondary' | 'ghost' | 'danger'
}) {
    return (
        <button
            type="button"
            className={`btn btn-${variant} ${className}`}
            {...props}
        />
    )
}
export function Badge({
    children,
    tone = 'slate',
}: {
    children: ReactNode
    tone?: 'emerald' | 'blue' | 'amber' | 'rose' | 'slate'
}) {
    return <span className={`badge badge-${tone}`}>{children}</span>
}
const semanticColors = {
    Emerald: '#e4efe9',
    Blue: '#e4edf7',
    Amber: '#f9ebdb',
    Rose: '#f6e5e9',
} satisfies Record<TeamMember['color'], string>
const colors = ['#e4efe9', '#eee7f7', '#f9ebdb', '#e4edf7', '#f6e5e9']
export function Avatar({
    name,
    size = 'md',
    color,
}: {
    name: string
    size?: 'sm' | 'md' | 'lg'
    color?: TeamMember['color']
}) {
    const initials = name
        .trim()
        .split(/\s+/)
        .map((n) => n[0])
        .slice(0, 2)
        .join('')
        .toUpperCase()
    const index =
        [...name].reduce((n, c) => n + c.charCodeAt(0), 0) % colors.length
    return (
        <span
            aria-hidden="true"
            className={`avatar avatar-${size}`}
            style={{
                backgroundColor: color ? semanticColors[color] : colors[index],
            }}
        >
            {initials || '?'}
        </span>
    )
}
export function EmptyState({
    title,
    description,
    action,
}: {
    title: string
    description: string
    action?: ReactNode
}) {
    return (
        <div className="flex min-h-52 flex-col items-center justify-center gap-3 p-8 text-center">
            <span className="rounded-2xl bg-slate-100 p-3 text-slate-400">
                <Inbox size={24} />
            </span>
            <h3 className="font-semibold">{title}</h3>
            <p className="max-w-sm text-sm text-slate-500">{description}</p>
            {action}
        </div>
    )
}
export function PageHeading({
    eyebrow,
    title,
    description,
    actions,
}: {
    eyebrow?: string
    title: string
    description?: string
    actions?: ReactNode
}) {
    return (
        <div className="page-heading">
            <div>
                {eyebrow && <p className="eyebrow mb-2">{eyebrow}</p>}
                <h1>{title}</h1>
                {description && (
                    <p className="mt-2 text-sm leading-6 text-slate-500">
                        {description}
                    </p>
                )}
            </div>
            {actions && (
                <div className="flex flex-wrap items-center gap-2">
                    {actions}
                </div>
            )}
        </div>
    )
}
export function formatMoney(value: number, compact = false) {
    return new Intl.NumberFormat('en-US', {
        style: 'currency',
        currency: 'USD',
        maximumFractionDigits: 0,
        notation: compact ? 'compact' : 'standard',
    }).format(value)
}
export function formatDate(value: string) {
    if (!value) return 'Not set'
    const date = new Date(value.length === 10 ? `${value}T12:00:00Z` : value)
    return Number.isNaN(date.getTime())
        ? 'Not set'
        : date.toLocaleDateString('en-US', {
              month: 'short',
              day: 'numeric',
              timeZone: 'UTC',
          })
}
export function exportCsv(
    filename: string,
    headers: string[],
    rows: (string | number | boolean)[][],
) {
    // Guard spreadsheet formula interpretation, including after leading whitespace.
    const cell = (value: string | number | boolean) => {
        const raw = String(value)
        const safe = /^[\s]*[=+@-]/.test(raw) ? `'${raw}` : raw
        return `"${safe.replace(/"/g, '""')}"`
    }
    const csv =
        '\uFEFF' +
        [headers, ...rows].map((row) => row.map(cell).join(',')).join('\r\n')
    const url = URL.createObjectURL(
        new Blob([csv], { type: 'text/csv;charset=utf-8' }),
    )
    const link = document.createElement('a')
    link.href = url
    link.download = filename
    link.click()
    setTimeout(() => URL.revokeObjectURL(url), 1000)
}
