import { createFileRoute } from '@tanstack/react-router'
import { pages } from '../../Client/pages'
import { CrmPage } from '../../Client/CrmPage'
import Reports from '../../Client/views/Reports'

export const Route = createFileRoute('/reports')({
    ...pages.route('reportsProps'),
    component: Page,
})

function Page() {
    const { props } = Route.useLoaderData()
    return (
        <CrmPage data={props.data}>
            <Reports />
        </CrmPage>
    )
}
