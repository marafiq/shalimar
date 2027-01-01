import { useCrm, type Contact } from '../../Shared/store'
import { useEditor } from '../../Shared/editor'
import { Modal } from '../../Shared/modal'
import { Avatar, Badge, Button, formatDate, formatMoney } from '../../Shared/ui'
import {
    Pencil,
    Building2,
    Mail,
    Phone,
    BriefcaseBusiness,
    ArrowUpRight,
} from 'lucide-react'
export function ContactDetail({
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
