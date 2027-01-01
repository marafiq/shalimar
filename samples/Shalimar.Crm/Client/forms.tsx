import {
    createContext,
    useContext,
    useLayoutEffect,
    useRef,
    useState,
    type ReactNode,
    type FormEvent,
    type RefObject,
} from 'react'
import {
    X,
    Pencil,
    Building2,
    Mail,
    Phone,
    MapPin,
    BriefcaseBusiness,
    ArrowUpRight,
} from 'lucide-react'
import {
    useCrm,
    type Contact,
    type Company,
    type Deal,
    type CrmTask,
} from './store'
import { Avatar, Badge, Button, formatDate, formatMoney } from './ui'

type Editor = {
    editContact: (item?: Contact) => void
    editCompany: (item?: Company) => void
    editDeal: (item?: Deal) => void
    editTask: (item?: CrmTask) => void
    showContact: (item: Contact) => void
    showCompany: (item: Company) => void
}
type Selection =
    | { kind: 'contact'; value: Contact }
    | { kind: 'company'; value: Company }
    | { kind: 'deal'; value: Deal }
    | { kind: 'task'; value: CrmTask }
    | { kind: 'contact-detail'; value: Contact }
    | { kind: 'company-detail'; value: Company }
const emptyId = '00000000-0000-0000-0000-000000000000'
const EditorContext = createContext<Editor | null>(null)
export function useEditor() {
    const context = useContext(EditorContext)
    if (!context) throw new Error('Editor provider missing')
    return context
}
/** Close and restore focus before React removes the dialog from the DOM. */
export function useNativeDialog(
    ref: RefObject<HTMLDialogElement | null>,
    open = true,
) {
    useLayoutEffect(() => {
        if (!open || !ref.current) return
        const dialog = ref.current
        const opener = document.activeElement
        dialog.showModal()
        return () => {
            dialog.close()
            if (opener instanceof HTMLElement && opener.isConnected)
                opener.focus()
        }
    }, [open, ref])
}
export function Modal({
    title,
    children,
    close,
    wide = false,
}: {
    title: string
    children: ReactNode
    close: () => void
    wide?: boolean
}) {
    const dialog = useRef<HTMLDialogElement>(null)
    useNativeDialog(dialog)
    return (
        <dialog
            ref={dialog}
            className={`crm-dialog ${wide ? 'dialog-wide' : ''}`}
            aria-labelledby="dialog-title"
            onCancel={(event) => {
                event.preventDefault()
                close()
            }}
            onClick={(event) => {
                if (event.target === event.currentTarget) {
                    const box = event.currentTarget.getBoundingClientRect()
                    if (
                        event.clientX < box.left ||
                        event.clientX > box.right ||
                        event.clientY < box.top ||
                        event.clientY > box.bottom
                    )
                        close()
                }
            }}
        >
            <div className="dialog-header">
                <h2 id="dialog-title">{title}</h2>
                <button
                    type="button"
                    className="icon-button"
                    aria-label="Close dialog"
                    onClick={close}
                >
                    <X size={20} />
                </button>
            </div>
            {children}
        </dialog>
    )
}
export function EditorProvider({ children }: { children: ReactNode }) {
    const { data } = useCrm()
    const [selection, setSelection] = useState<Selection | null>(null)
    const ownerId = data.members[0]?.id ?? emptyId
    const editor: Editor = {
        editContact: (item) =>
            setSelection({
                kind: 'contact',
                value: item ?? {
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
                },
            }),
        editCompany: (item) =>
            setSelection({
                kind: 'company',
                value: item ?? {
                    id: emptyId,
                    name: '',
                    industry: '',
                    website: '',
                    location: '',
                    ownerId,
                    employees: 1,
                    annualRevenue: 0,
                },
            }),
        editDeal: (item) =>
            setSelection({
                kind: 'deal',
                value: item ?? {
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
                },
            }),
        editTask: (item) =>
            setSelection({
                kind: 'task',
                value: item ?? {
                    id: emptyId,
                    title: '',
                    type: 'FollowUp',
                    priority: 'Medium',
                    dueDate: data.today,
                    contactId: null,
                    ownerId,
                    completed: false,
                },
            }),
        showContact: (item) =>
            setSelection({ kind: 'contact-detail', value: item }),
        showCompany: (item) =>
            setSelection({ kind: 'company-detail', value: item }),
    }
    const close = () => setSelection(null)
    return (
        <EditorContext.Provider value={editor}>
            {children}
            {selection && (
                <div key={`${selection.kind}-${selection.value.id}`}>
                    {selection.kind === 'contact' && (
                        <ContactForm value={selection.value} close={close} />
                    )}
                    {selection.kind === 'company' && (
                        <CompanyForm value={selection.value} close={close} />
                    )}
                    {selection.kind === 'deal' && (
                        <DealForm value={selection.value} close={close} />
                    )}
                    {selection.kind === 'task' && (
                        <TaskForm value={selection.value} close={close} />
                    )}
                    {selection.kind === 'contact-detail' && (
                        <ContactDetail
                            value={
                                data.contacts.find(
                                    (x) => x.id === selection.value.id,
                                ) ?? selection.value
                            }
                            close={close}
                        />
                    )}
                    {selection.kind === 'company-detail' && (
                        <CompanyDetail
                            value={
                                data.companies.find(
                                    (x) => x.id === selection.value.id,
                                ) ?? selection.value
                            }
                            close={close}
                        />
                    )}
                </div>
            )}
        </EditorContext.Provider>
    )
}
function Field({
    label,
    children,
    full,
}: {
    label: string
    children: ReactNode
    full?: boolean
}) {
    return (
        <label className={`form-field ${full ? 'sm:col-span-2' : ''}`}>
            <span>{label}</span>
            {children}
        </label>
    )
}
function Choice<T extends string>({
    options,
    value,
    change,
}: {
    options: readonly { value: T; label: string }[]
    value: T
    change: (value: T) => void
}) {
    return (
        <select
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
function Owner({
    value,
    change,
}: {
    value: string
    change: (value: string) => void
}) {
    const { data } = useCrm()
    return (
        <Field label="Owner">
            <select
                required
                value={value}
                onChange={(e) => change(e.target.value)}
            >
                {data.members.map((member) => (
                    <option key={member.id} value={member.id}>
                        {member.name}
                    </option>
                ))}
            </select>
        </Field>
    )
}
function Form({
    title,
    save,
    children,
    close,
    entity,
}: {
    title: string
    save: () => Promise<boolean>
    children: ReactNode
    close: () => void
    entity: string
}) {
    const [busy, setBusy] = useState(false)
    const [failed, setFailed] = useState(false)
    const { feedback } = useCrm()
    const safeClose = () => {
        if (!busy) close()
    }
    async function submit(event: FormEvent) {
        event.preventDefault()
        if (busy) return
        setBusy(true)
        setFailed(false)
        try {
            if (await save()) close()
            else setFailed(true)
        } finally {
            setBusy(false)
        }
    }
    return (
        <Modal title={title} close={safeClose}>
            <form onSubmit={submit}>
                <fieldset disabled={busy} className="form-grid">
                    {children}
                </fieldset>
                {failed && (
                    <p
                        role="alert"
                        className="mx-6 rounded-lg bg-rose-50 p-3 text-sm text-rose-800"
                    >
                        {feedback ||
                            'Unable to save. Please check the form and try again.'}
                    </p>
                )}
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
function ContactForm({ value, close }: { value: Contact; close: () => void }) {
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
            <Field label="Name">
                <input
                    autoFocus
                    required
                    maxLength={120}
                    value={draft.name}
                    onChange={(e) => change('name', e.target.value)}
                    placeholder="e.g. Jordan Lee"
                />
            </Field>
            <Field label="Email">
                <input
                    required
                    type="email"
                    maxLength={254}
                    value={draft.email}
                    onChange={(e) => change('email', e.target.value)}
                    placeholder="jordan@company.example"
                />
            </Field>
            <Field label="Role">
                <input
                    maxLength={120}
                    value={draft.role}
                    onChange={(e) => change('role', e.target.value)}
                    placeholder="Head of partnerships"
                />
            </Field>
            <Field label="Phone">
                <input
                    type="tel"
                    maxLength={40}
                    value={draft.phone}
                    onChange={(e) => change('phone', e.target.value)}
                    placeholder="+1 555 010 0100"
                />
            </Field>
            <Field label="Company">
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
            <Field label="Status">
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
            <Field label="Last contact">
                <input
                    required
                    type="date"
                    value={draft.lastContact}
                    onChange={(e) => change('lastContact', e.target.value)}
                />
            </Field>
            <Field label="Tags (comma separated)" full>
                <input
                    maxLength={490}
                    value={tags}
                    onChange={(e) => setTags(e.target.value)}
                    placeholder="Decision maker, Enterprise"
                />
            </Field>
            <Field label="Notes" full>
                <textarea
                    rows={4}
                    maxLength={4000}
                    value={draft.notes}
                    onChange={(e) => change('notes', e.target.value)}
                    placeholder="A little context for your next conversation…"
                />
            </Field>
        </Form>
    )
}
function CompanyForm({ value, close }: { value: Company; close: () => void }) {
    const [draft, set] = useState(value)
    const { saveCompany } = useCrm()
    const change = <K extends keyof Company>(key: K, value: Company[K]) =>
        set((previous) => ({ ...previous, [key]: value }))
    return (
        <Form
            title={value.id !== emptyId ? 'Edit company' : 'New company'}
            entity="company"
            close={close}
            save={() => saveCompany(draft, value.id === emptyId ? null : value)}
        >
            <Field label="Name">
                <input
                    autoFocus
                    required
                    maxLength={160}
                    value={draft.name}
                    onChange={(e) => change('name', e.target.value)}
                />
            </Field>
            <Field label="Industry">
                <input
                    required
                    maxLength={100}
                    value={draft.industry}
                    onChange={(e) => change('industry', e.target.value)}
                    placeholder="e.g. Software"
                />
            </Field>
            <Field label="Website">
                <input
                    required
                    type="url"
                    maxLength={500}
                    value={draft.website}
                    onChange={(e) => change('website', e.target.value)}
                    placeholder="https://company.example"
                />
            </Field>
            <Field label="Location">
                <input
                    required
                    maxLength={160}
                    value={draft.location}
                    onChange={(e) => change('location', e.target.value)}
                    placeholder="City, country"
                />
            </Field>
            <Field label="Employees">
                <input
                    required
                    type="number"
                    min={0}
                    max={10000000}
                    step={1}
                    value={draft.employees}
                    onChange={(e) =>
                        change('employees', Number(e.target.value))
                    }
                />
            </Field>
            <Field label="Annual revenue (USD)">
                <input
                    required
                    type="number"
                    min={0}
                    max={1000000000000}
                    step="0.01"
                    value={draft.annualRevenue}
                    onChange={(e) =>
                        change('annualRevenue', Number(e.target.value))
                    }
                />
            </Field>
            <Owner
                value={draft.ownerId}
                change={(value) => change('ownerId', value)}
            />
        </Form>
    )
}
function DealForm({ value, close }: { value: Deal; close: () => void }) {
    const [draft, set] = useState(value)
    const { data, saveDeal } = useCrm()
    const change = <K extends keyof Deal>(key: K, value: Deal[K]) =>
        set((previous) => ({ ...previous, [key]: value }))
    return (
        <Form
            title={value.id !== emptyId ? 'Edit deal' : 'New deal'}
            entity="deal"
            close={close}
            save={() => saveDeal(draft, value.id === emptyId ? null : value)}
        >
            <Field label="Name" full>
                <input
                    autoFocus
                    required
                    maxLength={160}
                    value={draft.name}
                    onChange={(e) => change('name', e.target.value)}
                    placeholder="e.g. Enterprise partnership"
                />
            </Field>
            <Field label="Company">
                <select
                    required
                    value={draft.companyId ?? ''}
                    onChange={(e) =>
                        set((previous) => ({
                            ...previous,
                            companyId: e.target.value || null,
                            contactId: null,
                        }))
                    }
                >
                    <option value="">Choose company</option>
                    {data.companies.map((c) => (
                        <option key={c.id} value={c.id}>
                            {c.name}
                        </option>
                    ))}
                </select>
            </Field>
            <Field label="Contact">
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
            <Field label="Value (USD)">
                <input
                    required
                    type="number"
                    min={0}
                    max={1000000000000}
                    step="0.01"
                    value={draft.value}
                    onChange={(e) => change('value', Number(e.target.value))}
                />
            </Field>
            <Field label="Stage">
                <Choice
                    options={data.options.dealStages}
                    value={draft.stage}
                    change={(stage) =>
                        set((previous) => ({
                            ...previous,
                            stage,
                            probability: data.options.dealStages.find(
                                (option) => option.value === stage,
                            )!.defaultProbability,
                        }))
                    }
                />
            </Field>
            <Field label="Probability (%)">
                <input
                    required
                    type="number"
                    min={0}
                    max={100}
                    step={1}
                    value={draft.probability}
                    onChange={(e) =>
                        change('probability', Number(e.target.value))
                    }
                />
            </Field>
            <Field label="Close date">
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
            <Field label="Notes" full>
                <textarea
                    rows={3}
                    maxLength={4000}
                    value={draft.notes}
                    onChange={(e) => change('notes', e.target.value)}
                />
            </Field>
        </Form>
    )
}
function TaskForm({ value, close }: { value: CrmTask; close: () => void }) {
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
            <Field label="Title" full>
                <input
                    autoFocus
                    required
                    maxLength={180}
                    value={draft.title}
                    onChange={(e) => change('title', e.target.value)}
                    placeholder="What needs to happen?"
                />
            </Field>
            <Field label="Type">
                <Choice
                    options={data.options.taskKinds}
                    value={draft.type}
                    change={(value) => change('type', value)}
                />
            </Field>
            <Field label="Priority">
                <Choice
                    options={data.options.taskPriorities}
                    value={draft.priority}
                    change={(value) => change('priority', value)}
                />
            </Field>
            <Field label="Due date">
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
            <Field label="Contact" full>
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
function ContactDetail({
    value,
    close,
}: {
    value: Contact
    close: () => void
}) {
    const { data } = useCrm()
    const { editContact, editDeal, editTask, showCompany } = useEditor()
    const company = data.companies.find((c) => c.id === value.companyId)
    const deals = data.deals.filter((d) => d.contactId === value.id)
    const tasks = data.tasks.filter((t) => t.contactId === value.id)
    return (
        <Modal title="Contact details" close={close}>
            <div className="p-6">
                <div className="mb-6 flex items-center gap-4">
                    <Avatar name={value.name} size="lg" />
                    <div className="min-w-0 flex-1">
                        <h3 className="text-xl font-semibold">{value.name}</h3>
                        <p className="mt-1 text-sm text-slate-500">
                            {value.role}
                        </p>
                    </div>
                    <Badge
                        tone={value.status === 'Customer' ? 'emerald' : 'blue'}
                    >
                        {value.status}
                    </Badge>
                </div>
                <div className="detail-grid">
                    <p>
                        <Mail size={16} />
                        {value.email}
                    </p>
                    <p>
                        <Phone size={16} />
                        {value.phone || 'No phone added'}
                    </p>
                    {company && (
                        <button onClick={() => showCompany(company)}>
                            <Building2 size={16} />
                            {company.name}
                            <ArrowUpRight size={14} />
                        </button>
                    )}
                    <p>
                        <BriefcaseBusiness size={16} />
                        {data.members.find((m) => m.id === value.ownerId)?.name}
                    </p>
                </div>
                <div className="my-5 flex flex-wrap gap-2">
                    {value.tags.map((tag) => (
                        <Badge key={tag}>{tag}</Badge>
                    ))}
                </div>
                <h4 className="detail-label">Notes</h4>
                <p className="mb-6 whitespace-pre-wrap rounded-xl bg-slate-50 p-4 text-sm leading-6">
                    {value.notes ||
                        'No notes yet. Edit this contact to add context.'}
                </p>
                <h4 className="detail-label">Related deals · {deals.length}</h4>
                {deals.map((deal) => (
                    <button
                        key={deal.id}
                        className="detail-row"
                        onClick={() => editDeal(deal)}
                    >
                        <span>{deal.name}</span>
                        <strong>{formatMoney(deal.value)}</strong>
                    </button>
                ))}
                {!deals.length && (
                    <p className="mb-4 text-sm text-slate-500">
                        No linked deals.
                    </p>
                )}
                <h4 className="detail-label mt-5">Tasks · {tasks.length}</h4>
                {tasks.map((task) => (
                    <button
                        key={task.id}
                        className="detail-row"
                        onClick={() => editTask(task)}
                    >
                        <span
                            className={
                                task.completed
                                    ? 'line-through text-slate-400'
                                    : ''
                            }
                        >
                            {task.title}
                        </span>
                        <span className="text-xs text-slate-500">
                            {formatDate(task.dueDate)}
                        </span>
                    </button>
                ))}
                {!tasks.length && (
                    <p className="text-sm text-slate-500">No linked tasks.</p>
                )}
            </div>
            <div className="dialog-footer">
                <Button onClick={close}>Close</Button>
                <Button variant="primary" onClick={() => editContact(value)}>
                    <Pencil size={15} />
                    Edit contact
                </Button>
            </div>
        </Modal>
    )
}
function CompanyDetail({
    value,
    close,
}: {
    value: Company
    close: () => void
}) {
    const { data } = useCrm()
    const { editCompany, showContact, editDeal } = useEditor()
    const contacts = data.contacts.filter((c) => c.companyId === value.id)
    const deals = data.deals.filter((d) => d.companyId === value.id)
    return (
        <Modal title="Company details" close={close}>
            <div className="p-6">
                <div className="mb-6 flex items-center gap-4">
                    <Avatar name={value.name} size="lg" />
                    <div>
                        <h3 className="text-xl font-semibold">{value.name}</h3>
                        <p className="mt-1 text-sm text-slate-500">
                            {value.industry}
                        </p>
                    </div>
                </div>
                <div className="detail-grid">
                    <p>
                        <MapPin size={16} />
                        {value.location}
                    </p>
                    <p>
                        <Building2 size={16} />
                        {value.employees.toLocaleString()} employees
                    </p>
                    <p>{value.website}</p>
                    <p>{formatMoney(value.annualRevenue)} annual revenue</p>
                </div>
                <h4 className="detail-label mt-6">
                    People · {contacts.length}
                </h4>
                {contacts.map((contact) => (
                    <button
                        className="detail-row"
                        key={contact.id}
                        onClick={() => showContact(contact)}
                    >
                        <span className="flex items-center gap-3">
                            <Avatar name={contact.name} size="sm" />
                            {contact.name}
                        </span>
                        <span className="text-xs text-slate-500">
                            {contact.role}
                        </span>
                    </button>
                ))}
                {!contacts.length && (
                    <p className="text-sm text-slate-500">
                        No linked contacts.
                    </p>
                )}
                <h4 className="detail-label mt-6">Deals · {deals.length}</h4>
                {deals.map((deal) => (
                    <button
                        className="detail-row"
                        key={deal.id}
                        onClick={() => editDeal(deal)}
                    >
                        <span>{deal.name}</span>
                        <strong>{formatMoney(deal.value)}</strong>
                    </button>
                ))}
                {!deals.length && (
                    <p className="text-sm text-slate-500">No linked deals.</p>
                )}
            </div>
            <div className="dialog-footer">
                <Button onClick={close}>Close</Button>
                <Button variant="primary" onClick={() => editCompany(value)}>
                    <Pencil size={15} />
                    Edit company
                </Button>
            </div>
        </Modal>
    )
}
