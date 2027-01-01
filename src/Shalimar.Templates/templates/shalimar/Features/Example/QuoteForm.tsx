import { useRef, useState, type FormEvent } from 'react'
import type { MutationContracts } from '@generated/shalimar-types.g'
import type { MutationValidationError } from '@shalimar/runtime'
import { mutations } from '../../Shared/mutations'

type Input = MutationContracts['quoteOrder']['input']
// Pointer paths are checked against generated nested input keys, including array indices.
type Pointer<T> = T extends readonly (infer Item)[]
    ? `/${number}` | `/${number}${Pointer<Item>}`
    : T extends object
        ? { [K in keyof T & string]: `/${K}` | `/${K}${Pointer<NonNullable<T[K]>>}` }[keyof T & string]
        : never
const fields = { name: '/customer/name', quantity: '/lines/0/quantity' } as const satisfies Record<string, Pointer<Input>>

export function QuoteForm() {
    const [name, setName] = useState('Ada')
    const [quantity, setQuantity] = useState('2')
    const [pending, setPending] = useState(false)
    const [message, setMessage] = useState('')
    const [errors, setErrors] = useState<readonly MutationValidationError[]>([])
    const nameInput = useRef<HTMLInputElement>(null)
    const quantityInput = useRef<HTMLInputElement>(null)
    const summary = useRef<HTMLDivElement>(null)
    const inFlight = useRef(false)
    const fieldErrors = (path: Pointer<Input>) => errors.filter(error => error.path === path)
    function clearField(path: Pointer<Input>) {
        setErrors(previous => previous.filter(error => error.path !== path))
        setMessage('')
    }
    function showErrors(next: readonly MutationValidationError[]) {
        setErrors(next)
        // Focus after React has connected the error descriptions to their controls.
        requestAnimationFrame(() => {
            if (next.some(error => error.path === fields.name)) nameInput.current?.focus()
            else if (next.some(error => error.path === fields.quantity)) quantityInput.current?.focus()
            else summary.current?.focus()
        })
    }
    async function submit(event: FormEvent) {
        event.preventDefault()
        if (inFlight.current) return
        setMessage('')
        // Empty/invalid numeric drafts are not numeric JSON. Do not coerce '' to zero.
        // Range and name business rules remain authoritative in C#.
        const value = quantity.trim() === '' ? NaN : Number(quantity)
        if (!Number.isSafeInteger(value)) {
            showErrors([
                ...errors.filter(error => error.path !== fields.quantity),
                { path: fields.quantity, code: 'input', message: 'Enter a whole-number quantity.' },
            ])
            return
        }
        inFlight.current = true
        setPending(true)
        setErrors([])
        try {
            const input: Input = { customer: { name, email: null }, lines: [{ product: 'notebook', quantity: value }], notes: { source: 'example', delivery: null } }
            const outcome = await mutations.execute('quoteOrder', { params: { catalog: 'demo' }, input })
            switch (outcome.kind) {
                case 'success': setMessage(`${outcome.data.customerName}: ${outcome.data.itemCount} items, total ${outcome.data.total.toFixed(2)}`); break
                case 'validation': showErrors(outcome.errors); break
                case 'rejected': setMessage(outcome.error.message); break
                case 'incompatible': setMessage('The application has changed. Reload before submitting again.'); break
                case 'blocked': setMessage('The server rejected this request before running it.'); break
                case 'not-dispatched': setMessage('The request was not sent.'); break
                case 'unknown': setMessage('The result is unknown. No automatic retry was attempted.'); break
            }
        } catch {
            setMessage('The result is unknown. No automatic retry was attempted.')
        } finally {
            inFlight.current = false
            setPending(false)
        }
    }
    return <section>
        <h2>Quote a notebook order</h2>
        <p>This example calculates a quote; it does not place or save an order.</p>
        <form onSubmit={submit} noValidate aria-busy={pending}>
            {errors.length > 0 && <div ref={summary} role="alert" tabIndex={-1} aria-label="Quote validation errors">
                <h3>Check your quote</h3>
                <ul>{errors.map((error, index) => <li key={`${error.path}:${index}`}>
                    {error.path === fields.name || error.path === fields.quantity
                        ? <a href={error.path === fields.name ? '#quote-name' : '#quote-quantity'} onClick={event => {
                            event.preventDefault()
                            ;(error.path === fields.name ? nameInput : quantityInput).current?.focus()
                        }}>{error.message}</a>
                        : error.message}
                </li>)}</ul>
            </div>}
            <label htmlFor="quote-name">Customer name</label>
            <input id="quote-name" ref={nameInput} disabled={pending} value={name}
                aria-invalid={fieldErrors(fields.name).length > 0}
                aria-describedby={fieldErrors(fields.name).length ? 'quote-name-errors' : undefined}
                onChange={event => { setName(event.target.value); clearField(fields.name) }} />
            <div id="quote-name-errors">{fieldErrors(fields.name).map((error, index) => <p key={index}>{error.message}</p>)}</div>
            <label htmlFor="quote-quantity">Quantity</label>
            <input id="quote-quantity" ref={quantityInput} disabled={pending} type="text" inputMode="numeric" value={quantity}
                aria-invalid={fieldErrors(fields.quantity).length > 0}
                aria-describedby={fieldErrors(fields.quantity).length ? 'quote-quantity-errors' : undefined}
                onChange={event => { setQuantity(event.target.value); clearField(fields.quantity) }} />
            <div id="quote-quantity-errors">{fieldErrors(fields.quantity).map((error, index) => <p key={index}>{error.message}</p>)}</div>
            <button disabled={pending} type="submit">{pending ? 'Calculating…' : 'Calculate quote'}</button>
        </form>
        <p role="status" data-testid="quote-result">{message}</p>
    </section>
}
