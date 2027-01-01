import { createPageClient } from '@shalimar/runtime'
import type {
    ComponentProps,
    ApplicationContext,
} from '@generated/shalimar-types.g'
export const pages = createPageClient<ComponentProps, ApplicationContext>()
