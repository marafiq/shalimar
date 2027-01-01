import { createFileRoute } from '@tanstack/react-router'
import { pages } from '../../Client/pages'
import { CrmPage } from '../../Client/CrmPage'
import Contacts from '../../Client/views/Contacts'

export const Route = createFileRoute('/contacts')({
    ...pages.route('contactsProps'),
    component: Page,
})

function Page() {
    const { props } = Route.useLoaderData()
    return (
        <CrmPage data={props.data}>
            <Contacts />
        </CrmPage>
    )
}
