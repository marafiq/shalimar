import { createFileRoute } from '@tanstack/react-router'
import { pages } from '../../Client/pages'
import { CrmPage } from '../../Client/CrmPage'
import Companies from '../../Client/views/Companies'

export const Route = createFileRoute('/companies')({
    ...pages.route('companiesProps'),
    component: Page,
})

function Page() {
    const { props } = Route.useLoaderData()
    return (
        <CrmPage data={props.data}>
            <Companies />
        </CrmPage>
    )
}
