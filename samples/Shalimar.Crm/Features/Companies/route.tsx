import { createFileRoute } from '@tanstack/react-router'
import { pages } from '../../Shared/pages'
import { CrmPage } from '../../Shared/CrmPage'
import Companies from './Companies'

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
