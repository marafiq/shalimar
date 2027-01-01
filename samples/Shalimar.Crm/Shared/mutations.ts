import { createMutationClient } from '@shalimar/runtime'
import type { MutationContracts } from '@generated/shalimar-types.g'
import { mutationPaths } from '@generated/shalimar-paths.g'

export const mutations = createMutationClient<MutationContracts>(mutationPaths)
