# FluentValidation integration

Use the `Shalimar.FluentValidation` package to write business rules against C#
members. The starter template includes it; applications can reference it
independently of the core runtime.

```csharp
using FluentValidation;
using Shalimar;

public sealed class OrderValidator : ShalimarValidator<CreateOrder>
{
    public OrderValidator()
    {
        RuleFor(order => order.Customer.Name).NotEmpty();
        RuleForEach(order => order.Lines)
            .ChildRules(line => line.RuleFor(value => value.Quantity).GreaterThan(0));
    }
}
```

Register the validator through the existing mutation validation interface:

```csharp
builder.Services.AddScoped<IMutationValidator<CreateOrder>, OrderValidator>();
```

The adapter executes actual FluentValidation rules, including asynchronous rules,
then maps their CLR member paths using Shalimar's fixed input serializer metadata.
It retains the failure code and message. JSON names, included fields, inherited
members, nested objects and indexed arrays/collections follow their wire names;
`~` and `/` are escaped in JSON Pointer segments. Object-level failures retain
the empty root path. Cancellation reaches asynchronous validation and mapping.
Rule chains stop at their first failure while other fields continue validating.

`WithName` changes a displayed label without changing its field binding.
`OverridePropertyName` must still identify an unambiguous serialized CLR member
path. Unresolvable overrides and dictionary enumeration indexes fail explicitly;
the adapter does not invent dictionary keys or silently drop those failures.
Mapping follows each submitted instance through its declared serializer contract.
Registered polymorphic subtypes supply their effective member names. If a hidden
or renamed override exposes multiple serialized properties for the same CLR
member name, mapping fails explicitly because the validation path cannot
distinguish them; use unambiguous DTO members instead. Tagged
root and nested enumerable subtypes include the serializer's `$values` envelope
in indexed pointers (for example `/items/$values/0`); plain collections and
registered subtypes without a discriminator retain ordinary array paths.
Dictionary properties remain objects, and dictionary enumeration indexes still
fail explicitly rather than being treated as array indexes. Unregistered subtype
fallback policies remain outside the compiler/adapter's supported surface.

Member values are read once per mapping pass and non-indexable collections are
advanced only as far as requested indexes, with caching across failures,
cancellation checks, and enumerator disposal. Validators and DTO getters should
not mutate the submitted graph during validation/mapping. Root collection aliases
are obtained from actual FluentValidation identity-rule metadata; arbitrary
property-name overrides are not treated as inferred root aliases. This adapter does not translate arbitrary rules to JavaScript,
generate Zod schemas or supply generated form defaults.

## Browser form behavior

Keep the mutation outcome's `errors` array intact. Each entry contains `path`,
`code` and `message`; joining messages into one string loses field identity.
The template demonstrates nested field bindings checked against its generated
input contract. The CRM's shared field primitive checks field names against
generated entity types, while each feature owns its actual form.

Forms render errors below the relevant controls, associate descriptions with the
fields, set `aria-invalid`, and focus the first invalid field after a failed
submission. A summary retains root and unmapped errors. Editing clears only that
field's errors and does not move focus; a subsequent submission validates again.
Native browser popup blocking is disabled so it cannot intercept this flow.
Numeric drafts remain text until they can be represented as JSON numbers; empty
input does not silently become zero. Business ranges, precision and other rules
continue to come from the server validator.

## Application layout migration

The generator uses `Shared/root.tsx`; Vite and the runtime use
`Shared/main.tsx`. There is no legacy `Client` fallback. Move feature screens,
forms and domain files into `Features/<Feature>/`, update imports and Vite input,
and rebuild the generated routes and production assets together. Shared editor
composition, generic form controls, transport and demo persistence can remain
under `Shared`; an application-wide `Shared/views` or `Shared/forms.tsx` is not
an acceptable substitute for feature ownership.

Fresh template layout and manifest checks run in the canonical integration
pipeline. Repository and CRM builds run `scripts/verify-architecture.sh`.
