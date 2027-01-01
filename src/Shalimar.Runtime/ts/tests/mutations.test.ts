import { test, expect } from 'bun:test'
import { MutationTransport, mutationMediaType } from '../src/mutations'

const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status, headers: { 'content-type': mutationMediaType } })
const token = (assetVersion = 'v1') => json({ protocol: 1, kind: 'token', token: 'identity-token', assetVersion })
const envelope = (fields: object = {}) => ({ protocol: 1, kind: 'success', mutation: 'save', assetVersion: 'v1', data: { saved: true }, ...fields })
function client(post: (path: string, init: RequestInit) => Promise<Response> | Response, get = () => Promise.resolve(token())) {
    return new MutationTransport({ origin: 'https://example.test', assetVersion: 'v1', fetch: (async (url, init) =>
        init?.method === 'GET' ? get() : post(String(url), init!)) as typeof fetch })
}

test('uses a fresh token and exact fixed transport settings for each independent invocation', async () => {
    const calls: [string, RequestInit][] = []
    const transport = new MutationTransport({ origin: 'https://example.test', assetVersion: 'v1', basePath: '/portal/',
        fetch: (async (url, init) => { calls.push([String(url), init!]); return init?.method === 'GET' ? token() : json(envelope()) }) as typeof fetch })
    for (let i = 0; i < 2; i++) expect(await transport.execute('save', '/items/a%2Fb', { tags: ['one'] })).toEqual({ kind: 'success', data: { saved: true } })
    expect(calls.map(([url]) => url)).toEqual(['/portal/_shalimar/mutation-token', '/portal/items/a%2Fb', '/portal/_shalimar/mutation-token', '/portal/items/a%2Fb'])
    expect(calls[1]![1]).toMatchObject({ method: 'POST', credentials: 'same-origin', cache: 'no-store', redirect: 'manual',
        body: '{"tags":["one"]}', headers: { Accept: mutationMediaType, 'Content-Type': mutationMediaType, 'X-Shalimar-Version': 'v1', 'X-Shalimar-CSRF': 'identity-token' } })
})

test.each([
    [200, envelope(), { kind: 'success', data: { saved: true } }],
    [409, envelope({ kind: 'rejected', error: { reason: 'sold-out' } }), { kind: 'rejected', error: { reason: 'sold-out' } }],
    [422, envelope({ kind: 'validation', errors: [{ path: '/lines/0/name', code: 'required', message: 'Required' }] }), { kind: 'validation', errors: [{ path: '/lines/0/name', code: 'required', message: 'Required' }] }],
    [409, envelope({ kind: 'incompatible', assetVersion: 'v2' }), { kind: 'incompatible', assetVersion: 'v2' }],
    [400, envelope({ kind: 'invalid', code: 'invalid_csrf' }), { kind: 'blocked', code: 'invalid_csrf', status: 400 }],
] as const)('recognizes only matching typed outcomes (%s)', async (status, body, expected) => {
    expect(await client(() => json(body, status)).execute('save', '/items', {})).toEqual(expected)
})

test.each([
    [envelope({ mutation: 'another' }), 200], [envelope({ assetVersion: 'v2' }), 200],
    [envelope({ protocol: 2 }), 200], [envelope({ data: null }), 200],
    [envelope({ kind: 'rejected', error: null }), 409], [envelope(), 422],
    [envelope({ kind: 'validation', errors: [{ path: 'CLR.Name', code: 'invalid', message: 'Invalid' }] }), 422],
    [envelope({ kind: 'invalid', code: 'forged-code' }), 400],
    [envelope({ kind: 'invalid', code: 'invalid_csrf' }), 403],
] as const)('malformed or mismatched envelopes leave the outcome unknown', async (body, status) => {
    expect(await client(() => json(body, status)).execute('save', '/items', {})).toEqual({ kind: 'unknown', reason: 'protocol', status })
})

