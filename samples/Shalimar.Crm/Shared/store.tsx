import {
    createContext,
    useContext,
    useEffect,
    useRef,
    useState,
    type ReactNode,
} from 'react'
import type { ComponentProps } from '@generated/shalimar-types.g'
import type {
    MutationOutcome,
    MutationValidationError,
} from '@shalimar/runtime'
import { mutations } from './mutations'
import { CheckCircle2, X } from 'lucide-react'
export type CrmSnapshot = ComponentProps['dashboardProps']['data']
export type Contact = CrmSnapshot['contacts'][number]
export type Company = CrmSnapshot['companies'][number]
export type Deal = CrmSnapshot['deals'][number]
export type CrmTask = CrmSnapshot['tasks'][number]
export type Activity = CrmSnapshot['activities'][number]
export type TeamMember = CrmSnapshot['members'][number]
type EntityKey = 'contacts' | 'companies' | 'deals' | 'tasks'
const storageKey = 'shalimar-crm-data-v2'
const preferenceKey = 'shalimar-crm-preferences'
function matchesShape(value: unknown, sample: unknown, field = ''): boolean {
    if (value === null && (field === 'companyId' || field === 'contactId'))
        return true
    if (sample === null) return value === null || typeof value === 'string'
    if (Array.isArray(sample))
        return (
            Array.isArray(value) &&
            value.length <= 2000 &&
            (sample.length === 0
                ? value.every((x) => typeof x === 'string')
                : value.every((x) => matchesShape(x, sample[0])))
        )
    if (sample && typeof sample === 'object')
        return (
            !!value &&
            typeof value === 'object' &&
            !Array.isArray(value) &&
            Object.keys(value).length === Object.keys(sample).length &&
            Object.entries(sample).every(
                ([key, child]) =>
                    Object.hasOwn(value, key) &&
                    matchesShape(
                        (value as Record<string, unknown>)[key],
                        child,
                        key,
                    ),
            )
        )
    return (
        typeof value === typeof sample &&
        (typeof value !== 'number' || Number.isFinite(value)) &&
        (typeof value !== 'string' || value.length <= 10000)
    )
}
function readData(seed: CrmSnapshot): { data: CrmSnapshot; warning: string } {
    try {
        const raw = localStorage.getItem(storageKey)
        if (!raw) return { data: seed, warning: '' }
        if (raw.length > 4_000_000) throw new Error('Storage is too large')
        const candidate: unknown = JSON.parse(raw)
        if (!matchesShape(candidate, seed))
            throw new Error('Invalid stored data')
        // Shape checking establishes collection/member types; validate finite domains next.
        const value = candidate as CrmSnapshot
        const choices = seed.options
        if (
            !value.contacts.every((item) =>
                choices.contactStatuses.some(
                    (option) => option.value === item.status,
                ),
            ) ||
            !value.deals.every((item) =>
                choices.dealStages.some(
                    (option) => option.value === item.stage,
                ),
            ) ||
            !value.tasks.every(
                (item) =>
                    choices.taskKinds.some(
                        (option) => option.value === item.type,
                    ) &&
                    choices.taskPriorities.some(
                        (option) => option.value === item.priority,
                    ),
            ) ||
            !value.activities.every((item) =>
                choices.activityKinds.some(
                    (option) => option.value === item.kind,
                ),
            )
        )
            throw new Error('Invalid saved domain value')
        const collections = [
            value.contacts,
            value.companies,
            value.deals,
            value.tasks,
            value.activities,
        ]
        const guid =
            /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i
        for (const rows of collections) {
            if (
                new Set(rows.map((item) => item.id)).size !== rows.length ||
                rows.some(
                    (item) =>
                        !guid.test(item.id) ||
                        !seed.members.some(
                            (member) => member.id === item.ownerId,
                        ),
                )
            )
                throw new Error('Invalid saved identity')
        }
        if (
            value.contacts.some(
                (item) =>
                    item.companyId !== null &&
                    !value.companies.some(
                        (company) => company.id === item.companyId,
                    ),
            ) ||
            value.deals.some(
                (item) =>
                    (item.companyId !== null &&
                        !value.companies.some(
                            (company) => company.id === item.companyId,
                        )) ||
                    (item.contactId !== null &&
                        !value.contacts.some(
                            (contact) =>
                                contact.id === item.contactId &&
                                contact.companyId === item.companyId,
                        )),
            ) ||
            value.tasks.some(
                (item) =>
                    item.contactId !== null &&
                    !value.contacts.some(
                        (contact) => contact.id === item.contactId,
                    ),
            )
        )
            throw new Error('Invalid saved relationship')
        // Option definitions, team identities and the demo clock always come from C#.
        return {
            data: {
                ...value,
                options: seed.options,
                members: seed.members,
                today: seed.today,
            },
            warning: '',
        }
    } catch {
        return {
            data: seed,
            warning:
                'Saved demo data could not be read. Showing the original sample data.',
        }
    }
}
export type SaveResult<T> =
    | { kind: 'success'; data: T }
    | { kind: 'validation'; errors: readonly MutationValidationError[] }
    | { kind: 'failure'; message: string }
