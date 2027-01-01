export const mutationMediaType = 'application/vnd.shalimar.mutation.v1+json'

export interface MutationContract {
    input: unknown
    success: unknown
    error: unknown
    params: unknown
}
export interface MutationValidationError {
    /** JSON Pointer into the submitted document; the empty string denotes its root. */
    path: string
    code: string
    message: string
}
export type MutationOutcome<Success, Error> =
    | { kind: 'success'; data: Success }
    | { kind: 'rejected'; error: Error }
    | { kind: 'validation'; errors: readonly MutationValidationError[] }
    | { kind: 'incompatible'; assetVersion: string }
    | { kind: 'blocked'; code: string; status: number }
    | { kind: 'not-dispatched'; reason: 'cancelled' | 'input' | 'token' | 'configuration'; status?: number }
    | { kind: 'unknown'; reason: 'cancelled' | 'network' | 'authentication' | 'redirect' | 'protocol' | 'server'; status?: number }

export interface MutationClientOptions {
    /** Deployment path, for example /portal. Generated paths are relative to this path. */
    basePath?: string
    /** Application-relative path passed to MapShalimarMutationTokenEndpoint. */
    tokenPath?: string
    /** Defaults to the original page bootstrap version. Never refreshed automatically. */
    assetVersion?: string
}
interface TransportOptions extends MutationClientOptions {
    origin: string
    fetch: typeof fetch
    assetVersion: string
}
function object(value: unknown): value is Record<string, unknown> {
    return typeof value === 'object' && value !== null && !Array.isArray(value)
}
function localPath(path: string, origin: string): string {
    const parsed = new URL(path, origin)
    const pathname = path.split('?')[0]!
    if (!path.startsWith('/') || path.startsWith('//') || /[\\#\x00-\x20\x7f]/.test(path) || parsed.origin !== origin ||
        pathname.split('/').some(segment => /^(?:\.|%2e){1,2}$/i.test(segment))) {
        throw new Error('Expected a same-origin mutation path')
    }
    return path
}
function hasMediaType(response: Response): boolean {
    return response.headers.get('content-type')?.split(';')[0]?.trim().toLowerCase() === mutationMediaType
}
function validationErrors(value: unknown): value is MutationValidationError[] {
    return Array.isArray(value) && value.every(error => object(error) &&
        typeof error.path === 'string' && (error.path === '' || error.path.startsWith('/')) &&
        typeof error.code === 'string' && typeof error.message === 'string')
}
const blockedStatuses: Readonly<Record<string, number>> = {
    unsupported_protocol: 406, missing_version: 400, invalid_csrf: 400,
    unsupported_content_type: 415, body_too_large: 413, malformed_json: 400, invalid_request: 400,
}

/** Each call owns its request. No retries, navigation, shared cancellation, or latest-wins state. */
export class MutationTransport {
    private readonly basePath: string
    private readonly tokenPath: string
    private tokenQueue: Promise<void> = Promise.resolve()
    constructor(private readonly options: TransportOptions) {
        if (!options.assetVersion || !/^[\x21-\x7e]+$/.test(options.assetVersion)) throw new Error('Expected a deployment version')
        const basePath = options.basePath ?? ''
        if (/[?#]/.test(basePath)) throw new Error('Invalid deployment base path')
        this.basePath = basePath === '' || basePath === '/' ? '' : localPath(basePath, options.origin).replace(/\/$/, '')
        this.tokenPath = localPath(this.basePath + localPath(options.tokenPath ?? '/_shalimar/mutation-token', options.origin), options.origin)
    }

    async execute<S, E>(mutation: string, path: string, input: unknown, signal?: AbortSignal): Promise<MutationOutcome<S, E>> {
        if (signal?.aborted) return { kind: 'not-dispatched', reason: 'cancelled' }
        let url: string
        let body: string
        try {
            url = localPath(this.basePath + localPath(path, this.options.origin), this.options.origin)
            if (input == null) throw new Error('Input root cannot be null')
            const serialized = JSON.stringify(input)
            if (serialized === undefined) throw new Error('Input is not JSON')
            body = serialized
        } catch {
            return { kind: 'not-dispatched', reason: 'input' }
        }
        // Serialize only token GETs: simultaneous first-use GETs can mint competing CSRF cookies.
        const acquisition = this.tokenQueue.then(() => this.fetchToken(signal))
        this.tokenQueue = acquisition.then(() => {}, () => {})
        const acquired = signal ? await this.awaitToken(acquisition, signal) : await acquisition
        if (!('token' in acquired)) return acquired
        const token = acquired.token
        if (signal?.aborted) return { kind: 'not-dispatched', reason: 'cancelled' }

        return this.dispatch<S, E>(mutation, url, body, token, signal)
    }

    private awaitToken(task: Promise<TokenOutcome>, signal: AbortSignal): Promise<TokenOutcome> {
        return new Promise(resolve => {
            const cancelled = () => resolve({ kind: 'not-dispatched', reason: 'cancelled' })
            signal.addEventListener('abort', cancelled, { once: true })
            task.then(value => { signal.removeEventListener('abort', cancelled); resolve(value) },
                () => { signal.removeEventListener('abort', cancelled); resolve({ kind: 'not-dispatched', reason: 'token' }) })
            if (signal.aborted) { signal.removeEventListener('abort', cancelled); cancelled() }
        })
    }

    private async fetchToken(signal?: AbortSignal): Promise<TokenOutcome> {
        if (signal?.aborted) return { kind: 'not-dispatched', reason: 'cancelled' }
        let token: string
        let tokenStatus: number | undefined
        try {
            const response = await this.options.fetch(this.tokenPath, {
                method: 'GET', credentials: 'same-origin', cache: 'no-store', redirect: 'manual', signal,
                headers: { Accept: mutationMediaType },
            })
            tokenStatus = response.status
            if (signal?.aborted) return { kind: 'not-dispatched', reason: 'cancelled' }
            if (!response.ok || !hasMediaType(response)) return { kind: 'not-dispatched', reason: 'token', status: response.status }
            const value: unknown = await response.json()
            if (signal?.aborted) return { kind: 'not-dispatched', reason: 'cancelled' }
            if (!object(value) || value.protocol !== 1 || value.kind !== 'token' ||
                typeof value.token !== 'string' || !value.token || typeof value.assetVersion !== 'string' || !value.assetVersion) {
                return { kind: 'not-dispatched', reason: 'token', status: response.status }
            }
            if (value.assetVersion !== this.options.assetVersion) return { kind: 'incompatible', assetVersion: value.assetVersion }
            token = value.token
        } catch {
            return { kind: 'not-dispatched', reason: signal?.aborted ? 'cancelled' : 'token', status: tokenStatus }
        }
        return { token }
    }

    private async dispatch<S, E>(mutation: string, url: string, body: string, token: string, signal?: AbortSignal): Promise<MutationOutcome<S, E>> {
        // After fetch is called, cancellation/network errors cannot establish whether a write committed.
        let response: Response
        try {
            response = await this.options.fetch(url, {
                method: 'POST', credentials: 'same-origin', cache: 'no-store', redirect: 'manual', signal,
                headers: { Accept: mutationMediaType, 'Content-Type': mutationMediaType,
                    'X-Shalimar-Version': this.options.assetVersion, 'X-Shalimar-CSRF': token },
                body,
            })
        } catch {
            return { kind: 'unknown', reason: signal?.aborted ? 'cancelled' : 'network' }
        }
        const status = response.status
        if (signal?.aborted) return { kind: 'unknown', reason: 'cancelled', status }
        if (response.type === 'opaqueredirect' || status >= 300 && status < 400) return { kind: 'unknown', reason: 'redirect', status }
        if (!hasMediaType(response)) return { kind: 'unknown', reason: status === 401 || status === 403 ? 'authentication' : status >= 500 ? 'server' : 'protocol', status }
        let value: unknown
        try {
            value = await response.json()
        } catch {
            return { kind: 'unknown', reason: signal?.aborted ? 'cancelled' : 'protocol', status }
        }
        if (signal?.aborted) return { kind: 'unknown', reason: 'cancelled', status }
        if (!object(value) || value.protocol !== 1 || value.mutation !== mutation || typeof value.assetVersion !== 'string' || !value.assetVersion) {
            return { kind: 'unknown', reason: 'protocol', status }
        }
        if (status === 409 && value.kind === 'incompatible') return { kind: 'incompatible', assetVersion: value.assetVersion }
        if (value.assetVersion !== this.options.assetVersion) return { kind: 'unknown', reason: 'protocol', status }
        if (status === 200 && value.kind === 'success' && value.data != null) return { kind: 'success', data: value.data as S }
        if (status === 409 && value.kind === 'rejected' && value.error != null) return { kind: 'rejected', error: value.error as E }
        if (status === 422 && value.kind === 'validation' && validationErrors(value.errors)) return { kind: 'validation', errors: value.errors }
        if (value.kind === 'invalid' && typeof value.code === 'string' && Object.hasOwn(blockedStatuses, value.code) && blockedStatuses[value.code] === status) {
            return { kind: 'blocked', code: value.code, status }
        }
        return { kind: 'unknown', reason: status >= 500 ? 'server' : 'protocol', status }
    }
}

type TokenOutcome = { token: string } | Extract<MutationOutcome<never, never>, { kind: 'not-dispatched' | 'incompatible' }>

/** Bind to compiler-generated MutationContracts and mutationPaths. */
export function createMutationClient<Contracts extends { [K in keyof Contracts]: MutationContract }>(
    paths: { [K in keyof Contracts]: (params: Contracts[K]['params']) => string },
    options: MutationClientOptions = {},
) {
    let transport: MutationTransport | undefined
    return {
        async execute<K extends keyof Contracts & string>(name: K,
            request: { params: Contracts[K]['params']; input: Contracts[K]['input']; signal?: AbortSignal },
        ): Promise<MutationOutcome<Contracts[K]['success'], Contracts[K]['error']>> {
            if (request.signal?.aborted) return { kind: 'not-dispatched', reason: 'cancelled' }
            let path: string
            try { path = paths[name](request.params) }
            catch { return { kind: 'not-dispatched', reason: 'input' } }
            try {
                if (!transport) {
                    let assetVersion = options.assetVersion
                    if (assetVersion === undefined) {
                        const element = document.getElementById('__SHALIMAR_PAGE__')
                        if (element?.getAttribute('type') !== 'application/json') throw new Error('Missing page bootstrap')
                        const bootstrap: unknown = JSON.parse(element.textContent ?? '')
                        if (!object(bootstrap) || bootstrap.protocol !== 1 || bootstrap.kind !== 'page' || typeof bootstrap.assetVersion !== 'string') throw new Error('Invalid page bootstrap')
                        assetVersion = bootstrap.assetVersion
                    }
                    transport = new MutationTransport({ ...options, assetVersion, origin: window.location.origin, fetch: window.fetch.bind(window) })
                }
            } catch { return { kind: 'not-dispatched', reason: 'configuration' } }
            return transport.execute(name, path, request.input, request.signal)
        },
    }
}
