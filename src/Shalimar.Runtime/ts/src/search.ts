interface QueryEntry {
    key: string
    value: string
    raw: string
}

// Enumerable symbols survive router object spreads without entering query keys.
// The pinned router treats symbol-bearing objects as opaque during structural
// sharing, so differently ordered queries cannot reuse obsolete raw metadata.
const queryState = Symbol('shalimar-query')

class PageSearchState {
    constructor(readonly raw: string, readonly entries: QueryEntry[]) {}
}

function scalarValues(value: unknown): string[] {
    const values = Array.isArray(value) ? value : [value]
    const result: string[] = []
    for (const item of values) {
        if (item === undefined) continue
        if (item !== null && !['string', 'number', 'boolean', 'bigint'].includes(typeof item)) {
            throw new TypeError('Page search values must be scalars or scalar arrays')
        }
        result.push(item === null ? '' : String(item))
    }
    return result
}

function equal(left: string[] | undefined, right: string[] | undefined): boolean {
    return left?.length === right?.length && (left?.every((value, index) => value === right?.[index]) ?? true)
}

function encodePair(key: string, value: string): string {
    return new URLSearchParams([[key, value]]).toString()
}

/** Preserve HTTP query values and order rather than applying JSON coercion. */
export function createPageSearchCodec() {
    return {
        parseSearch(raw: string): Record<string, unknown> {
            const search: Record<string, unknown> & { [queryState]?: PageSearchState } = Object.create(null)
            const entries: QueryEntry[] = []
            for (const part of raw.replace(/^\?/, '').split('&')) {
                for (const [key, value] of new URLSearchParams(part)) {
                    entries.push({ key, value, raw: part })
                    if (Object.hasOwn(search, key)) {
                        const previous = search[key]
                        search[key] = Array.isArray(previous) ? [...previous, value] : [previous, value]
                    } else {
                        search[key] = value
                    }
                }
            }
            search[queryState] = new PageSearchState(raw, entries)
            return search
        },
        stringifySearch(search: Record<string, unknown>): string {
            const state = (search as { [queryState]?: PageSearchState })[queryState]
            const requested = new Map<string, string[]>()
            for (const [key, value] of Object.entries(search)) {
                const values = scalarValues(value)
                if (values.length) requested.set(key, values)
            }
            const original = new Map<string, string[]>()
            for (const entry of state?.entries ?? []) {
                const values = original.get(entry.key) ?? []
                values.push(entry.value)
                original.set(entry.key, values)
            }
            if (state && requested.size === original.size &&
                [...original].every(([key, values]) => equal(values, requested.get(key)))) {
                return state.raw
            }

            // Keep unchanged entries in their original interleaving, including case
            // variants: ASP.NET combines q and Q while preserving their order.
            const parts: string[] = []
            const written = new Set<string>()
            for (const entry of state?.entries ?? []) {
                const values = requested.get(entry.key)
                if (equal(values, original.get(entry.key))) {
                    parts.push(entry.raw)
                    written.add(entry.key)
                } else if (!written.has(entry.key)) {
                    for (const value of values ?? []) parts.push(encodePair(entry.key, value))
                    written.add(entry.key)
                }
            }
            for (const [key, values] of requested) {
                if (!written.has(key)) {
                    for (const value of values) parts.push(encodePair(key, value))
                }
            }
            return parts.length ? '?' + parts.join('&') : ''
        },
    }
}
