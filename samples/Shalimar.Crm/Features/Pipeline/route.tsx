import { createFileRoute } from '@tanstack/react-router'
import { pages } from '../../Client/pages'
import { CrmPage } from '../../Client/CrmPage'
import Pipeline from '../../Client/views/Pipeline'

export const Route = createFileRoute('/pipeline')({
    ...pages.route('pipelineProps'),
    component: Page,
})

function Page() {
    const { props } = Route.useLoaderData()
    return (
        <CrmPage data={props.data}>
            <Pipeline />
        </CrmPage>
    )
}
