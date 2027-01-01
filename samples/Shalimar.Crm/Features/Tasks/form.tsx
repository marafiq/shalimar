import { useState } from 'react'
import { useCrm, type CrmTask, type CrmSnapshot } from '../../Shared/store'
import { Form, createField, Choice, Owner, emptyId } from '../../Shared/form'
const Field = createField<CrmTask>()
export function TaskForm({
    value,
    close,
}: {
    value: CrmTask
    close: () => void
}) {
    const [draft, set] = useState(value)
    const { data, saveTask } = useCrm()
    const change = <K extends keyof CrmTask>(key: K, value: CrmTask[K]) =>
        set((previous) => ({ ...previous, [key]: value }))
    return (
        <Form
            title={value.id !== emptyId ? 'Edit task' : 'New task'}
            entity="task"
            close={close}
            save={() => saveTask(draft, value.id === emptyId ? null : value)}
        >
            <Field name="title" label="Title" full>
                <input
                    autoFocus
                    required
                    value={draft.title}
                    onChange={(e) => change('title', e.target.value)}
                    placeholder="What needs to happen?"
                />
            </Field>
            <Field name="type" label="Type">
                <Choice
                    options={data.options.taskKinds}
                    value={draft.type}
                    change={(value) => change('type', value)}
                />
            </Field>
            <Field name="priority" label="Priority">
                <Choice
                    options={data.options.taskPriorities}
                    value={draft.priority}
                    change={(value) => change('priority', value)}
                />
            </Field>
            <Field name="dueDate" label="Due date">
                <input
                    required
                    type="date"
                    value={draft.dueDate}
                    onChange={(e) => change('dueDate', e.target.value)}
                />
            </Field>
            <Owner
                value={draft.ownerId}
                change={(value) => change('ownerId', value)}
            />
            <Field name="contactId" label="Contact" full>
                <select
                    value={draft.contactId ?? ''}
                    onChange={(e) =>
                        change('contactId', e.target.value || null)
                    }
                >
                    <option value="">No contact</option>
                    {data.contacts.map((c) => (
                        <option key={c.id} value={c.id}>
                            {c.name}
                        </option>
                    ))}
                </select>
            </Field>
            <label className="flex items-center gap-2 text-sm">
                <input
                    type="checkbox"
                    checked={draft.completed}
                    onChange={(e) => change('completed', e.target.checked)}
                />{' '}
                Completed
            </label>
        </Form>
    )
}

export function createCrmTaskDraft(data: CrmSnapshot): CrmTask {
    const ownerId = data.members[0]?.id ?? emptyId
    return {
        id: emptyId,
        title: '',
        type: 'FollowUp',
        priority: 'Medium',
        dueDate: data.today,
        contactId: null,
        ownerId,
        completed: false,
    }
}
