import { createContext, useContext, useEffect, type ReactNode } from 'react'
import { redirect, useMatches } from '@tanstack/react-router'
import { createPageSearchCodec } from './search'
import { PageDocumentNavigation, PageProtocolError, PageTransport, type PageEnvelope } from './page-transport'

/** Bind once to the compiler-generated props map and application context. */
export function createPageClient<Props, Context>() {
    const ContextSlot = createContext<{ value: Context } | undefined>(undefined)
    const loadedPages = new WeakSet<object>()
    let transport: PageTransport | undefined
    function getTransport() {
        if (!transport) {
            const element = document.getElementById('__SHALIMAR_PAGE__')
            if (!element || element.getAttribute('type') !== 'application/json') {
                throw new PageProtocolError('Missing Shalimar bootstrap')
            }
            let bootstrap: unknown
            try {
                bootstrap = JSON.parse(element.textContent ?? '')
            } catch {
                throw new PageProtocolError('Invalid Shalimar bootstrap JSON')
            }
            transport = new PageTransport({
                origin: window.location.origin,
                initialUrl: window.location.pathname + window.location.search,
                bootstrap,
                fetch: window.fetch.bind(window),
            })
        }
        return transport
    }
    return {
        routerOptions: {
            ...createPageSearchCodec(),
            defaultPreload: false as const,
            defaultStaleReloadMode: 'blocking' as const,
        },
        route<Key extends keyof Props & string>(key: Key) {
            return {
                preload: false as const,
                staleTime: 0,
                gcTime: 0,
                shouldReload: true,
                validateSearch: (search: Record<string, unknown>) => search,
                loaderDeps: ({ search }: { search: Record<string, unknown> }) => search,
                loader: {
                    staleReloadMode: 'blocking' as const,
                    handler: async ({ location, abortController }: { location: { publicHref: string }; abortController: AbortController }) => {
                        try {
                            // publicHref retains the deployment basepath; href is the internal route URL.
                            const page = await getTransport().load<Props[Key], Context>(key, location.publicHref, abortController.signal)
                            abortController.signal.throwIfAborted()
                            getTransport().assertCurrent(page)
                            loadedPages.add(page)
                            return page
                        } catch (error) {
                            abortController.signal.throwIfAborted()
                            if (error instanceof PageDocumentNavigation) {
                                error.assertCurrent()
                                throw redirect({ href: error.href, reloadDocument: true })
                            }
                            throw error
                        }
                    },
                },
            }
        },
        Provider({ children }: { children: ReactNode }) {
            // Only committed router matches may publish loaded page context/title.
            const matches = useMatches()
            const data = [...matches].reverse().find(match => match.status === 'success' &&
                typeof match.loaderData === 'object' && match.loaderData !== null && loadedPages.has(match.loaderData))?.loaderData
            const page = data as PageEnvelope<unknown, Context> | undefined
            useEffect(() => {
                if (page) {
                    document.title = page.title
                }
            }, [page])
            return <ContextSlot.Provider value={page ? { value: page.context } : undefined}>{children}</ContextSlot.Provider>
        },
        useContext(): Context {
            const context = useContext(ContextSlot)
            if (!context) {
                throw new PageProtocolError('No committed Shalimar page context')
            }
            return context.value
        },
    }
}
