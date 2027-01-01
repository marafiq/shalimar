import { useEffect, useRef, useState, type ReactNode } from 'react'
import {
    DndContext,
    DragOverlay,
    KeyboardSensor,
    PointerSensor,
    pointerWithin,
    rectIntersection,
    useDraggable,
    useDroppable,
    useSensor,
    useSensors,
    type KeyboardCoordinateGetter,
} from '@dnd-kit/core'
import { CalendarDays, GripVertical, Trash2, AlertCircle } from 'lucide-react'
import type { CrmSnapshot, Deal } from '../../Shared/store'
import { Avatar, formatDate, formatMoney } from '../../Shared/ui'

type Stage = CrmSnapshot['options']['dealStages'][number]
type BoardProps = {
    data: CrmSnapshot
    deals: Deal[]
    stages: Stage[]
    saving: Deal['id'] | null
    moveDeal: (original: Deal, stage: Deal['stage']) => Promise<boolean>
    stageSelect: (deal: Deal) => ReactNode
    editDeal: (deal: Deal) => void
    showCompany: (company: CrmSnapshot['companies'][number]) => void
    removeDeal: (id: Deal['id']) => boolean
}
const stageId = (value: Deal['stage']) => `stage:${value}`
const dealId = (value: Deal['id']) => `deal:${value}`

export function PipelineBoard(props: BoardProps) {
    const { data, deals, stages, saving, moveDeal } = props
    const [dragged, setDragged] = useState<Deal | null>(null)
    const [focusAfterSave, setFocusAfterSave] = useState<Deal['id'] | null>(
        null,
    )
    const boardRef = useRef<HTMLDivElement>(null)
    useEffect(() => {
        if (!focusAfterSave) return
        const handle = boardRef.current?.querySelector<HTMLButtonElement>(
            `button[data-deal-handle="${CSS.escape(focusAfterSave)}"]`,
        )
        ;(handle ?? boardRef.current)?.focus({ preventScroll: true })
        setFocusAfterSave(null)
    }, [focusAfterSave, data.deals])
    // Preserve the store object's identity, not a clone or a refreshed lookup at drop.
    const original = useRef<Deal | null>(null)
    const keyboardStage = useRef<Deal['stage'] | null>(null)
    const findStage = (id: string | number | undefined) =>
        stages.find((stage) => stageId(stage.value) === id)
    const coordinates: KeyboardCoordinateGetter = (
        event,
        { currentCoordinates, context },
    ) => {
        if (event.code !== 'ArrowLeft' && event.code !== 'ArrowRight') return
        event.preventDefault()
        const current = stages.findIndex(
            (stage) => stage.value === keyboardStage.current,
        )
        const next = stages[current + (event.code === 'ArrowRight' ? 1 : -1)]
        if (!next || !context.collisionRect) return currentCoordinates
        const target = context.droppableRects.get(stageId(next.value))
        if (!target) return currentCoordinates
        keyboardStage.current = next.value
        return {
            x:
                currentCoordinates.x +
                target.left +
                target.width / 2 -
                context.collisionRect.left -
                context.collisionRect.width / 2,
            y:
                currentCoordinates.y +
                target.top +
                Math.min(100, target.height / 2) -
                context.collisionRect.top -
                context.collisionRect.height / 2,
        }
    }
    const sensors = useSensors(
        useSensor(PointerSensor, { activationConstraint: { distance: 8 } }),
        useSensor(KeyboardSensor, { coordinateGetter: coordinates }),
    )
    const reset = () => {
        original.current = null
        keyboardStage.current = null
        setDragged(null)
    }
    const name = (id: string | number) =>
        original.current?.name ??
        deals.find((deal) => dealId(deal.id) === id)?.name ??
        'Deal'
    return (
        <DndContext
            sensors={sensors}
            collisionDetection={(args) =>
                args.pointerCoordinates
                    ? pointerWithin(args)
                    : rectIntersection(args)
            }
            accessibility={{
                screenReaderInstructions: {
                    draggable:
                        'Press Space or Enter to pick up a deal. Use Left and Right arrows to choose a visible stage. Press Space or Enter to request the move, or Escape to cancel. The stage dropdown is also available.',
                },
                announcements: {
                    onDragStart: ({ active }) =>
                        `${name(active.id)} picked up. Use Left and Right to choose a stage.`,
                    onDragOver: ({ over }) =>
                        over && findStage(over.id)
                            ? `Over ${findStage(over.id)?.label}. Drop to request this move.`
                            : 'Outside the board. Dropping here cancels the move.',
                    onDragEnd: ({ over }) =>
                        over && findStage(over.id)
                            ? `Dropped on ${findStage(over.id)?.label}. A changed stage is saved after validation.`
                            : 'Move cancelled. Stage unchanged.',
                    onDragCancel: () => 'Move cancelled. Stage unchanged.',
                },
            }}
            onDragStart={({ active }) => {
                const deal = deals.find((item) => dealId(item.id) === active.id)
                if (!deal || saving) return
                original.current = deal
                keyboardStage.current = deal.stage
                setDragged(deal)
            }}
            onDragCancel={reset}
            onDragEnd={async ({ over, activatorEvent }) => {
                const captured = original.current
                const destination = findStage(over?.id)
                reset()
                if (
                    captured &&
                    destination &&
                    captured.stage !== destination.value
                ) {
                    await moveDeal(captured, destination.value)
                    if (activatorEvent instanceof KeyboardEvent)
                        setFocusAfterSave(captured.id)
                }
            }}
        >
            <div
                ref={boardRef}
                className="max-w-full overflow-x-auto overscroll-x-contain pb-4"
                tabIndex={0}
                role="region"
                aria-label="Deal board, scroll horizontally for more stages"
            >
                <div className="flex min-w-full items-stretch gap-4">
                    {stages.map((stage) => (
                        <StageColumn
                            key={stage.value}
                            stage={stage}
                            deals={deals.filter(
                                (deal) => deal.stage === stage.value,
                            )}
                        >
                            {deals
                                .filter((deal) => deal.stage === stage.value)
                                .map((deal) => (
                                    <DealCard
                                        key={deal.id}
                                        {...props}
                                        deal={deal}
                                    />
                                ))}
                        </StageColumn>
                    ))}
                </div>
            </div>
            <DragOverlay dropAnimation={null}>
                {dragged ? (
                    <div
                        aria-hidden="true"
                        className="w-72 rounded-xl border-2 border-emerald-500 bg-white p-4 shadow-xl"
                    >
                        <p className="text-xs font-semibold uppercase tracking-wide text-emerald-700">
                            Moving opportunity
                        </p>
                        <p className="mt-2 font-semibold text-slate-900">
                            {dragged.name}
                        </p>
                        <p className="mt-3 text-xl font-semibold">
                            {formatMoney(dragged.value)}
                        </p>
                        <p className="mt-1 text-xs text-slate-500">
                            Drop on a stage to validate and save
                        </p>
                    </div>
                ) : null}
            </DragOverlay>
        </DndContext>
    )
}

