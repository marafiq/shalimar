import { createFileRoute } from '@tanstack/react-router'
import { pages } from '../../Client/pages'
import { CrmPage } from '../../Client/CrmPage'
import Dashboard from '../../Client/views/Dashboard'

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
