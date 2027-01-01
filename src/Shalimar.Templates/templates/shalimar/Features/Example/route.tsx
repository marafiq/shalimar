import { createFileRoute, Link } from '@tanstack/react-router'
import { pages } from '../../Client/pages'
import { QuoteForm } from './QuoteForm'
export const Route = createFileRoute('/examples/$id')({
    ...pages.route('exampleProps'),
    component: Example,
})
function Example() {
    const { props } = Route.useLoaderData()
    const context = pages.useContext()
    return <main><h1>Example {props.id}</h1><p data-testid="query">{props.query}</p>
        <p data-testid="context-path">{context.requestPath}</p>
        <p data-testid="environment">{context.environment}</p>
        <QuoteForm />
        <Link to="/examples/$id" params={{ id: 'two' }} search={{ q: 'next' }}>Next example</Link>
        <Link to="/">Home</Link></main>
}
