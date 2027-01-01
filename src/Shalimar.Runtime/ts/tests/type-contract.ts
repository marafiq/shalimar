import { createPageClient } from '../src/pages'
const pages = createPageClient<{ home: { message: string }; detail: { id: number } }, { environment: string }>()
// @ts-expect-error Component names are constrained by the generated component map.
pages.route('missing')
const home = pages.route('home')
type HomeData = Awaited<ReturnType<typeof home.loader.handler>>
declare const page: HomeData
const message: string = page.props.message
// @ts-expect-error A different component's props cannot leak into this loader.
const id: number = page.props.id
const context: string = pages.useContext().environment
// @ts-expect-error Context comes from the application's generated context type.
pages.useContext().unknownField
void message; void id; void context

import { createMutationClient } from '../src/mutations'
interface Mutations {
    save: { input: { lines: { name: string; tags: string[] }[] }; params: { id: string }; success: { revision: number }; error: { reason: string } }
    remove: { input: { reason: string }; params: Record<string, never>; success: boolean; error: string }
}
const mutations = createMutationClient<Mutations>({ save: params => `/items/${params.id}`, remove: () => '/remove' })
mutations.execute('save', { params: { id: '1' }, input: { lines: [{ name: 'one', tags: ['tag'] }] } })
// @ts-expect-error Operation keys come from the generated contract.
mutations.execute('missing', { params: {}, input: {} })
// @ts-expect-error Required route parameter.
mutations.execute('save', { params: {}, input: { lines: [] } })
// @ts-expect-error Nested nullability is preserved.
mutations.execute('save', { params: { id: '1' }, input: { lines: [{ name: 'one', tags: [null] }] } })
// @ts-expect-error A request for a different operation cannot be passed here.
mutations.execute('remove', { params: {}, input: { lines: [] } })
// @ts-expect-error Parameterless operations do not accept invented path parameters.
mutations.execute('remove', { params: { id: '1' }, input: { reason: 'obsolete' } })
async function resultTypes() {
    const result = await mutations.execute('save', { params: { id: '1' }, input: { lines: [] } })
    if (result.kind === 'success') {
        const revision: number = result.data.revision
        // @ts-expect-error A domain rejection is not a successful payload.
        result.error
        void revision
    }
    if (result.kind === 'rejected') {
        const reason: string = result.error.reason
        // @ts-expect-error Success is unavailable on rejection.
        result.data
        void reason
    }
    // @ts-expect-error Narrow the outcome before using a payload.
    result.data
}
void resultTypes
