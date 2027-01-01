import { lazy, Suspense } from 'react'
import { createFileRoute } from '@tanstack/react-router'
import { pages } from '../../Client/pages'
import { CrmPage } from '../../Client/CrmPage'
const Contacts = lazy(() => import('../../Client/views/Contacts'))

export const Route = createFileRoute('/contacts')({
    ...pages.route('contactsProps'),
    component: Page,
})

function Page() {
    const { props } = Route.useLoaderData()
    return (
        <CrmPage data={props.data}>
            <Suspense
                fallback={
                    <div
                        role="status"
                        className="rounded-xl border border-slate-200 bg-white p-8 text-sm text-slate-500"
                    >
                        Loading contacts…
                    </div>
                }
            >
                <Contacts />
            </Suspense>
        </CrmPage>
    )
}
