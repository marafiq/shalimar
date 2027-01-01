import { useState } from 'react'
import { useCrm, type Deal, type CrmSnapshot } from '../../Shared/store'
import {
    Form,
    createField,
    Choice,
    Owner,
    emptyId,
    useNumberDraft,
} from '../../Shared/form'
const Field = createField<Deal>()
export function DealForm({ value, close }: { value: Deal; close: () => void }) {
    const [draft, set] = useState(value)
    const { data, saveDeal } = useCrm()
    const amount = useNumberDraft<Deal>(value.value)
    const probability = useNumberDraft<Deal>(value.probability)
    const change = <K extends keyof Deal>(key: K, value: Deal[K]) =>
        set((previous) => ({ ...previous, [key]: value }))
    return (
        <Form
            title={value.id !== emptyId ? 'Edit deal' : 'New deal'}
            entity="deal"
            close={close}
            save={async () => {
                const parsedAmount = amount.parse('value', 'Value')
                const parsedProbability = probability.parse(
                    'probability',
                    'Probability',
                )
                if (parsedAmount.error || parsedProbability.error)
                    return {
                        kind: 'validation',
                        errors: [
                            parsedAmount.error,
                            parsedProbability.error,
                        ].filter(
                            (error): error is NonNullable<typeof error> =>
                                !!error,
                        ),
                    }
                return saveDeal(
                    {
                        ...draft,
                        value: parsedAmount.value,
                        probability: parsedProbability.value,
                    },
                    value.id === emptyId ? null : value,
                )
            }}
        >
            <Field name="name" label="Name" full>
                <input
                    autoFocus
                    required
                    value={draft.name}
                    onChange={(e) => change('name', e.target.value)}
                    placeholder="e.g. Enterprise partnership"
                />
            </Field>
            <Field name="companyId" label="Company (optional)">
                <select
                    value={draft.companyId ?? ''}
                    onChange={(e) =>
                        set((previous) => ({
                            ...previous,
                            companyId: e.target.value || null,
                            contactId: null,
                        }))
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
            <Field name="contactId" label="Contact">
                <select
                    value={draft.contactId ?? ''}
                    onChange={(e) =>
                        change('contactId', e.target.value || null)
                    }
                >
                    <option value="">No contact</option>
                    {data.contacts
                        .filter((c) => c.companyId === draft.companyId)
                        .map((c) => (
                            <option key={c.id} value={c.id}>
                                {c.name}
                            </option>
                        ))}
                </select>
            </Field>
            <Field name="value" label="Value (USD)">
                <input
                    required
                    type="number"
                    step="0.01"
                    value={amount.text}
                    onChange={(e) => amount.setText(e.target.value)}
                />
            </Field>
            <Field name="stage" label="Stage">
                <Choice
                    options={data.options.dealStages}
                    value={draft.stage}
                    change={(stage) => {
                        probability.setText(
                            String(
                                data.options.dealStages.find(
                                    (option) => option.value === stage,
                                )!.defaultProbability,
                            ),
                        )
                        set((previous) => ({
                            ...previous,
                            stage,
                            probability: data.options.dealStages.find(
                                (option) => option.value === stage,
                            )!.defaultProbability,
                        }))
                    }}
                />
            </Field>
            <Field name="probability" label="Probability (%)">
                <input
                    required
                    type="number"
                    step={1}
                    value={probability.text}
                    onChange={(e) => probability.setText(e.target.value)}
                />
            </Field>
            <Field name="closeDate" label="Close date">
                <input
                    required
                    type="date"
                    value={draft.closeDate}
                    onChange={(e) => change('closeDate', e.target.value)}
                />
            </Field>
            <Owner
                value={draft.ownerId}
                change={(value) => change('ownerId', value)}
            />
            <Field name="notes" label="Notes" full>
                <textarea
                    rows={3}
                    value={draft.notes}
                    onChange={(e) => change('notes', e.target.value)}
                />
            </Field>
        </Form>
    )
}

export function createDealDraft(data: CrmSnapshot): Deal {
    const ownerId = data.members[0]?.id ?? emptyId
    return {
        id: emptyId,
        name: '',
        companyId: data.companies[0]?.id ?? null,
        contactId: null,
        stage: 'Lead',
        ownerId,
        closeDate: data.today,
        notes: '',
        value: 0,
        probability: data.options.dealStages.find(
            (stage) => stage.value === 'Lead',
        )!.defaultProbability,
    }
}
