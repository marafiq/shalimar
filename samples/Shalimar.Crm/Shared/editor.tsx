import { createContext, useContext, useState, type ReactNode } from 'react'
import {
    useCrm,
    type Contact,
    type Company,
    type Deal,
    type CrmTask,
} from './store'
export { Modal, useNativeDialog } from './modal'
import { ContactForm, createContactDraft } from '../Features/Contacts/form'
import { CompanyForm, createCompanyDraft } from '../Features/Companies/form'
import { DealForm, createDealDraft } from '../Features/Pipeline/form'
import { TaskForm, createCrmTaskDraft } from '../Features/Tasks/form'
import { ContactDetail } from '../Features/Contacts/detail'
import { CompanyDetail } from '../Features/Companies/detail'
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
const EditorContext = createContext<Editor | null>(null)
export function useEditor() {
    const context = useContext(EditorContext)
    if (!context) throw new Error('Editor provider missing')
    return context
}
export function EditorProvider({ children }: { children: ReactNode }) {
    const { data } = useCrm()
    const [selection, setSelection] = useState<Selection | null>(null)
    const editor: Editor = {
        editContact: (item) =>
            setSelection({
                kind: 'contact',
                value: item ?? createContactDraft(data),
            }),
        editCompany: (item) =>
            setSelection({
                kind: 'company',
                value: item ?? createCompanyDraft(data),
            }),
        editDeal: (item) =>
            setSelection({
                kind: 'deal',
                value: item ?? createDealDraft(data),
            }),
        editTask: (item) =>
            setSelection({
                kind: 'task',
                value: item ?? createCrmTaskDraft(data),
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