type Store = {
    data: CrmSnapshot
    feedback: string
    saveContact: (
        input: Contact,
        expected: Contact | null,
    ) => Promise<SaveResult<Contact>>
    saveCompany: (
        input: Company,
        expected: Company | null,
    ) => Promise<SaveResult<Company>>
    saveDeal: (input: Deal, expected: Deal | null) => Promise<SaveResult<Deal>>
    saveTask: (
        input: CrmTask,
        expected: CrmTask | null,
    ) => Promise<SaveResult<CrmTask>>
    removeContact: (id: string) => boolean
    removeCompany: (id: string) => boolean
    removeDeal: (id: string) => boolean
    removeTask: (id: string) => boolean
    resetDemo: () => boolean
    notify: (message: string) => void
}
const StoreContext = createContext<Store | null>(null)
export function useCrm() {
    const value = useContext(StoreContext)
    if (!value) throw new Error('CRM provider missing')
    return value
}
export function CrmProvider({
    initialData,
    children,
}: {
    initialData: CrmSnapshot
    children: ReactNode
}) {
    const [initial] = useState(() => readData(initialData))
    const [data, setData] = useState(initial.data)
    const [message, setMessage] = useState(initial.warning)
    const current = useRef(data)
    const epoch = useRef(0)
    const inFlight = useRef(new Set<string>())
    const mounted = useRef(true)
    const notify = (text: string) => setMessage(text)
    useEffect(() => {
        mounted.current = true
        return () => {
            mounted.current = false
            epoch.current++
        }
    }, [])
    useEffect(() => {
        if (!message) return
        const timeout = setTimeout(() => setMessage(''), 9000)
        return () => clearTimeout(timeout)
    }, [message])
    useEffect(() => {
        const listener = (event: StorageEvent) => {
            if (event.key === storageKey) {
                const next = readData(initialData)
                epoch.current++
                current.current = next.data
                setData(next.data)
                if (next.warning) notify(next.warning)
            }
        }
        window.addEventListener('storage', listener)
        return () => window.removeEventListener('storage', listener)
    }, [initialData])
    function commit(next: CrmSnapshot, success: string) {
        try {
            localStorage.setItem(storageKey, JSON.stringify(next))
        } catch {
            notify(
                'Browser storage is unavailable or full. Your change was not saved.',
            )
            return false
        }
        current.current = next
        setData(next)
        notify(success)
        return true
    }
    function relationshipError(
        key: EntityKey,
        value: Contact | Company | Deal | CrmTask,
    ): MutationValidationError | null {
        const snapshot = current.current
        if (
            'companyId' in value &&
            value.companyId &&
            !snapshot.companies.some((c) => c.id === value.companyId)
        ) {
            return {
                path: '/companyId',
                code: 'relationship',
                message: 'Choose an existing company before saving.',
            }
        }
        if (
            'contactId' in value &&
            value.contactId &&
            !snapshot.contacts.some((c) => c.id === value.contactId)
        ) {
            return {
                path: '/contactId',
                code: 'relationship',
                message: 'Choose an existing contact before saving.',
            }
        }
        if ('stage' in value) {
            const deal = value
            if (
                deal.contactId &&
                snapshot.contacts.find((c) => c.id === deal.contactId)
                    ?.companyId !== deal.companyId
            ) {
                return {
                    path: '/contactId',
                    code: 'relationship',
                    message: 'The deal contact must belong to its company.',
                }
            }
        }
        if (
            'status' in value &&
            snapshot.deals.some(
                (deal) =>
                    deal.contactId === value.id &&
                    deal.companyId !== value.companyId,
            )
        ) {
            return {
                path: '/companyId',
                code: 'relationship',
                message:
                    'Reassign this contact’s linked deals before changing its company.',
            }
        }
        if (!snapshot.members.some((m) => m.id === value.ownerId)) {
            return {
                path: '/ownerId',
                code: 'relationship',
                message: 'Choose an existing owner before saving.',
            }
        }
        return null
    }
    async function finish<T extends Contact | Company | Deal | CrmTask>(
        key: EntityKey,
        input: T,
        expected: T | null,
        operation: () => Promise<MutationOutcome<T, { message: string }>>,
    ): Promise<SaveResult<T>> {
        const invalid = relationshipError(key, input)
        if (invalid) {
            notify(invalid.message)
            return { kind: 'validation', errors: [invalid] }
        }
        const fail = (message: string): SaveResult<T> => {
            notify(message)
            return { kind: 'failure', message }
        }
        const recordKey = `${key}:${input.id}`
        const currentRecord = () =>
            current.current[key].find((row) => row.id === input.id)
        if (inFlight.current.has(recordKey)) {
            return fail(
                'This record is already being saved. Wait for it to finish, then reopen the editor.',
            )
        }
        if (
            expected
                ? currentRecord() !== expected
                : input.id !== '00000000-0000-0000-0000-000000000000'
        ) {
            return fail(
                'This record changed while you were editing. Reopen it to review the latest version.',
            )
        }
        inFlight.current.add(recordKey)
        try {
            const version = epoch.current
            let outcome: MutationOutcome<T, { message: string }>
            try {
                outcome = await operation()
            } catch {
                return fail(
                    'The service could not be reached. Your change was not saved.',
                )
            }
            if (!mounted.current)
                return {
                    kind: 'failure',
                    message: 'Editor closed before saving finished.',
                }
            if (version !== epoch.current) {
                return fail(
                    'The workspace changed while saving. Review the record and try again.',
                )
            }
            if (outcome.kind === 'success') {
                if (expected && currentRecord() !== expected) {
                    return fail(
                        'This record changed while saving. Reopen it to review the latest version.',
                    )
                }
                const invalid = relationshipError(key, outcome.data)
                if (invalid) {
                    notify(invalid.message)
                    return { kind: 'validation', errors: [invalid] }
                }
                const next = current.current
                const collection: (Contact | Company | Deal | CrmTask)[] = [
                    ...next[key],
                ]
                const index = collection.findIndex(
                    (row) => row.id === outcome.data.id,
                )
                if (
                    input.id !== '00000000-0000-0000-0000-000000000000' &&
                    index === -1
                ) {
                    return fail(
                        'This record was removed while you were editing.',
                    )
                }
                if (index === -1) collection.unshift(outcome.data)
                else collection[index] = outcome.data
                const label =
                    key === 'companies'
                        ? 'Company'
                        : key === 'contacts'
                          ? 'Contact'
                          : key === 'deals'
                            ? 'Deal'
                            : 'Task'
                const name =
                    'name' in outcome.data
                        ? outcome.data.name
                        : outcome.data.title
                const activity: Activity = {
                    id: crypto.randomUUID(),
                    kind: 'Note',
                    title: `${label} ${input.id !== '00000000-0000-0000-0000-000000000000' ? 'updated' : 'added'}`,
                    detail: name,
                    date: next.today,
                    contactId:
                        key === 'contacts'
                            ? outcome.data.id
                            : 'contactId' in outcome.data
                              ? outcome.data.contactId
                              : null,
                    companyId:
                        key === 'companies'
                            ? outcome.data.id
                            : 'companyId' in outcome.data
                              ? outcome.data.companyId
                              : null,
                    ownerId: outcome.data.ownerId,
                }
                const saved = commit(
                    {
                        ...next,
                        [key]: collection,
                        activities: [activity, ...next.activities].slice(
                            0,
                            200,
                        ),
                    },
                    `${label} saved in this browser.`,
                )
                return saved
                    ? { kind: 'success', data: outcome.data }
                    : {
                          kind: 'failure',
                          message:
                              'Browser storage is unavailable or full. Your change was not saved.',
                      }
            }
            if (outcome.kind === 'validation') {
                notify(outcome.errors.map((error) => error.message).join(' '))
                return outcome
            }
            const error =
                outcome.kind === 'rejected'
                    ? outcome.error.message
                    : outcome.kind === 'incompatible'
                      ? 'A new version is available. Reload the page before saving.'
                      : outcome.kind === 'unknown'
                        ? 'The server response could not be confirmed. No browser changes were saved. Check your connection before trying again.'
                        : 'The request was not accepted. Reload the page and try again.'
            return fail(error)
        } finally {
            inFlight.current.delete(recordKey)
        }
    }
    function remove(key: EntityKey, id: string) {
        const next = current.current
        if (
            key === 'contacts' &&
            (next.deals.some((d) => d.contactId === id) ||
                next.tasks.some((t) => t.contactId === id))
        ) {
            notify(
                'This contact has linked deals or tasks. Reassign or remove them first.',
            )
            return false
        }
        if (
            key === 'companies' &&
            (next.contacts.some((c) => c.companyId === id) ||
                next.deals.some((d) => d.companyId === id))
        ) {
            notify(
                'This company has linked contacts or deals. Reassign or remove them first.',
            )
            return false
        }
        if (!next[key].some((row) => row.id === id)) return false
        return commit(
            { ...next, [key]: next[key].filter((row) => row.id !== id) },
            'Record removed from this browser.',
        )
    }
    const value: Store = {
        data,
        feedback: message,
        saveContact: (input, expected) =>
            finish('contacts', input, expected, () =>
                mutations.execute('saveContact', {
                    params: {},
                    input,
                    signal: AbortSignal.timeout(15000),
                }),
            ),
        saveCompany: (input, expected) =>
            finish('companies', input, expected, () =>
                mutations.execute('saveCompany', {
                    params: {},
                    input,
                    signal: AbortSignal.timeout(15000),
                }),
            ),
        saveDeal: (input, expected) =>
            finish('deals', input, expected, () =>
                mutations.execute('saveDeal', {
                    params: {},
                    input,
                    signal: AbortSignal.timeout(15000),
                }),
            ),
        saveTask: (input, expected) =>
            finish('tasks', input, expected, () =>
                mutations.execute('saveTask', {
                    params: {},
                    input,
                    signal: AbortSignal.timeout(15000),
                }),
            ),
        removeContact: (id) => remove('contacts', id),
        removeCompany: (id) => remove('companies', id),
        removeDeal: (id) => remove('deals', id),
        removeTask: (id) => remove('tasks', id),
        resetDemo: () => {
            epoch.current++
            return commit(
                initialData,
                'Demo reset. You’re back to the original sample data.',
            )
        },
        notify,
    }
    return (
        <StoreContext.Provider value={value}>
            {children}
            <div className="toast-region" role="status" aria-live="polite">
                {message && (
                    <div className="toast">
                        <CheckCircle2
                            size={19}
                            className="shrink-0 text-emerald-600"
                        />
                        <span>{message}</span>
                        <button
                            aria-label="Dismiss notification"
                            onClick={() => setMessage('')}
                        >
                            <X size={16} />
                        </button>
                    </div>
                )}
            </div>
        </StoreContext.Provider>
    )
}
export type Preferences = {
    workspaceName: string
    displayName: string
    email: string
    compactRows: boolean
    weekStart: 'Monday' | 'Sunday'
}
const defaults: Preferences = {
    workspaceName: 'Acme Studio',
    displayName: 'Alex Morgan',
    email: 'alex@acme.example',
    compactRows: false,
    weekStart: 'Monday',
}
function readPreferences(): Preferences {
    try {
        const value: unknown = JSON.parse(
            localStorage.getItem(preferenceKey) ?? 'null',
        )
        return matchesShape(value, defaults) &&
            ['Monday', 'Sunday'].includes((value as Preferences).weekStart)
            ? (value as Preferences)
            : defaults
    } catch {
        return defaults
    }
}
export function usePreferences() {
    const [preferences, setPreferences] = useState(readPreferences)
    useEffect(() => {
        const change = () => setPreferences(readPreferences())
        const storageChange = (event: StorageEvent) => {
            if (
                event.storageArea === localStorage &&
                (event.key === preferenceKey || event.key === null)
            )
                change()
        }
        window.addEventListener('crm-preferences', change)
        window.addEventListener('storage', storageChange)
        return () => {
            window.removeEventListener('crm-preferences', change)
            window.removeEventListener('storage', storageChange)
        }
    }, [])
    function savePreferences(value: Preferences) {
        localStorage.setItem(preferenceKey, JSON.stringify(value))
        window.dispatchEvent(new Event('crm-preferences'))
    }
    return { preferences, savePreferences }
}