test.each([401, 403, 500, 502, 302])('nonprotocol HTTP %s never triggers navigation or replay', async status => {
    let posts = 0
    const transport = client(() => { posts++; return new Response(null, { status, headers: { Location: '/login' } }) })
    expect(await transport.execute('save', '/items', {})).toEqual({ kind: 'unknown', reason: status === 302 ? 'redirect' : status < 500 ? 'authentication' : 'server', status })
    expect(posts).toBe(1)
})

test('network loss after a recorded write is unknown and is never retried', async () => {
    let writes = 0
    const transport = client(() => { writes++; throw new TypeError('Connection lost after commit') })
    expect(await transport.execute('save', '/items', {})).toEqual({ kind: 'unknown', reason: 'network' })
    expect(writes).toBe(1)
})

test('cancellation before dispatch performs no requests', async () => {
    let calls = 0
    const controller = new AbortController(); controller.abort()
    const transport = client(() => { calls++; return json(envelope()) }, async () => { calls++; return token() })
    expect(await transport.execute('save', '/items', {}, controller.signal)).toEqual({ kind: 'not-dispatched', reason: 'cancelled' })
    expect(calls).toBe(0)
})

test('cancellation while obtaining a token prevents dispatch', async () => {
    let posts = 0
    const controller = new AbortController()
    const transport = client(() => { posts++; return json(envelope()) }, async () => { controller.abort(); return token() })
    expect(await transport.execute('save', '/items', {}, controller.signal)).toEqual({ kind: 'not-dispatched', reason: 'cancelled' })
    expect(posts).toBe(0)
})

test('cancellation after dispatch remains unknown even when the response arrives', async () => {
    const controller = new AbortController()
    const transport = client(() => { controller.abort(); return json(envelope()) })
    expect(await transport.execute('save', '/items', {}, controller.signal)).toEqual({ kind: 'unknown', reason: 'cancelled', status: 200 })
})

test('cancellation during response parsing remains unknown', async () => {
    const controller = new AbortController()
    const transport = client(() => ({ ...json(envelope()), status: 200, headers: new Headers({ 'content-type': mutationMediaType }),
        json: async () => { controller.abort(); return envelope() } }) as Response)
    expect(await transport.execute('save', '/items', {}, controller.signal)).toEqual({ kind: 'unknown', reason: 'cancelled', status: 200 })
})

test('overlapping calls may finish in reverse order without losing either outcome', async () => {
    let release!: (response: Response) => void
    let dispatched!: () => void
    const started = new Promise<void>(resolve => { dispatched = resolve })
    const transport = client(path => path === '/slow' ? new Promise<Response>(resolve => { release = resolve; dispatched() }) : json(envelope({ data: { id: 2 } })))
    const slow = transport.execute('save', '/slow', {})
    await started
    expect(await transport.execute('save', '/fast', {})).toEqual({ kind: 'success', data: { id: 2 } })
    release(json(envelope({ data: { id: 1 } })))
    expect(await slow).toEqual({ kind: 'success', data: { id: 1 } })
})

test('aborting one caller does not cancel another', async () => {
    const controller = new AbortController()
    const transport = client(path => { if (path === '/cancel') controller.abort(); return json(envelope()) })
    expect((await transport.execute('save', '/cancel', {}, controller.signal)).kind).toBe('unknown')
    expect((await transport.execute('save', '/next', {})).kind).toBe('success')
})

test('stale token version prevents POST without replacing the page contract version', async () => {
    let posts = 0; let gets = 0
    const transport = client(() => { posts++; return json(envelope()) }, async () => { gets++; return token('v2') })
    for (let i = 0; i < 2; i++) expect(await transport.execute('save', '/items', {})).toEqual({ kind: 'incompatible', assetVersion: 'v2' })
    expect(posts).toBe(0); expect(gets).toBe(2)
})