function StageColumn({
    stage,
    deals,
    children,
}: {
    stage: Stage
    deals: Deal[]
    children: ReactNode
}) {
    const { setNodeRef, isOver } = useDroppable({ id: stageId(stage.value) })
    const total = deals.reduce((sum, deal) => sum + deal.value, 0)
    const weighted = deals.reduce(
        (sum, deal) => sum + (deal.value * deal.probability) / 100,
        0,
    )
    return (
        <section
            ref={setNodeRef}
            data-stage={stage.value}
            aria-label={`${stage.label} deals`}
            className={`min-h-[28rem] w-80 min-w-72 flex-1 rounded-xl border p-3 transition-colors ${isOver ? 'border-emerald-500 bg-emerald-50 ring-2 ring-emerald-500/20' : 'border-slate-200/70 bg-slate-100/80'}`}
        >
            <header className="mb-4 px-1 pt-1">
                <h2 className="flex items-center gap-2 text-sm font-semibold text-slate-700">
                    <span
                        aria-hidden="true"
                        className={`h-2 w-2 rounded-full ${stage.isWon ? 'bg-emerald-600' : stage.isClosed ? 'bg-rose-400' : 'bg-blue-400'}`}
                    />
                    {stage.label}
                    <span className="ml-auto rounded-md bg-white px-2 py-0.5 text-xs tabular-nums text-slate-500">
                        {deals.length}
                    </span>
                </h2>
                <p className="mt-2 text-base font-semibold tabular-nums text-slate-800">
                    {formatMoney(total)}
                </p>
                <p className="mt-1 text-xs text-slate-500">
                    {formatMoney(weighted)} weighted value
                </p>
            </header>
            <div className="space-y-3">{children}</div>
            {!deals.length && (
                <p
                    className={`rounded-lg border border-dashed p-6 text-center text-xs ${isOver ? 'border-emerald-500 text-emerald-800' : 'border-slate-300 text-slate-500'}`}
                >
                    Drop an opportunity here, or use its stage dropdown.
                </p>
            )}
        </section>
    )
}

