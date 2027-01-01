import {
    cloneElement,
    createContext,
    useContext,
    useId,
    useLayoutEffect,
    useRef,
    useState,
    type ReactElement,
    type ReactNode,
    type FormEvent,
    type SelectHTMLAttributes,
} from 'react'
import type { MutationValidationError } from '@shalimar/runtime'
import { useCrm, type SaveResult, type Contact } from './store'
import { Modal } from './modal'
import { Button } from './ui'

export const emptyId = '00000000-0000-0000-0000-000000000000'
const ValidationContext = createContext<{
    errors: readonly MutationValidationError[]
    clear: (name: string) => void
}>({ errors: [], clear: () => {} })
const pointer = (name: string) =>
    '/' + name.replaceAll('~', '~0').replaceAll('/', '~1')

/** Bind field names to the generated wire contract; nested errors belong to their containing control. */
export function createField<T>() {
    return function Field({
        name,
        label,
        children,
        full,
    }: {
        name: Extract<keyof T, string>
        label: string
        children: ReactElement
        full?: boolean
    }) {
        const id = useId()
        const path = pointer(name)
        const validation = useContext(ValidationContext)
        const errors = validation.errors.filter(
            (error) => error.path === path || error.path.startsWith(path + '/'),
        )
        const child = children as ReactElement<{
            id?: string
            name?: string
            'aria-describedby'?: string
            'aria-invalid'?: boolean
        }>
        const errorId = id + '-errors'
        return (
            <div
                className={`form-field ${full ? 'sm:col-span-2' : ''}`}
                onChangeCapture={() => validation.clear(name)}
            >
                <label htmlFor={id}>{label}</label>
                {cloneElement(child, {
                    id,
                    name,
                    'aria-invalid': errors.length > 0 || undefined,
                    'aria-describedby':
                        [
                            child.props['aria-describedby'],
                            errors.length ? errorId : null,
                        ]
                            .filter(Boolean)
                            .join(' ') || undefined,
                })}
                {errors.length > 0 && (
                    <ul
                        id={errorId}
                        className="text-sm text-rose-700"
                        aria-live="polite"
                    >
                        {errors.map((error, index) => (
                            <li
                                key={`${error.path}:${error.code}:${index}`}
                                data-error-path={error.path}
                                data-error-code={error.code}
                            >
                                {error.message}
                            </li>
                        ))}
                    </ul>
                )}
            </div>
        )
    }
}
export function Choice<T extends string>({
    options,
    value,
    change,
    ...attributes
}: {
    options: readonly { value: T; label: string }[]
    value: T
    change: (value: T) => void
} & Omit<SelectHTMLAttributes<HTMLSelectElement>, 'value' | 'onChange'>) {
    return (
        <select
            {...attributes}
            value={value}
            onChange={(event) => {
                const option = options.find(
                    (item) => item.value === event.target.value,
                )
                if (option) change(option.value)
            }}
        >
            {options.map((option) => (
                <option key={option.value} value={option.value}>
                    {option.label}
                </option>
            ))}
        </select>
    )
}
const OwnerField = createField<Pick<Contact, 'ownerId'>>()
export function Owner({
    value,
    change,
}: {
    value: string
    change: (value: string) => void
}) {
    const { data } = useCrm()
    return (
        <OwnerField name="ownerId" label="Owner">
            <select
                required
                value={value}
                onChange={(event) => change(event.target.value)}
            >
                {data.members.map((member) => (
                    <option key={member.id} value={member.id}>
                        {member.name}
                    </option>
                ))}
            </select>
        </OwnerField>
    )
}

/** Numeric drafts remain text until submission. Only JSON-number representation is checked here;
 * domain ranges, precision and required business rules remain the C# validator's responsibility. */
type NumberField<T> = Extract<
    { [K in keyof T]: T[K] extends number ? K : never }[keyof T],
    string
