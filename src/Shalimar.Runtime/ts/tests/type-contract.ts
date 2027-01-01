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
