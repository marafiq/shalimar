import { useCrm, type Company } from '../../Shared/store'
import { useEditor } from '../../Shared/editor'
import { Modal } from '../../Shared/modal'
import { Avatar, Button, formatMoney } from '../../Shared/ui'
import { Pencil, Building2, MapPin } from 'lucide-react'
export function CompanyDetail({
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