>
export function useNumberDraft<T>(initial: number) {
    const [text, setText] = useState(String(initial))
    return {
        text,
        setText,
        parse(
            name: NumberField<T>,
            label: string,
        ):
            | { value: number; error?: never }
            | { error: MutationValidationError; value?: never } {
            const value = Number(text)
            if (text.trim() === '' || !Number.isFinite(value))
                return {
                    error: {
                        path: pointer(name),
                        code: 'binding.number',
                        message: `Enter a number for ${label.toLowerCase()}.`,
                    },
                }
            return { value }
        },
    }
}
export function Form({
    title,
    save,
    children,
    close,
    entity,
}: {
    title: string
    save: () => Promise<SaveResult<unknown>>
    children: ReactNode
    close: () => void
    entity: string
}) {
    const [busy, setBusy] = useState(false)
    const pending = useRef(false)
    const focusRequested = useRef(false)
    const [result, setResult] = useState<Exclude<
        SaveResult<unknown>,
        { kind: 'success' }
    > | null>(null)
    const form = useRef<HTMLFormElement>(null)
    const summaryId = useId()
    const summary = useRef<HTMLDivElement>(null)
    const errors = result?.kind === 'validation' ? result.errors : []
    useLayoutEffect(() => {
        if (!result || busy || !focusRequested.current) return
        focusRequested.current = false
        const first = form.current?.querySelector<HTMLElement>(
            '[aria-invalid="true"]',
        )
        if (first) first.focus()
        else summary.current?.focus()
    }, [result, busy])
    const clearField = (name: string) => {
        const path = pointer(name)
        setResult((previous) => {
            if (previous?.kind !== 'validation') return previous
            const remaining = previous.errors.filter(
                (error) =>
                    error.path !== path && !error.path.startsWith(path + '/'),
            )
            if (remaining.length === previous.errors.length) return previous
            return remaining.length
                ? { kind: 'validation', errors: remaining }
                : null
        })
    }
    const safeClose = () => {
        if (!pending.current) close()
    }
    async function submit(event: FormEvent) {
        event.preventDefault()
        if (pending.current) return
        pending.current = true
        setBusy(true)
        setResult(null)
        try {
            const outcome = await save()
            if (outcome.kind === 'success') close()
            else {
                focusRequested.current = true
                setResult(outcome)
            }
        } catch {
            focusRequested.current = true
            setResult({
                kind: 'failure',
                message:
                    'Unable to save. Your draft is still here. Please try again.',
            })
        } finally {
            pending.current = false
            setBusy(false)
        }
    }
    return (
        <Modal title={title} close={safeClose}>
            <form
                ref={form}
                noValidate
                onSubmit={submit}
                aria-busy={busy}
                aria-describedby={result ? summaryId : undefined}
            >
                {result && (
                    <div
                        id={summaryId}
                        ref={summary}
                        tabIndex={-1}
                        role="alert"
                        className="mx-6 mt-4 rounded-lg bg-rose-50 p-3 text-sm text-rose-800"
                    >
                        {result.kind === 'failure' ? (
                            result.message
                        ) : (
                            <>
                                <p className="font-semibold">
                                    Please correct the highlighted fields.
                                </p>
                                <ul>
                                    {result.errors.map((error, index) => (
                                        <li
                                            key={`${error.path}:${error.code}:${index}`}
                                        >
                                            {error.message}
                                        </li>
                                    ))}
                                </ul>
                            </>
                        )}
                    </div>
                )}
                <ValidationContext.Provider
                    value={{ errors, clear: clearField }}
                >
                    <fieldset disabled={busy} className="form-grid">
                        {children}
                    </fieldset>
                </ValidationContext.Provider>
                <div className="dialog-footer">
                    <p className="mr-auto text-xs text-slate-500">
                        Saved only in this browser
                    </p>
                    <Button onClick={safeClose} disabled={busy}>
                        Cancel
                    </Button>
                    <Button type="submit" variant="primary" disabled={busy}>
                        {busy ? 'Saving…' : `Save ${entity}`}
                    </Button>
                </div>
            </form>
        </Modal>
    )
}
