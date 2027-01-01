import { createFileRoute } from '@tanstack/react-router'
import { pages } from '../../Client/pages'
import { CrmPage } from '../../Client/CrmPage'
import Tasks from '../../Client/views/Tasks'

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
