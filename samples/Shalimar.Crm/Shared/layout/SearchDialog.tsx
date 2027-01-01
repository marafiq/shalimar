import { ArrowUpRight, Building2, BriefcaseBusiness, Search } from 'lucide-react'
import { useCrm } from '../store'
import { Modal, useEditor } from '../editor'
import { Avatar, EmptyState } from '../ui'

export function SearchDialog({ query, setQuery, close }: { query: string; setQuery: (value: string) => void; close: () => void }) {
    const { data } = useCrm()
    const { showContact, showCompany, editDeal } = useEditor()
    const searchText = query.trim().toLocaleLowerCase()
    const foundContacts = data.contacts.filter(
        (contact) =>
            !searchText ||
            `${contact.name} ${contact.email} ${contact.role}`
                .toLocaleLowerCase()
                .includes(searchText),
    )
    const foundCompanies = data.companies.filter(
        (company) =>
            !searchText ||
            `${company.name} ${company.industry} ${company.location}`
                .toLocaleLowerCase()
                .includes(searchText),
    )
    const foundDeals = data.deals.filter(
        (deal) =>
            !searchText ||
            `${deal.name} ${data.companies.find((company) => company.id === deal.companyId)?.name ?? ''}`
                .toLocaleLowerCase()
                .includes(searchText),
    )
    const foundCount =
        foundContacts.length + foundCompanies.length + foundDeals.length

    return (
                <Modal
                    title="Search your workspace"
                    close={() => close()}
                    wide
                >
                    <div className="border-b border-slate-100 px-5">
                        <div className="flex items-center gap-3">
                            <Search
                                size={20}
                                className="shrink-0 text-slate-400"
                                aria-hidden="true"
                            />
                            <input
                                type="search"
                                autoFocus
                                className="search-field"
                                aria-label="Global search"
                                value={query}
                                onChange={(event) =>
                                    setQuery(event.target.value)
                                }
                                placeholder="A person, company, or opportunity…"
                            />
                        </div>
                    </div>
                    <div className="search-results">
                        <p
                            className="px-1 pb-3 text-xs text-slate-400"
                            aria-live="polite"
                        >
                            {searchText
                                ? `${foundCount} matching records · up to 5 shown per section`
                                : 'Quick access · start typing to find a specific record'}
                        </p>
                        {foundContacts.length > 0 && (
                            <section aria-label="Contact search results">
                                <h3 className="search-group-heading">
                                    Contacts <span>{foundContacts.length}</span>
                                </h3>
                                {foundContacts.slice(0, 5).map((contact) => (
                                    <button
                                        type="button"
                                        className="search-result"
                                        key={contact.id}
                                        onClick={() => {
                                            close()
                                            showContact(contact)
                                        }}
                                    >
                                        <Avatar name={contact.name} size="sm" />
                                        <span className="min-w-0 flex-1 text-left">
                                            <span className="block text-sm font-medium">
                                                {contact.name}
                                            </span>
                                            <span className="block truncate text-xs text-slate-400">
                                                {contact.email}
                                            </span>
                                        </span>
                                        <ArrowUpRight
                                            size={14}
                                            className="text-slate-400"
                                            aria-hidden="true"
                                        />
                                    </button>
                                ))}
                            </section>
                        )}
                        {foundCompanies.length > 0 && (
                            <section aria-label="Company search results">
                                <h3 className="search-group-heading">
                                    Companies{' '}
                                    <span>{foundCompanies.length}</span>
                                </h3>
                                {foundCompanies.slice(0, 5).map((company) => (
                                    <button
                                        type="button"
                                        className="search-result"
                                        key={company.id}
                                        onClick={() => {
                                            close()
                                            showCompany(company)
                                        }}
                                    >
                                        <span className="search-result-icon">
                                            <Building2
                                                size={17}
                                                aria-hidden="true"
                                            />
                                        </span>
                                        <span className="min-w-0 flex-1 text-left">
                                            <span className="block text-sm font-medium">
                                                {company.name}
                                            </span>
                                            <span className="block truncate text-xs text-slate-400">
                                                {company.industry} ·{' '}
                                                {company.location}
                                            </span>
                                        </span>
                                        <ArrowUpRight
                                            size={14}
                                            className="text-slate-400"
                                            aria-hidden="true"
                                        />
                                    </button>
                                ))}
                            </section>
                        )}
                        {foundDeals.length > 0 && (
                            <section aria-label="Deal search results">
                                <h3 className="search-group-heading">
                                    Deals <span>{foundDeals.length}</span>
                                </h3>
                                {foundDeals.slice(0, 5).map((deal) => (
                                    <button
                                        type="button"
                                        className="search-result"
                                        key={deal.id}
                                        onClick={() => {
                                            close()
                                            editDeal(deal)
                                        }}
                                    >
                                        <span className="search-result-icon">
                                            <BriefcaseBusiness
                                                size={17}
                                                aria-hidden="true"
                                            />
                                        </span>
                                        <span className="min-w-0 flex-1 text-left">
                                            <span className="block text-sm font-medium">
                                                {deal.name}
                                            </span>
                                            <span className="block text-xs text-slate-400">
                                                {
                                                    data.options.dealStages.find(
                                                        (stage) =>
                                                            stage.value ===
                                                            deal.stage,
                                                    )?.label
                                                }
                                            </span>
                                        </span>
                                        <ArrowUpRight
                                            size={14}
                                            className="text-slate-400"
                                            aria-hidden="true"
                                        />
                                    </button>
                                ))}
                            </section>
                        )}
                        {foundCount === 0 && (
                            <EmptyState
                                title="No matching records"
                                description="Try a name, email, company, or deal title."
                            />
                        )}
                    </div>
                    <div className="dialog-footer text-xs text-slate-400">
                        <span>
                            <kbd>Tab</kbd> to browse results
                        </span>
                        <span className="ml-auto">
                            <kbd>Esc</kbd> to close
                        </span>
                    </div>
                </Modal>
    )
}
