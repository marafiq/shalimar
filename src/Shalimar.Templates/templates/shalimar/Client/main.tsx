import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { RouterProvider, createRouter } from '@tanstack/react-router'
import { routeTree } from '@generated/routeTree.gen'
import type { ComponentProps } from '@generated/shalimar-types.g'

// Get context from server-injected globals
declare global {
    interface Window {
        __SHALIMAR_PROPS__?: ComponentProps['homeProps']
    }
}

// Create router instance
const router = createRouter({ routeTree })

// Type registration for router
declare module '@tanstack/react-router' {
    interface Register {
        router: typeof router
    }
}

const rootElement = document.getElementById('root')!
if (!rootElement.innerHTML) {
    const root = createRoot(rootElement)
    root.render(
        <StrictMode>
            <RouterProvider router={router} />
        </StrictMode>
    )
}