function DealCard({
    deal,
    data,
    saving,
    stageSelect,
    editDeal,
    showCompany,
    removeDeal,
}: BoardProps & { deal: Deal }) {
    const {
        setNodeRef,
        setActivatorNodeRef,
        listeners,
        attributes,
        isDragging,
    } = useDraggable({ id: dealId(deal.id), disabled: saving !== null })
    const company = data.companies.find((item) => item.id === deal.companyId)
    const member = data.members.find((item) => item.id === deal.ownerId)
    const stage = data.options.dealStages.find(
        (item) => item.value === deal.stage,
    )
    const overdue = !stage?.isClosed && deal.closeDate < data.today
    return (
        <article
            ref={setNodeRef}
            aria-busy={saving === deal.id}
            className={`rounded-xl border bg-white p-4 shadow-sm ${isDragging ? 'opacity-30' : ''} ${overdue ? 'border-amber-200' : 'border-slate-200'}`}
        >
            <div className="mb-2 flex items-center justify-between gap-2">
                <span
                    className={`inline-flex items-center gap-1 text-[11px] font-medium ${overdue ? 'text-amber-800' : 'text-slate-500'}`}
                >
                    {overdue && <AlertCircle size={12} aria-hidden="true" />}
                    {overdue
                        ? 'Close date overdue'
                        : stage?.isClosed
                          ? stage.label
                          : deal.closeDate === data.today
                            ? 'Closing today'
                            : 'Open opportunity'}
                </span>
                <button
                    ref={setActivatorNodeRef}
                    data-deal-handle={deal.id}
                    type="button"
                    {...attributes}
                    {...listeners}
                    aria-label={`Move ${deal.name}`}
                    disabled={saving !== null}
                    className="touch-none rounded-md p-2 text-slate-400 hover:bg-emerald-50 hover:text-emerald-700 focus-visible:outline-2 focus-visible:outline-emerald-600 disabled:cursor-wait disabled:opacity-40"
                    style={{ cursor: isDragging ? 'grabbing' : 'grab' }}
                >
                    <GripVertical size={16} aria-hidden="true" />
                </button>
            </div>
            <h3>
                <button
                    type="button"
                    onClick={() => editDeal(deal)}
                    className="text-left text-sm font-semibold leading-5 text-slate-800 hover:text-emerald-800 hover:underline"
                >
                    {deal.name}
                </button>
            </h3>
            {company ? (
                <button
                    type="button"
                    onClick={() => showCompany(company)}
                    className="mt-1 text-xs text-slate-500 hover:text-emerald-700 hover:underline"
                >
                    {company.name}
                </button>
            ) : (
                <p className="mt-1 text-xs text-slate-400">Independent</p>
            )}
            <p className="mt-4 text-xl font-semibold tracking-tight tabular-nums text-slate-900">
                {formatMoney(deal.value)}
            </p>
            <div className="mt-3 flex items-center justify-between gap-2 text-xs text-slate-500">
                <span className="inline-flex items-center gap-1.5">
                    <CalendarDays size={13} aria-hidden="true" />
                    {formatDate(deal.closeDate)}
                </span>
                <span>{deal.probability}%</span>
            </div>
            <div
                role="meter"
                aria-label={`Win probability for ${deal.name}`}
                aria-valuenow={deal.probability}
                aria-valuemin={0}
                aria-valuemax={100}
                className="mb-4 mt-2 h-1.5 overflow-hidden rounded-full bg-slate-100"
            >
                <div
                    className="h-full rounded-full bg-emerald-600"
                    style={{ width: `${deal.probability}%` }}
                />
            </div>
            {stageSelect(deal)}
            <footer className="mt-3 flex items-center gap-2 border-t border-slate-100 pt-3">
                <Avatar name={member?.name ?? 'Unassigned'} size="sm" />
                <span className="min-w-0 flex-1 truncate text-xs text-slate-500">
                    {member?.name ?? 'Unassigned'}
                </span>
                <button
                    type="button"
                    disabled={saving === deal.id}
                    aria-label={`Delete ${deal.name}`}
                    onClick={() => removeDeal(deal.id)}
                    className="rounded p-2 text-slate-400 hover:bg-rose-50 hover:text-rose-600 disabled:opacity-40"
                >
                    <Trash2 size={14} aria-hidden="true" />
                </button>
            </footer>
        </article>
    )
}
