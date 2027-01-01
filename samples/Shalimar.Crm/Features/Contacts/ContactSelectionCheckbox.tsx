import { useEffect, useRef } from 'react'

/** Native checkbox keeps standard keyboard semantics and exposes mixed page selection. */
export function ContactSelectionCheckbox({
    checked,
    mixed = false,
    onChange,
    label,
}: {
    checked: boolean
    mixed?: boolean
    onChange(checked: boolean): void
    label: string
}) {
    const input = useRef<HTMLInputElement>(null)
    useEffect(() => {
        if (input.current) input.current.indeterminate = mixed
    }, [mixed])
    return (
        <input
            ref={input}
            type="checkbox"
            checked={checked}
            aria-checked={mixed ? 'mixed' : checked}
            aria-label={label}
            onChange={(event) => onChange(event.currentTarget.checked)}
            className="h-4 w-4 shrink-0 cursor-pointer rounded border-slate-300 accent-emerald-700"
        />
    )
}
