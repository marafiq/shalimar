import { test, expect } from 'bun:test'
import { createRootRoute, createRoute, createRouter, createMemoryHistory } from '@tanstack/react-router'
import { createPageSearchCodec } from '../src/search'

test.each(['?q=1&Q=2&q=3', '?q=%61&x=a%20b&q=2', '?__shalimar_query__=user&q=1.0'])('clones and unrelated updates preserve raw query order %s', raw => {
    const codec = createPageSearchCodec()
    const parsed = codec.parseSearch(raw)
    expect(codec.stringifySearch({ ...parsed })).toBe(raw)
    expect(codec.stringifySearch({ ...parsed, added: 'true' })).toBe(raw + '&added=true')
})

test('updated keys replace original positions without regrouping unrelated keys', () => {
    const codec = createPageSearchCodec()
    const parsed = codec.parseSearch('?q=1&Q=2&q=3&x=a%20b')
    expect(codec.stringifySearch({ ...parsed, x: 'changed' })).toBe('?q=1&Q=2&q=3&x=changed')
    expect(codec.stringifySearch({ ...parsed, Q: undefined })).toBe('?q=1&q=3&x=a%20b')
})

test.each([() => 'unsafe', Symbol('value'), {}])('non-scalar query values rejected', value => {
    expect(() => createPageSearchCodec().stringifySearch({ q: value })).toThrow(TypeError)
})

test('TanStack search:true/updater retains current order across structural sharing', async () => {
    const codec = createPageSearchCodec()
    const root = createRootRoute()
    const route = createRoute({ getParentRoute: () => root, path: '/probe', validateSearch: search => search })
    const history = createMemoryHistory({ initialEntries: ['/probe?q=1&Q=2&q=3'] })
    const router = createRouter({ ...codec, routeTree: root.addChildren([route]), history, isServer: false })
    for (const raw of ['?q=1&Q=2&q=3', '?q=1&q=3&Q=2', '?q=1&Q=2&q=3']) {
        history.push('/probe' + raw)
        await router.load()
        expect(router.state.location.href).toBe('/probe' + raw)
        expect(router.buildLocation({ to: '/probe', search: true }).href).toBe('/probe' + raw)
        expect(router.buildLocation({ to: '/probe', search: previous => ({ ...previous }) }).href).toBe('/probe' + raw)
        expect(router.buildLocation({ to: '/probe', search: previous => ({ ...previous, extra: 'ok' }) }).href).toBe('/probe' + raw + '&extra=ok')
    }
})
