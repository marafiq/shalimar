import { createFileRoute } from '@tanstack/react-router'
import { pages } from '../../Shared/pages'
import { CrmPage } from '../../Shared/CrmPage'
import Dashboard from './Dashboard'

export const Route = createFileRoute('/')({
    ...pages.route('dashboardProps'),
    component: Page,
})

function Page() {
    const { props } = Route.useLoaderData()
    return (
        <CrmPage data={props.data}>
            <Dashboard />
        </CrmPage>
    )
}
