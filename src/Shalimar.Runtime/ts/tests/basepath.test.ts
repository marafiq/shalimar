import { test, expect } from 'bun:test'
import { createRootRoute, createRoute, createRouter, createMemoryHistory } from '@tanstack/react-router'
import { createPageClient } from '../src/pages'
import { pageMediaType } from '../src/page-transport'

const data = (url: string) => ({ protocol: 1, kind: 'page', component: 'probe', url, title: url, assetVersion: 'v1', props: { url }, context: { url } })

test.each([200, 302, 409])('mounted router uses public URL for bootstrap/navigation/status%s', async status => {
    const initial = '/mounted/probe?q=1.0'
    const destination = '/mounted/probe?q=%61'
    const requests: string[] = []
    const documents: string[] = []
    const previousWindow = globalThis.window
    const previousDocument = globalThis.document
    const location = {
        origin: 'https://example.test', pathname: '/mounted/probe', search: '?q=1.0',
        set href(value: string) { documents.push(value) },
        replace(value: string) { documents.push(value) },
    }
    Object.assign(globalThis, {
        window: {
            location,
            fetch: async (url: string) => {
                requests.push(url)
                if (status === 302) return new Response(null, { status: 302, headers: { Location: '/untrusted-target' } })
                const body = status === 409 ? { protocol: 1, kind: 'reload' } : data(url)
                return new Response(JSON.stringify(body), { status, headers: { 'content-type': pageMediaType } })
            },
        },
        document: { getElementById: () => ({ getAttribute: () => 'application/json', textContent: JSON.stringify(data(initial)) }) },
    })
    try {
        const pages = createPageClient<{ probe: { url: string } }, { url: string }>()
        const root = createRootRoute()
        const route = createRoute({ getParentRoute: () => root, path: '/probe', ...pages.route('probe') })
        const history = createMemoryHistory({ initialEntries: [initial] })
        const router = createRouter({ ...pages.routerOptions, basepath: '/mounted', routeTree: root.addChildren([route]), history, isServer: false })
        await router.load()
        expect(router.state.location.href).toBe('/probe?q=1.0')
        expect(router.state.location.publicHref).toBe(initial)
        expect(requests).toEqual([])
        expect(router.state.matches.at(-1)?.loaderData).toEqual(data(initial))
        history.push(destination)
        await router.load()
        expect(requests).toEqual([destination])
        if (status === 200) {
            expect(router.state.location.publicHref).toBe(destination)
            expect(router.state.matches.at(-1)?.loaderData).toEqual(data(destination))
            expect(documents).toEqual([])
        } else {
            expect(documents).toEqual([destination])
        }
    } finally {
        Object.assign(globalThis, { window: previousWindow, document: previousDocument })
    }
})
