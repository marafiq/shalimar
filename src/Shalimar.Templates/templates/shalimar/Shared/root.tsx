import { pages } from './pages'
import { Outlet, createRootRoute } from '@tanstack/react-router'
import { TanStackRouterDevtools } from '@tanstack/router-devtools'

export const Route = createRootRoute({
    component: RootComponent,
    errorComponent: ({ error }) => <div role="alert">Unable to load page: {error instanceof Error ? error.message : 'Unknown error'}</div>,
})

function RootComponent() {
    return (
        <pages.Provider>
            <Outlet />
            {import.meta.env.DEV && <TanStackRouterDevtools position="bottom-right" />}
        </pages.Provider>
    )
}
