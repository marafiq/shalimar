import type { ReactNode } from 'react'
import { CrmProvider, type CrmSnapshot } from './store'
import { EditorProvider } from './editor'
import { AppShell } from './AppShell'

export function CrmPage({
    data,
    children,
}: {
    data: CrmSnapshot
    children: ReactNode
}) {
    return (
        <CrmProvider initialData={data}>
            <EditorProvider>
                <AppShell>{children}</AppShell>
            </EditorProvider>
        </CrmProvider>
    )
}
