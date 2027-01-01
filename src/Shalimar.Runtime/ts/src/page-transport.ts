export const pageMediaType = 'application/vnd.shalimar.page.v1+json'
export interface PageEnvelope<P, C> {
    protocol: 1
    kind: 'page'
    component: string
    url: string
    title: string
    assetVersion: string
    context: C
    props: P
}
export class PageProtocolError extends Error {
    constructor(message: string, public readonly status?: number) {
        super(message)
        this.name = 'PageProtocolError'
    }
}
export class PageDocumentNavigation extends Error {
    constructor(public readonly href: string, public readonly assertCurrent: () => void) {
        super('Document navigation required')
        this.name = 'PageDocumentNavigation'
    }
}
export interface PageTransportOptions {
    origin: string
    initialUrl: string
    bootstrap: unknown
    fetch: typeof fetch
}
function object(value: unknown): value is Record<string, unknown> {
    return typeof value === 'object' && value !== null
}
function localUrl(value: string, origin: string): string {
    if (!value.startsWith('/') || value.startsWith('//') || value.includes('\\')) {
        throw new PageProtocolError('Expected a local page URL')
    }
    const parsed = new URL(value, origin)
    if (parsed.origin !== origin) {
        throw new PageProtocolError('Cross-origin page URL')
    }
    // Validate with URL, but preserve request spelling for fetch/document handoff.
    return value.split('#')[0]!
}
function comparisonKey(value: string): string {
    // Comparison only: normalize unreserved escapes/case without decoding slashes.
    return value.replace(/%[0-9a-f]{2}/gi, code => {
        const char = String.fromCharCode(parseInt(code.slice(1), 16))
        return /[A-Za-z0-9._~-]/.test(char) ? char : code.toUpperCase()
    })
}
function envelope(value: unknown, origin: string): PageEnvelope<unknown, unknown> {
    if (!object(value) || value.protocol !== 1 || value.kind !== 'page' || typeof value.component !== 'string' ||
        !value.component || typeof value.url !== 'string' || value.url.includes('#') || typeof value.title !== 'string' ||
        typeof value.assetVersion !== 'string' || !value.assetVersion || value.props == null || value.context == null) {
        throw new PageProtocolError('Invalid Shalimar page envelope')
    }
    localUrl(value.url, origin)
    return {
        protocol: 1,
        kind: 'page',
        component: value.component,
        url: value.url,
        title: value.title,
        assetVersion: value.assetVersion,
        props: value.props,
        context: value.context,
    }
}
/** One instance per browser application. The router owns navigation and commits. */
export class PageTransport {
    private bootstrap: PageEnvelope<unknown, unknown> | undefined
    private readonly version: string
    private generation = 0
    // Guards survive the router adapter await boundary without retaining old pages.
    private readonly owners = new WeakMap<object, () => void>()
    assertCurrent(page: object) {
        this.owners.get(page)?.()
    }
    constructor(private readonly options: PageTransportOptions) {
        this.bootstrap = envelope(options.bootstrap, options.origin)
        this.version = this.bootstrap.assetVersion
    }
    async load<P, C>(component: string, href: string, signal: AbortSignal): Promise<PageEnvelope<P, C>> {
        const url = localUrl(href, this.options.origin)
        signal.throwIfAborted()
        const generation = ++this.generation
        const owned = () => {
            signal.throwIfAborted()
            if (generation !== this.generation) {
                throw new DOMException('Superseded page request', 'AbortError')
            }
        }
        owned()
        const bootstrap = this.bootstrap
        this.bootstrap = undefined
        if (bootstrap && component === bootstrap.component &&
            comparisonKey(url) === comparisonKey(bootstrap.url) &&
            comparisonKey(url) === comparisonKey(localUrl(this.options.initialUrl, this.options.origin))) {
            this.owners.set(bootstrap, owned)
            // Same contract boundary as fetched pages; no nested DTO validator is implied.
            return bootstrap as PageEnvelope<P, C>
        }
        let response: Response
        try {
            response = await this.options.fetch(url, {
                signal,
                credentials: 'same-origin',
                cache: 'no-store',
                redirect: 'manual',
                headers: { Accept: pageMediaType, 'X-Shalimar-Version': this.version },
            })
        } catch (error) {
            owned()
            throw error
        }
        owned()
        if (response.type === 'opaqueredirect' || response.status >= 300 && response.status < 400) {
            throw new PageDocumentNavigation(url, owned)
        }
        if (response.headers.get('content-type')?.split(';')[0]?.trim().toLowerCase() !== pageMediaType) {
            throw new PageProtocolError('Expected a Shalimar page response', response.status)
        }
        let body: unknown
        try {
            body = await response.json()
        } catch {
            owned()
            throw new PageProtocolError('Invalid page JSON', response.status)
        }
        owned()
        if (response.status === 409 && object(body) && body.protocol === 1 && body.kind === 'reload') {
            throw new PageDocumentNavigation(url, owned)
        }
        if (!response.ok) {
            throw new PageProtocolError(`Page request failed (${response.status})`, response.status)
        }
        const page = envelope(body, this.options.origin)
        if (page.component !== component || comparisonKey(page.url) !== comparisonKey(url)) {
            throw new PageProtocolError('Page response does not match its route')
        }
        if (page.assetVersion !== this.version) {
            throw new PageDocumentNavigation(url, owned)
        }
        owned()
        this.owners.set(page, owned)
        // Nested payload types come from generated server contracts, not duplicate validation.
        return page as PageEnvelope<P, C>
    }
}