test.each([new Response(null, { status: 302 }), json({}), new Response('{', { headers: { 'content-type': mutationMediaType } })])('invalid token responses prevent POST', async response => {
    let posts = 0
    const result = await client(() => { posts++; return json(envelope()) }, async () => response).execute('save', '/items', {})
    expect(result.kind).toBe('not-dispatched'); expect(posts).toBe(0)
})

test.each(['https://elsewhere.test/items', '//elsewhere.test/items', '/\\elsewhere.test/items', '/items#fragment'])('rejects unsafe paths before token acquisition (%s)', async path => {
    let gets = 0
    const result = await client(() => json(envelope()), async () => { gets++; return token() }).execute('save', path, {})
    expect(result).toEqual({ kind: 'not-dispatched', reason: 'input' }); expect(gets).toBe(0)
})

test.each([null, undefined, 1n, { toJSON: () => { throw new Error('Bad input') } }])('unserializable input never dispatches', async input => {
    expect(await client(() => { throw new Error('Must not dispatch') }).execute('save', '/items', input)).toEqual({ kind: 'not-dispatched', reason: 'input' })
})

test('malformed response body after dispatch remains unknown', async () => {
    expect(await client(() => new Response('{', { headers: { 'content-type': mutationMediaType } })).execute('save', '/items', {})).toEqual({ kind: 'unknown', reason: 'protocol', status: 200 })
})

test('first-use concurrent calls cannot mint competing antiforgery cookies', async () => {
    let cookie: string | undefined
    let issued = 0; let writes = 0
    const transport = new MutationTransport({ origin: 'https://example.test', assetVersion: 'v1', fetch: (async (_, init) => {
        if (init?.method === 'GET') {
            const value = cookie ?? `cookie-${++issued}`
            await Promise.resolve()
            cookie = value
            return json({ protocol: 1, kind: 'token', token: value, assetVersion: 'v1' })
        }
        if (new Headers(init?.headers).get('X-Shalimar-CSRF') !== cookie) return json(envelope({ kind: 'invalid', code: 'invalid_csrf' }), 400)
        writes++
        return json(envelope())
    }) as typeof fetch })
    const results = await Promise.all([transport.execute('save', '/one', {}), transport.execute('save', '/two', {})])
    expect(results.map(result => result.kind)).toEqual(['success', 'success'])
    expect(writes).toBe(2); expect(issued).toBe(1)
})

test('a caller can cancel while waiting for another token without cancelling that caller', async () => {
    let release!: () => void; let started!: () => void
    const ready = new Promise<void>(resolve => { started = resolve })
    let gets = 0; let posts = 0
    const transport = client(() => { posts++; return json(envelope()) }, async () => {
        gets++
        if (gets === 1) await new Promise<void>(resolve => { release = resolve; started() })
        return token()
    })
    const first = transport.execute('save', '/first', {})
    await ready
    const controller = new AbortController()
    const cancelled = transport.execute('save', '/cancelled', {}, controller.signal)
    controller.abort()
    expect(await cancelled).toEqual({ kind: 'not-dispatched', reason: 'cancelled' })
    release()
    expect((await first).kind).toBe('success')
    expect((await transport.execute('save', '/last', {})).kind).toBe('success')
    expect(gets).toBe(2); expect(posts).toBe(2)
})

test.each(['/../write', '/%2e%2e/write', '/.%2E/write', '/a/./write', '/a\t/write'])('rejects path normalization (%s)', async path => {
    expect(await client(() => { throw new Error('Must not dispatch') }).execute('save', path, {})).toEqual({ kind: 'not-dispatched', reason: 'input' })
})

test.each([{ basePath: '/portal/..' }, { basePath: '/portal', tokenPath: 'token' }, { tokenPath: '/../token' }])('rejects malformed configuration paths', options => {
    expect(() => new MutationTransport({ ...options, origin: 'https://example.test', assetVersion: 'v1', fetch })).toThrow()
})
