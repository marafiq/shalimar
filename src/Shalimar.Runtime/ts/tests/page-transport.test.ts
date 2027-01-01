import { test, expect } from 'bun:test'
import { PageTransport, PageDocumentNavigation, PageProtocolError, pageMediaType } from '../src/page-transport'
const page = (url = '/', component = 'home', props: unknown = { message: url }) => ({ protocol: 1, kind: 'page', component, url, title: url, assetVersion: 'v1', props, context: { path: url } })
const response = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status, headers: { 'content-type': pageMediaType } })
const signal = () => new AbortController().signal
function client(fetcher: typeof fetch, bootstrap: unknown = page()) {
    return new PageTransport({ origin: 'https://example.test', initialUrl: '/', bootstrap, fetch: fetcher })
}
test('bootstrap consumed once; subsequent query and history requests fetch', async () => {
    const calls: RequestInit[] = []
    const transport = client((async (url, options) => { calls.push(options!); return response(page(String(url))) }) as typeof fetch)
    await transport.load('home', '/', signal()); expect(calls.length).toBe(0)
    await transport.load('home', '/?q=next', signal()); await transport.load('home', '/', signal())
    expect(calls.length).toBe(2); expect(calls[0]?.redirect).toBe('manual'); expect(calls[0]?.cache).toBe('no-store')
    expect(calls[0]?.headers).toEqual({ Accept: pageMediaType, 'X-Shalimar-Version': 'v1' })
})
test('superseded response cannot trigger reload', async () => {
    let release!: (value: Response) => void
    const transport = client((async url => String(url) === '/slow' ? await new Promise<Response>(resolve => { release = resolve }) : response(page(String(url)))) as typeof fetch)
    const old = transport.load('home', '/slow', signal()).catch(error => error)
    const current = await transport.load('home', '/fast', signal())
    release(response({ protocol: 1, kind: 'reload' }, 409))
    expect((await old).name).toBe('AbortError'); transport.assertCurrent(current)
})
test('ownership is checked after JSON body', async () => {
    let release!: (value: unknown) => void
    const transport = client((async url => String(url) === '/slow' ? {
        status: 200, ok: true, type: 'basic', headers: new Headers({ 'content-type': pageMediaType }),
        json: () => new Promise(resolve => { release = resolve }),
    } as Response : response(page(String(url)))) as typeof fetch)
    const old = transport.load('home', '/slow', signal()).catch(error => error)
    await Promise.resolve(); await transport.load('home', '/fast', signal()); release(page('/slow'))
    expect((await old).name).toBe('AbortError')
})
test('redirect directives cannot outlive request ownership', async () => {
    const transport = client((async url => String(url) === '/login' ? new Response(null, { status: 302, headers: { Location: 'https://elsewhere.test' } }) : response(page(String(url)))) as typeof fetch)
    const redirect = await transport.load('home', '/login', signal()).catch(error => error)
    expect(redirect).toBeInstanceOf(PageDocumentNavigation); expect(redirect.href).toBe('/login')
    await transport.load('home', '/fast', signal()); expect(() => redirect.assertCurrent()).toThrow()
})
test('abort wins over response', async () => {
    const controller = new AbortController()
    const transport = client((async () => { controller.abort(); return response(page('/new')) }) as typeof fetch)
    await expect(transport.load('home', '/new', controller.signal)).rejects.toHaveProperty('name', 'AbortError')
})
test.each([response(page('/wrong')), response(page('/new', 'wrong')), response({ ...page('/new'), props: null }), response({ ...page('/new'), context: null }), new Response('<html/>'), response(page('/new'), 403)])('invalid response rejected', async value => {
    await expect(client((async () => value) as typeof fetch).load('home', '/new', signal())).rejects.toBeInstanceOf(PageProtocolError)
})
test('version mismatch reloads; malformed409 does not', async () => {
    for (const value of [response({ protocol: 1, kind: 'reload' }, 409), response({ ...page('/new'), assetVersion: 'v2' })])
        await expect(client((async () => value) as typeof fetch).load('home', '/new', signal())).rejects.toBeInstanceOf(PageDocumentNavigation)
    await expect(client((async () => response({}, 409)) as typeof fetch).load('home', '/new', signal())).rejects.toBeInstanceOf(PageProtocolError)
})
test('unreserved encodings normalize; encoded slash stays distinct', async () => {
    await expect(client((async () => response(page('/a?q=%2F'))) as typeof fetch).load('home', '/%61?q=%2f', signal())).resolves.toHaveProperty('url', '/a?q=%2F')
    await expect(client((async () => response(page('/a/b'))) as typeof fetch).load('home', '/a%2Fb', signal())).rejects.toBeInstanceOf(PageProtocolError)
})
test('late network rejection is converted into cancellation after newer request', async () => {
    let reject!: (reason: unknown) => void
    const transport = client((async url => String(url) === '/slow' ? await new Promise<Response>((_, no) => { reject = no }) : response(page(String(url)))) as typeof fetch)
    const old = transport.load('home', '/slow', signal()).catch(error => error)
    await transport.load('home', '/fast', signal()); reject(new TypeError('Network failure'))
    expect((await old).name).toBe('AbortError')
})
test('fetch and document handoff retain requested query spelling', async () => {
    const urls: string[] = []
    const transport = client((async url => { urls.push(String(url)); return response({ protocol: 1, kind: 'reload' }, 409) }) as typeof fetch)
    const result = await transport.load('home', '/page?q=%61', signal()).catch(error => error)
    expect(urls).toEqual(['/page?q=%61']); expect(result.href).toBe('/page?q=%61')
})
