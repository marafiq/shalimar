import { createFileRoute } from '@tanstack/react-router'
import { pages } from '../../Client/pages'
import { CrmPage } from '../../Client/CrmPage'
import Settings from '../../Client/views/Settings'

export const Route = createFileRoute('/settings')({
    ...pages.route('settingsProps'),
    component: Page,
})

function Page() {
    const { props } = Route.useLoaderData()
    return (
        <CrmPage data={props.data}>
            <Settings />
        </CrmPage>
    )
}
