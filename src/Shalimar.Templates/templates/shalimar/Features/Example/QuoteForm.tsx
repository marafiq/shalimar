import { useState, type FormEvent } from 'react'
import { mutations } from '../../Client/mutations'

export function QuoteForm() {
    const [name, setName] = useState('Ada')
    const [quantity, setQuantity] = useState('2')
    const [pending, setPending] = useState(false)
    const [message, setMessage] = useState('')
    async function submit(event: FormEvent) {
        event.preventDefault()
        setPending(true)
        const outcome = await mutations.execute('quoteOrder', {
            params: { catalog: 'demo' },
            input: { customer: { name, email: null }, lines: [{ product: 'notebook', quantity: Number(quantity) }], notes: { source: 'example', delivery: null } },
        })
        setPending(false)
        switch (outcome.kind) {
            case 'success': setMessage(`${outcome.data.customerName}: ${outcome.data.itemCount} items, total ${outcome.data.total.toFixed(2)}`); break
            case 'validation': setMessage(outcome.errors.map(error => error.message).join(' ')); break
            case 'rejected': setMessage(outcome.error.message); break
            case 'incompatible': setMessage('The application has changed. Reload before submitting again.'); break
            case 'blocked': setMessage('The server rejected this request before running it.'); break
            case 'not-dispatched': setMessage('The request was not sent.'); break
            case 'unknown': setMessage('The result is unknown. No automatic retry was attempted.'); break
        }
    }
    return <section>
        <h2>Quote a notebook order</h2>
        <p>This example calculates a quote; it does not place or save an order.</p>
        <form onSubmit={submit}>
            <label>Customer name<input value={name} onChange={event => setName(event.target.value)} /></label>
            <label>Quantity<input type="number" value={quantity} onChange={event => setQuantity(event.target.value)} /></label>
            <button disabled={pending} type="submit">{pending ? 'Calculating…' : 'Calculate quote'}</button>
        </form>
        <p role="status" data-testid="quote-result">{message}</p>
    </section>
}
