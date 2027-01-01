import { useState } from 'react'
import { useCrm, type Company, type CrmSnapshot } from '../../Shared/store'
import {
    Form,
    createField,
    Owner,
    emptyId,
    useNumberDraft,
} from '../../Shared/form'
const Field = createField<Company>()
export function CompanyForm({
    value,
    close,
}: {
    value: Company
    close: () => void
}) {
    const [draft, set] = useState(value)
    const { saveCompany } = useCrm()
    const employees = useNumberDraft<Company>(value.employees)
    const revenue = useNumberDraft<Company>(value.annualRevenue)
    const change = <K extends keyof Company>(key: K, value: Company[K]) =>
        set((previous) => ({ ...previous, [key]: value }))
    return (
        <Form
            title={value.id !== emptyId ? 'Edit company' : 'New company'}
            entity="company"
            close={close}
            save={async () => {
                const count = employees.parse('employees', 'Employees')
                const amount = revenue.parse('annualRevenue', 'Annual revenue')
                if (count.error || amount.error)
                    return {
                        kind: 'validation',
                        errors: [count.error, amount.error].filter(
                            (error): error is NonNullable<typeof error> =>
                                !!error,
                        ),
                    }
                return saveCompany(
                    {
                        ...draft,
                        employees: count.value,
                        annualRevenue: amount.value,
                    },
                    value.id === emptyId ? null : value,
                )
            }}
        >
            <Field name="name" label="Name">
                <input
                    autoFocus
                    required
                    value={draft.name}
                    onChange={(e) => change('name', e.target.value)}
                />
            </Field>
            <Field name="industry" label="Industry">
                <input
                    required
                    value={draft.industry}
                    onChange={(e) => change('industry', e.target.value)}
                    placeholder="e.g. Software"
                />
            </Field>
            <Field name="website" label="Website">
                <input
                    required
                    type="url"
                    value={draft.website}
                    onChange={(e) => change('website', e.target.value)}
                    placeholder="https://company.example"
                />
            </Field>
            <Field name="location" label="Location">
                <input
                    required
                    value={draft.location}
                    onChange={(e) => change('location', e.target.value)}
                    placeholder="City, country"
                />
            </Field>
            <Field name="employees" label="Employees">
                <input
                    required
                    type="number"
                    step={1}
                    value={employees.text}
                    onChange={(e) => employees.setText(e.target.value)}
                />
            </Field>
            <Field name="annualRevenue" label="Annual revenue (USD)">
                <input
                    required
                    type="number"
                    step="0.01"
                    value={revenue.text}
                    onChange={(e) => revenue.setText(e.target.value)}
                />
            </Field>
            <Owner
                value={draft.ownerId}
                change={(value) => change('ownerId', value)}
            />
        </Form>
    )
}

export function createCompanyDraft(data: CrmSnapshot): Company {
    const ownerId = data.members[0]?.id ?? emptyId
    return {
        id: emptyId,
        name: '',
        industry: '',
        website: '',
        location: '',
        ownerId,
        employees: 1,
        annualRevenue: 0,
    }
}
