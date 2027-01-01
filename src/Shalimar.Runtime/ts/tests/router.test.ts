import { test, expect } from 'bun:test'
import { createRootRoute, createRoute, createRouter, createMemoryHistory } from '@tanstack/react-router'
import { createPageClient } from '../src/pages'
import { pageMediaType } from '../src/page-transport'

test.each(['?q=1.0', '?q=%61', '?q=a%20b&q=2', '?q=true', '?__proto__=value', '?q=9007199254740993'])('real router preserves initial raw query %s and reuses bootstrap', async query => {
    const url = '/probe' + query
    const envelope = { protocol: 1, kind: 'page', component: 'probe', url, title: url, assetVersion: 'v1', props: { query }, context: { query } }
    const requested: string[] = []
    const originalWindow = globalThis.window
    const originalDocument = globalThis.document
    Object.assign(globalThis, {
        window: { location: { origin: 'https://example.test', pathname: '/probe', search: query }, fetch: async (url: string) => { requested.push(url); return new Response(JSON.stringify(envelope), { headers: { 'content-type': pageMediaType } }) } },
        document: { getElementById: () => ({ getAttribute: () => 'application/json', textContent: JSON.stringify(envelope) }) },
    })
    try {
        const pages = createPageClient<{ probe: { query: string } }, { query: string }>()
        const root = createRootRoute()
        const route = createRoute({ getParentRoute: () => root, path: '/probe', ...pages.route('probe') })
        const router = createRouter({ ...pages.routerOptions, routeTree: root.addChildren([route]), history: createMemoryHistory({ initialEntries: [url] }), isServer: false })
        await router.load()
        expect(router.state.location.href).toBe(url)
        expect(requested).toEqual([])
        expect(router.state.matches.at(-1)?.loaderData).toEqual(envelope)
    } finally { Object.assign(globalThis, { window: originalWindow, document: originalDocument }) }
})
