import { useEffect, useState, type FormEvent } from 'react'
import {
    Check,
    Database,
    Laptop,
    RotateCcw,
    Save,
    ShieldCheck,
    UserRound,
} from 'lucide-react'
import { useCrm, usePreferences } from '../../Shared/store'
import { Avatar, Button, PageHeading, formatDate } from '../../Shared/ui'
import { fieldClass, SectionHeading, surfaceClass } from '../../Shared/view-utils'

export default function Settings() {
    const { data, resetDemo, notify } = useCrm()
    const { preferences, savePreferences } = usePreferences()
    const [draft, setDraft] = useState(preferences)
    const [confirmReset, setConfirmReset] = useState(false)
    const [saved, setSaved] = useState(false)
    useEffect(() => {
        setDraft(preferences)
    }, [preferences])
    const dirty = JSON.stringify(draft) !== JSON.stringify(preferences)
    function save(event: FormEvent<HTMLFormElement>) {
        event.preventDefault()
        try {
            savePreferences({
                ...draft,
                workspaceName: draft.workspaceName.trim(),
                displayName: draft.displayName.trim(),
                email: draft.email.trim(),
            })
            setSaved(true)
            notify('Browser preferences saved')
        } catch {
            setSaved(false)
            notify(
                'Browser preferences could not be saved. Check that browser storage is available.',
            )
        }
    }
    return (
        <div className="max-w-5xl space-y-6">
            <PageHeading
                eyebrow="WORKSPACE"
                title="Make yourself at home"
                description="A few personal touches for the way you work."
            />
            <div className="flex items-start gap-3 rounded-xl border border-emerald-100 bg-emerald-50/70 px-5 py-4">
                <Laptop
                    size={20}
                    className="mt-0.5 shrink-0 text-emerald-700"
                    aria-hidden="true"
                />
                <div>
                    <h2 className="text-sm font-semibold text-emerald-900">
                        Your browser. Your workspace.
                    </h2>
                    <p className="mt-1 text-xs leading-5 text-emerald-800">
                        These are browser-local demo preferences. They don't
                        change a shared workspace or create an account. The
                        people and companies in this showcase are fictional.
                    </p>
                </div>
            </div>
            <form onSubmit={save} className="space-y-6">
                <section className={surfaceClass}>
                    <SectionHeading
                        title="Workspace & profile"
                        detail="Choose the names shown in your sidebar and profile menu"
                    />
                    <div className="space-y-6 p-5 sm:p-6">
                        <div className="flex items-center gap-4">
                            <Avatar
                                name={draft.displayName || 'Your profile'}
                                size="lg"
                            />
                            <div>
                                <p className="text-sm font-semibold text-slate-800">
                                    {draft.displayName || 'Your profile'}
                                </p>
                                <p className="mt-1 text-xs text-slate-500">
                                    Demo workspace member
                                </p>
                            </div>
                        </div>
                        <div className="grid gap-5 sm:grid-cols-2">
                            <label className="block text-sm font-medium text-slate-700">
                                Workspace name
                                <input
                                    required
                                    maxLength={60}
                                    value={draft.workspaceName}
                                    onChange={(event) => {
                                        setDraft({
                                            ...draft,
                                            workspaceName: event.target.value,
                                        })
                                        setSaved(false)
                                    }}
                                    className={`${fieldClass} mt-2 block w-full`}
                                />
                            </label>
                            <label className="block text-sm font-medium text-slate-700">
                                Display name
                                <input
                                    required
                                    maxLength={60}
                                    value={draft.displayName}
                                    onChange={(event) => {
                                        setDraft({
                                            ...draft,
                                            displayName: event.target.value,
                                        })
                                        setSaved(false)
                                    }}
                                    className={`${fieldClass} mt-2 block w-full`}
                                />
                            </label>
                            <label className="block text-sm font-medium text-slate-700 sm:col-span-2">
                                Profile email
                                <input
                                    type="email"
                                    required
                                    maxLength={200}
                                    value={draft.email}
                                    onChange={(event) => {
                                        setDraft({
                                            ...draft,
                                            email: event.target.value,
                                        })
                                        setSaved(false)
                                    }}
                                    className={`${fieldClass} mt-2 block w-full sm:max-w-md`}
                                />
                                <span className="mt-2 block text-xs font-normal text-slate-400">
                                    A local profile label. This demo does not
                                    send email.
                                </span>
                            </label>
                        </div>
                    </div>
                </section>
                <section className={surfaceClass}>
                    <SectionHeading
                        title="Your working rhythm"
                        detail="Keep the view comfortable and the week familiar"
                    />
                    <div className="divide-y divide-slate-100 px-5 sm:px-6">
                        <label className="flex cursor-pointer items-center justify-between gap-6 py-5">
                            <span>
                                <span className="block text-sm font-medium text-slate-700">
                                    Compact contact rows
                                </span>
                                <span className="mt-1 block text-xs text-slate-500">
                                    Show more contacts with tighter spacing in
                                    the directory.
                                </span>
                            </span>
                            <input
                                type="checkbox"
                                checked={draft.compactRows}
                                onChange={(event) => {
                                    setDraft({
                                        ...draft,
                                        compactRows: event.target.checked,
                                    })
                                    setSaved(false)
                                }}
                                className="h-5 w-5 shrink-0 accent-emerald-700"
                            />
                        </label>
                        <label className="flex flex-wrap items-center justify-between gap-4 py-5">
                            <span>
                                <span className="block text-sm font-medium text-slate-700">
                                    Start the week on
                                </span>
                                <span className="mt-1 block text-xs text-slate-500">
                                    Used by the “This week” filter on your task
                                    list.
                                </span>
                            </span>
                            <select
                                value={draft.weekStart}
                                onChange={(event) => {
                                    const value = event.target.value
                                    if (
                                        value === 'Sunday' ||
                                        value === 'Monday'
                                    ) {
                                        setDraft({ ...draft, weekStart: value })
                                        setSaved(false)
                                    }
                                }}
                                className={fieldClass}
                            >
                                <option>Monday</option>
                                <option>Sunday</option>
                            </select>
                        </label>
                    </div>
                </section>
                <div className="flex flex-wrap items-center justify-between gap-3">
                    <p className="text-xs text-slate-500" role="status">
                        {dirty
                            ? 'You have unsaved changes.'
                            : saved
                              ? 'Your preferences are saved in this browser.'
                              : 'Preferences are stored on this device.'}
                    </p>
                    <div className="flex gap-2">
                        <Button
                            variant="secondary"
                            disabled={!dirty}
                            onClick={() => {
                                setDraft(preferences)
                                setSaved(false)
                            }}
                        >
                            Discard changes
                        </Button>
                        <Button
                            variant="primary"
                            type="submit"
                            disabled={
                                !dirty ||
                                !draft.workspaceName.trim() ||
                                !draft.displayName.trim()
                            }
                        >
                            {saved && !dirty ? (
                                <Check size={16} aria-hidden="true" />
                            ) : (
                                <Save size={16} aria-hidden="true" />
                            )}{' '}
                            Save preferences
                        </Button>
                    </div>
                </div>
            </form>
            <section className={surfaceClass}>
                <SectionHeading
                    title="About this workspace"
                    detail="A real framework showcase, with a safe place to explore"
                />
                <div className="grid gap-5 p-5 sm:grid-cols-3">
                    <div>
                        <Database
                            size={19}
                            className="mb-3 text-emerald-700"
                            aria-hidden="true"
                        />
                        <p className="text-sm font-semibold text-slate-700">
                            {data.contacts.length} contacts ·{' '}
                            {data.companies.length} companies
                        </p>
                        <p className="mt-1 text-xs leading-5 text-slate-500">
                            Your changes persist locally between visits.
                        </p>
                    </div>
                    <div>
                        <UserRound
                            size={19}
                            className="mb-3 text-emerald-700"
                            aria-hidden="true"
                        />
                        <p className="text-sm font-semibold text-slate-700">
                            Fictional sample data
                        </p>
                        <p className="mt-1 text-xs leading-5 text-slate-500">
                            Demo reference date: {formatDate(data.today)},{' '}
                            {data.today.slice(0, 4)}.
                        </p>
                    </div>
                    <div>
                        <ShieldCheck
                            size={19}
                            className="mb-3 text-emerald-700"
                            aria-hidden="true"
                        />
                        <p className="text-sm font-semibold text-slate-700">
                            Private to this browser
                        </p>
                        <p className="mt-1 text-xs leading-5 text-slate-500">
                            No shared database writes, login, or email sending.
                        </p>
                    </div>
                </div>
            </section>
            <section className="rounded-xl border border-rose-200 bg-white">
                <div className="flex flex-wrap items-center justify-between gap-4 p-5">
                    <div>
                        <h2 className="text-sm font-semibold text-slate-800">
                            A fresh start
                        </h2>
                        <p className="mt-1 max-w-xl text-xs leading-5 text-slate-500">
                            Restore the original contacts, companies, deals,
                            tasks, and activity. This removes your local CRM
                            edits. Your display preferences stay as they are.
                        </p>
                    </div>
                    <Button
                        variant="danger"
                        onClick={() => setConfirmReset(true)}
                        disabled={confirmReset}
                    >
                        <RotateCcw size={15} aria-hidden="true" /> Reset demo
                        data
                    </Button>
                </div>
                {confirmReset && (
                    <div
                        className="border-t border-rose-100 bg-rose-50/50 p-5"
                        role="alert"
                    >
                        <p className="text-sm font-semibold text-rose-900">
                            Replace your local changes with the sample data?
                        </p>
                        <p className="mt-1 text-xs text-rose-700">
                            This cannot be undone. Export any records you want
                            to keep first.
                        </p>
                        <div className="mt-4 flex gap-2">
                            <Button
                                variant="danger"
                                onClick={() => {
                                    if (resetDemo()) setConfirmReset(false)
                                }}
                            >
                                Confirm reset
                            </Button>
                            <Button
                                variant="secondary"
                                onClick={() => setConfirmReset(false)}
                            >
                                Keep my changes
                            </Button>
                        </div>
                    </div>
                )}
            </section>
        </div>
    )
}
