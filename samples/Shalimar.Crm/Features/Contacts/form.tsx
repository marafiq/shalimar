import { useState } from 'react'
import { useCrm, type Contact, type CrmSnapshot } from '../../Shared/store'
import { Form, createField, Choice, Owner, emptyId } from '../../Shared/form'
const Field = createField<Contact>()
export function ContactForm({
    value,
    close,
}: {
    value: Contact
    close: () => void
}) {
    const [draft, set] = useState(value)
    const [tags, setTags] = useState(value.tags.join(', '))
    const { data, saveContact } = useCrm()
    const change = <K extends keyof Contact>(key: K, value: Contact[K]) =>
        set((previous) => ({ ...previous, [key]: value }))
    return (
        <Form
            title={value.id !== emptyId ? 'Edit contact' : 'New contact'}
            entity="contact"
            close={close}
            save={() =>
                saveContact(
                    {
                        ...draft,
                        tags: tags
                            .split(',')
                            .map((x) => x.trim())
                            .filter(Boolean),
                    },
                    value.id === emptyId ? null : value,
                )
            }
        >
            <Field name="name" label="Name">
                <input
                    autoFocus
                    required
                    value={draft.name}
                    onChange={(e) => change('name', e.target.value)}
                    placeholder="e.g. Jordan Lee"
                />
            </Field>
            <Field name="email" label="Email">
                <input
                    required
                    type="email"
                    value={draft.email}
                    onChange={(e) => change('email', e.target.value)}
                    placeholder="jordan@company.example"
                />
            </Field>
            <Field name="role" label="Role">
                <input
                    value={draft.role}
                    onChange={(e) => change('role', e.target.value)}
                    placeholder="Head of partnerships"
                />
            </Field>
            <Field name="phone" label="Phone">
                <input
                    type="tel"
                    value={draft.phone}
                    onChange={(e) => change('phone', e.target.value)}
                    placeholder="+1 555 010 0100"
                />
            </Field>
            <Field name="companyId" label="Company">
                <select
                    value={draft.companyId ?? ''}
                    onChange={(e) =>
                        change('companyId', e.target.value || null)
                    }
                >
                    <option value="">No company</option>
                    {data.companies.map((c) => (
                        <option key={c.id} value={c.id}>
                            {c.name}
                        </option>
                    ))}
                </select>
            </Field>
            <Field name="status" label="Status">
                <Choice
                    options={data.options.contactStatuses}
                    value={draft.status}
                    change={(value) => change('status', value)}
                />
            </Field>
            <Owner
                value={draft.ownerId}
                change={(value) => change('ownerId', value)}
            />
            <Field name="lastContact" label="Last contact">
                <input
                    required
                    type="date"
                    value={draft.lastContact}
                    onChange={(e) => change('lastContact', e.target.value)}
                />
            </Field>
            <Field name="tags" label="Tags (comma separated)" full>
                <input
                    value={tags}
                    onChange={(e) => setTags(e.target.value)}
                    placeholder="Decision maker, Enterprise"
                />
            </Field>
            <Field name="notes" label="Notes" full>
                <textarea
                    rows={4}
                    value={draft.notes}
                    onChange={(e) => change('notes', e.target.value)}
                    placeholder="A little context for your next conversation…"
                />
            </Field>
        </Form>
    )
}

export function createContactDraft(data: CrmSnapshot): Contact {
    const ownerId = data.members[0]?.id ?? emptyId
    return {
        id: emptyId,
        name: '',
        email: '',
        phone: '',
        role: '',
        companyId: null,
        status: 'Lead',
        ownerId,
        lastContact: data.today,
        notes: '',
        tags: [],
    }
}
