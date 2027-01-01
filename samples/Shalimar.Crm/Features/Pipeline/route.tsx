import { lazy, Suspense } from 'react'
import { createFileRoute } from '@tanstack/react-router'
import { pages } from '../../Shared/pages'
import { CrmPage } from '../../Shared/CrmPage'
const Pipeline = lazy(() => import('./Pipeline'))

export const Route = createFileRoute('/pipeline')({
    ...pages.route('pipelineProps'),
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
                        Loading pipeline…
                    </div>
                }
            >
                <Pipeline />
            </Suspense>
        </CrmPage>
    )
}
