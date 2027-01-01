import { expect, test } from 'bun:test'
import { createRootRoute, createRoute, createRouter, createMemoryHistory } from '@tanstack/react-router'
import { createPageClient } from '../src/pages'
import { pageMediaType } from '../src/page-transport'

function deferred<T>() {
    let resolve!: (value: T) => void
    const promise = new Promise<T>(done => { resolve = done })
    return { promise, resolve }
}

// The next page loader has not begun, so PageTransport's loader generation alone
// cannot suppress these results. This deliberately exercises the pinned router's
// transaction ownership while its successor is blocked in beforeLoad.
test.each(['reload', 'redirect', 'success', 'error'] as const)(
    'obsolete %s cannot publish while newer navigation waits in beforeLoad', async mode => {
        const envelope = (url: string) => ({ protocol: 1, kind: 'page', component: 'page', url,
            title: url, assetVersion: 'v1', props: { url }, context: { url } })
        const oldResponse = deferred<Response>()
        const oldStarted = deferred<void>()
        const oldSettled = deferred<void>()
        const nextStarted = deferred<void>()
        const nextGate = deferred<void>()
        const documents: string[] = []
        const fetches: string[] = []
        const originalWindow = globalThis.window
        const originalDocument = globalThis.document
        Object.assign(globalThis, {
            window: {
                location: { origin: 'https://example.test', pathname: '/home', search: '',
                    assign: (href: string) => documents.push(href),
                    replace: (href: string) => documents.push(href) },
                // Ignore AbortSignal intentionally: the obsolete operation still settles.
                fetch: async (url: string) => {
                    fetches.push(url)
                    if (url === '/slow') { oldStarted.resolve(); return oldResponse.promise }
                    return new Response(JSON.stringify(envelope(url)), { headers: { 'content-type': pageMediaType } })
                },
            },
            document: { getElementById: () => ({ getAttribute: () => 'application/json', textContent: JSON.stringify(envelope('/home')) }) },
        })
        try {
            const pages = createPageClient<{ page: { url: string } }, { url: string }>()
            const root = createRootRoute()
            const home = createRoute({ getParentRoute: () => root, path: '/home', ...pages.route('page') })
            const slowConfig = pages.route('page')
            const slow = createRoute({ getParentRoute: () => root, path: '/slow', ...slowConfig,
                loader: { ...slowConfig.loader, handler: async context => {
                    try { return await slowConfig.loader.handler(context) }
                    finally { oldSettled.resolve() }
                } },
            })
            const next = createRoute({ getParentRoute: () => root, path: '/next', ...pages.route('page'),
                beforeLoad: async () => { nextStarted.resolve(); await nextGate.promise },
            })
            const router = createRouter({ ...pages.routerOptions, routeTree: root.addChildren([home, slow, next]),
                history: createMemoryHistory({ initialEntries: ['/home'] }), isServer: false })
            await router.load()
            router.history.push('/slow')
            const obsoleteNavigation = router.load()
            await oldStarted.promise
            router.history.push('/next')
            const currentNavigation = router.load()
            await nextStarted.promise
            expect(fetches).toEqual(['/slow'])
            const body = mode === 'reload' ? { protocol: 1, kind: 'reload' } : mode === 'success' ? envelope('/slow') : {}
            oldResponse.resolve(mode === 'redirect' ? new Response(null, { status: 302 }) :
                new Response(JSON.stringify(body), { status: mode === 'reload' ? 409 : mode === 'error' ? 500 : 200,
                    headers: { 'content-type': pageMediaType } }))
            await oldSettled.promise
            // Allow the router's outcome/redirect microtasks to run while the
            // successor remains blocked. This is not waiting for network timing.
            await new Promise(resolve => setTimeout(resolve, 0))
            expect(documents).toEqual([])
            expect(fetches).toEqual(['/slow'])
            expect(router.state.matches.at(-1)?.loaderData?.props.url).not.toBe('/slow')
            nextGate.resolve()
            await Promise.all([obsoleteNavigation, currentNavigation])
            expect(documents).toEqual([])
            expect(router.state.location.href).toBe('/next')
            expect(router.state.matches.at(-1)?.status).toBe('success')
            expect(router.state.matches.at(-1)?.loaderData).toEqual(envelope('/next'))
        } finally {
            nextGate.resolve()
            Object.assign(globalThis, { window: originalWindow, document: originalDocument })
        }
    },
)
