import { createFileRoute } from '@tanstack/react-router'
import { pages } from '../../Shared/pages'
import { CrmPage } from '../../Shared/CrmPage'
import Tasks from './Tasks'

export const Route = createFileRoute('/tasks')({
    ...pages.route('tasksProps'),
    component: Page,
})

function Page() {
    const { props } = Route.useLoaderData()
    return (
        <CrmPage data={props.data}>
            <Tasks />
        </CrmPage>
    )
}
