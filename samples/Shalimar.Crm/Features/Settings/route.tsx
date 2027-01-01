import { createFileRoute } from '@tanstack/react-router'
import { pages } from '../../Shared/pages'
import { CrmPage } from '../../Shared/CrmPage'
import Settings from './Settings'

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
