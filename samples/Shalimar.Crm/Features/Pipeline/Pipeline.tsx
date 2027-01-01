import { useRef, useState } from 'react'
import { PipelineBoard } from './PipelineBoard'
import { Download, Kanban, List, Pencil, Plus, Trash2 } from 'lucide-react'
import { useCrm, type Deal, type TeamMember } from '../../Shared/store'
import { useEditor } from '../../Shared/editor'
import {
    Button,
    EmptyState,
    PageHeading,
    exportCsv,
    formatDate,
    formatMoney,
} from '../../Shared/ui'
import {
    fieldClass,
    SearchInput,
    SelectInput,
    ChoiceFilter,
    surfaceClass,
} from '../../Shared/view-utils'

export default function Pipeline() {
    const { data, saveDeal, removeDeal, notify } = useCrm()
    const { editDeal, showCompany } = useEditor()
    const [view, setView] = useState<'board' | 'list'>('board')
    const [search, setSearch] = useState('')
    const [stage, setStage] = useState<Deal['stage'] | 'active' | 'all'>(
        'active',
    )
    const [owner, setOwner] = useState<TeamMember['id'] | null>(null)
    const [sort, setSort] = useState('date')
    const [saving, setSaving] = useState<Deal['id'] | null>(null)
    const savingRef = useRef<Deal['id'] | null>(null)
    const [moveMessage, setMoveMessage] = useState('')
    const companyName = (id: Deal['companyId']) =>
        data.companies.find((company) => company.id === id)?.name ??
        'Independent'
    const ownerName = (id: Deal['ownerId']) =>
        data.members.find((member) => member.id === id)?.name ?? 'Unassigned'
    const query = search.trim().toLocaleLowerCase()
    const deals = data.deals
        .filter(
            (deal) =>
                (stage === 'all' ||
                    (stage === 'active' &&
                        data.options.dealStages.some(
                            (option) =>
                                option.value === deal.stage && !option.isClosed,
                        )) ||
                    stage === deal.stage) &&
                (owner === null || owner === deal.ownerId) &&
                (!query ||
                    [deal.name, companyName(deal.companyId), deal.notes]
                        .join(' ')
                        .toLocaleLowerCase()
                        .includes(query)),
        )
        .sort((a, b) =>
            sort === 'value'
                ? b.value - a.value || a.name.localeCompare(b.name)
                : sort === 'name'
                  ? a.name.localeCompare(b.name)
                  : a.closeDate.localeCompare(b.closeDate) ||
                    a.name.localeCompare(b.name),
        )
    const visibleStages = data.options.dealStages.filter(
        (option) =>
            stage === 'all' ||
            (stage === 'active' && !option.isClosed) ||
            stage === option.value,
    )
    async function moveDeal(
        deal: Deal,
        nextStage: Deal['stage'],
    ): Promise<boolean> {
        if (savingRef.current !== null) return false
        const option = data.options.dealStages.find(
            (item) => item.value === nextStage,
        )
        if (!option || deal.stage === option.value) return false
        savingRef.current = deal.id
        setSaving(deal.id)
        setMoveMessage(`Saving ${deal.name}…`)
        try {
            const result = await saveDeal(
                {
                    ...deal,
                    stage: option.value,
                    probability: option.defaultProbability,
                },
                deal,
            )
            setMoveMessage(
                result.kind === 'success'
                    ? `${deal.name} moved to ${option.label}.`
                    : 'Move not saved. Review the latest deal and try again.',
            )
            return result.kind === 'success'
        } catch {
            notify(
                'The stage change could not be completed. Review the deal before trying again.',
            )
            setMoveMessage(
                'Move not saved. Review the latest deal and try again.',
            )
            return false
        } finally {
            savingRef.current = null
            setSaving(null)
        }
    }
    function stageSelect(deal: Deal) {
        return (
            <select
                aria-label={`Stage for ${deal.name}`}
                className={`${fieldClass} w-full min-w-32 text-xs`}
                value={deal.stage}
                onChange={(event) => {
                    const option = data.options.dealStages.find(
                        (item) => item.value === event.target.value,
                    )
                    if (option) void moveDeal(deal, option.value)
                }}
                disabled={saving !== null}
            >
                {data.options.dealStages.map((option) => (
                    <option key={option.value} value={option.value}>
                        {option.label}
                    </option>
                ))}
            </select>
        )
    }
    function download() {
        exportCsv(
            'shalimar-pipeline.csv',
            [
                'Deal',
                'Company',
                'Stage',
                'Value',
                'Probability',
                'Close date',
                'Owner',
                'Notes',
            ],
            deals.map((deal) => [
                deal.name,
                companyName(deal.companyId),
                deal.stage,
                deal.value,
                deal.probability,
                deal.closeDate,
                ownerName(deal.ownerId),
                deal.notes,
            ]),
        )
        notify(`Exported ${deals.length} deals`)
    }
    return (
        <div className="space-y-6">
            <PageHeading
                eyebrow="WORKSPACE"
                title="Sales pipeline"
                description="Give every opportunity a clear next step."
                actions={
                    <>
                        <Button
                            variant="secondary"
                            disabled={!deals.length}
                            onClick={download}
                        >
                            <Download size={16} aria-hidden="true" /> Export
                            deals
                        </Button>
                        <Button variant="primary" onClick={() => editDeal()}>
                            <Plus size={16} aria-hidden="true" /> New deal
                        </Button>
                    </>
                }
            />
            <div className="flex flex-wrap gap-x-7 gap-y-2 text-sm text-slate-500">
                <span>
                    <strong className="font-semibold text-slate-900">
                        {formatMoney(
                            deals.reduce((sum, deal) => sum + deal.value, 0),
                        )}
                    </strong>{' '}
                    total value
                </span>
                <span>
                    <strong className="font-semibold text-slate-900">
                        {deals.length}
                    </strong>{' '}
                    matching deals
                </span>
                <span>
                    <strong className="font-semibold text-slate-900">
                        {formatMoney(
                            deals
                                .filter((deal) =>
                                    data.options.dealStages.some(
                                        (option) =>
                                            option.value === deal.stage &&
                                            !option.isClosed,
                                    ),
                                )
                                .reduce(
                                    (sum, deal) =>
                                        sum +
                                        (deal.value * deal.probability) / 100,
                                    0,
                                ),
                            true,
                        )}
                    </strong>{' '}
                    weighted open value
                </span>
            </div>
            <div className="flex flex-wrap gap-3">
                <SearchInput
                    label="Search deals"
                    value={search}
                    onChange={setSearch}
                    placeholder="Search deals or companies…"
                />
                <SelectInput
                    label="Deal stage filter"
                    value={stage}
                    onChange={(raw) => {
                        if (raw === 'active' || raw === 'all') setStage(raw)
                        else {
                            const option = data.options.dealStages.find(
                                (item) => item.value === raw,
                            )
                            if (option) setStage(option.value)
                        }
                    }}
                >
                    <option value="active">Active pipeline</option>
                    <option value="all">All stages</option>
                    {data.options.dealStages.map((option) => (
                        <option key={option.value} value={option.value}>
                            {option.label}
                        </option>
                    ))}
                </SelectInput>
                <ChoiceFilter
                    label="Deal owner"
                    value={owner}
                    onChange={setOwner}
                    options={data.members.map((member) => ({
                        value: member.id,
                        label: member.name,
                    }))}
                    allLabel="All owners"
                />
                <SelectInput label="Sort deals" value={sort} onChange={setSort}>
                    <option value="date">Closing soonest</option>
                    <option value="value">Highest value</option>
                    <option value="name">Name: A–Z</option>
                </SelectInput>
                <div
                    className="inline-flex rounded-lg border border-slate-200 bg-white p-1"
                    aria-label="Pipeline view"
                >
                    <button
                        type="button"
                        onClick={() => setView('board')}
                        aria-label="Pipeline board view"
                        aria-pressed={view === 'board'}
                        className={`rounded-md px-3 ${view === 'board' ? 'bg-emerald-50 text-emerald-800' : 'text-slate-400'}`}
                    >
                        <Kanban size={17} />
                    </button>
                    <button
                        type="button"
                        onClick={() => setView('list')}
                        aria-label="Pipeline list view"
                        aria-pressed={view === 'list'}
                        className={`rounded-md px-3 ${view === 'list' ? 'bg-emerald-50 text-emerald-800' : 'text-slate-400'}`}
                    >
                        <List size={18} />
                    </button>
                </div>
            </div>
            <p className="text-xs text-slate-500" aria-live="polite">
                {saving
                    ? 'Saving stage…'
                    : moveMessage ||
                      `${deals.length} opportunities shown. Drag a handle between stages, or use the stage dropdown. Choose All stages to include won and lost deals.`}
            </p>
            {view === 'board' ? (
                <PipelineBoard
                    data={data}
                    deals={deals}
                    stages={visibleStages}
                    saving={saving}
                    moveDeal={moveDeal}
                    stageSelect={stageSelect}
                    editDeal={editDeal}
                    showCompany={showCompany}
                    removeDeal={removeDeal}
                />
            ) : deals.length ? (
                <div className={`${surfaceClass} overflow-x-auto`}>
                    <table className="w-full min-w-[900px] text-left text-sm">
                        <caption className="sr-only">
                            Deals matching your filters, with editable stages
                        </caption>
                        <thead className="border-b border-slate-100 bg-slate-50 text-xs text-slate-500">
                            <tr>
                                {[
                                    'Deal',
                                    'Value',
                                    'Stage',
                                    'Expected close',
                                    'Owner',
                                    'Actions',
                                ].map((label) => (
                                    <th
                                        key={label}
                                        scope="col"
                                        className="px-5 py-3 font-medium"
                                    >
                                        {label}
                                    </th>
                                ))}
                            </tr>
                        </thead>
                        <tbody className="divide-y divide-slate-100">
                            {deals.map((deal) => (
                                <tr
                                    key={deal.id}
                                    className="hover:bg-emerald-50/25"
                                >
                                    <td className="px-5 py-4">
                                        <button
                                            type="button"
                                            onClick={() => editDeal(deal)}
                                            className="font-semibold text-slate-800 hover:text-emerald-800 hover:underline"
                                        >
                                            {deal.name}
                                        </button>
                                        <p className="mt-1 text-xs text-slate-400">
                                            {companyName(deal.companyId)}
                                        </p>
                                    </td>
                                    <td className="px-5 py-4 font-semibold">
                                        {formatMoney(deal.value)}
                                    </td>
                                    <td className="px-5 py-4">
                                        {stageSelect(deal)}
                                    </td>
                                    <td className="px-5 py-4 text-slate-500">
                                        {formatDate(deal.closeDate)}
                                    </td>
                                    <td className="px-5 py-4 text-xs text-slate-500">
                                        {ownerName(deal.ownerId)}
                                    </td>
                                    <td className="px-5 py-4">
                                        <div className="flex gap-1">
                                            <Button
                                                variant="ghost"
                                                onClick={() => editDeal(deal)}
                                                aria-label={`Edit ${deal.name}`}
                                            >
                                                <Pencil
                                                    size={15}
                                                    aria-hidden="true"
                                                />
                                            </Button>
                                            <Button
                                                variant="ghost"
                                                onClick={() =>
                                                    removeDeal(deal.id)
                                                }
                                                aria-label={`Delete ${deal.name}`}
                                            >
                                                <Trash2
                                                    size={15}
                                                    aria-hidden="true"
                                                />
                                            </Button>
                                        </div>
                                    </td>
                                </tr>
                            ))}
                        </tbody>
                    </table>
                </div>
            ) : (
                <div className={`${surfaceClass} p-8`}>
                    <EmptyState
                        title="No deals match these filters"
                        description="Try a different search or stage, or add a new opportunity."
                        action={
                            <Button
                                variant="secondary"
                                onClick={() => {
                                    setSearch('')
                                    setStage('all')
                                    setOwner(null)
                                }}
                            >
                                Clear filters
                            </Button>
                        }
                    />
                </div>
            )}
        </div>
    )
}
