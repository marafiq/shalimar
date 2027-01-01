import { createFileRoute } from '@tanstack/react-router'
import { pages } from '../../Shared/pages'
import Home from './index'

export const Route = createFileRoute('/')({
    ...pages.route('homeProps'),
    component: HomeRoute,
})

function HomeRoute() {
    const { props } = Route.useLoaderData()
    const context = pages.useContext()
    return <><Home message={props.message} /><p data-testid="context-path">{context.requestPath}</p></>
}
