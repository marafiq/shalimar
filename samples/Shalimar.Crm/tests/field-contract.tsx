import { createField, useNumberDraft } from '../Shared/form'
import type { Deal, SaveResult } from '../Shared/store'

// Compile-only regressions against generated C# contracts. Never imported by the app.
const DealField = createField<Deal>()
const valid = <DealField name="name" label="Name"><input /></DealField>
// @ts-expect-error A misspelled field cannot become an unbound validation label.
const misspelled = <DealField name="naem" label="Name"><input /></DealField>
// @ts-expect-error Fields from another entity cannot be bound to a Deal form.
const wrongEntity = <DealField name="email" label="Email"><input /></DealField>
const number = useNumberDraft<Deal>(0)
number.parse('value', 'Value')
// @ts-expect-error Numeric binding cannot silently parse a string domain field.
number.parse('name', 'Name')
// @ts-expect-error Saves must preserve outcomes; a boolean loses field paths and codes.
const flattened: SaveResult<Deal> = false
void [valid, misspelled, wrongEntity, flattened]
