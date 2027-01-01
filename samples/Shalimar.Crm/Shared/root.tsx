import { pages } from './pages'
import { Outlet, createRootRoute } from '@tanstack/react-router'

export const Route = createRootRoute({
    component: () => (
        <pages.Provider>
            <Outlet />
        </pages.Provider>
    ),
    errorComponent: () => (
        <main className="grid min-h-screen place-content-center p-8 text-center">
            <h1 className="text-2xl font-semibold">
                Let’s get you back on track
            </h1>
            <p className="my-4 text-slate-500">
                We couldn’t load this page. Your saved demo data is still in
                this browser.
            </p>
            <a href="/" className="btn btn-primary justify-center">
                Return to dashboard
            </a>
        </main>
    ),
    notFoundComponent: () => (
        <main className="grid min-h-screen place-content-center p-8 text-center">
            <h1 className="text-2xl font-semibold">Page not found</h1>
            <a href="/" className="mt-4 text-emerald-700 underline">
                Return to dashboard
            </a>
        </main>
    ),
})
