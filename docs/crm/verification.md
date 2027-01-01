# CRM release verification

The showcase uses C# domain types and generated client contracts, with actual
FluentValidation expressions for business rules. It is a fictional, browser-local
demo: the server validates and normalizes records without storing them or sending
messages. This is not a production CRM persistence or account system.

![CRM dashboard](screenshots/desktop-dashboard.png)

## Reproducible checks

| Check | Evidence |
| --- | --- |
| Canonical framework verification: 449 .NET tests, 86 TypeScript tests, 23 framework browser tests passed | [Full log](evidence/framework-verify.log) |
| Release .NET build, Vite build, strict TypeScript check and publish passed | [Build log](evidence/production-build.log) |
| Independent C# types, serializer/compiler parity and FluentValidation review passed | [Review and additional probes](reviews/types-and-api.md) |
| Browser workflows, concurrency, responsive layouts and final keyboard checks | [Workflow review](reviews/workflows.md) and [final targeted run](evidence/browser-targeted.log) |
| Container build and independent delivery checks | [Build log](evidence/container-build.log) and [delivery review](reviews/delivery.md) |

The browser suite was verified across a broad run and targeted reruns after fixes;
the review records preserve the initial failures and the exact tested bundles.
Do not interpret the combined evidence as one uninterrupted green run. The final
six-case run verifies both dialog focus fixes, all seven routes at 320/390 pixels,
desktop navigation visibility, global search, and production asset loading.

The local Docker build used a temporary Dockerfile that mounted the environment's
certificate bundle as a BuildKit secret for package restore. TLS verification
remained enabled; the certificate was not copied into the image or repository.
The committed Dockerfile uses the normal base-image trust configuration.

## Deployment status and limits

Fly.io deployment is prepared but requires authenticated account access. Local
preview and container checks do not establish a public deployment. Follow the
[sample instructions](../../samples/Shalimar.Crm/README.md) to deploy one machine;
multiple instances require a shared ASP.NET Data Protection key ring.

The reviews are scoped evidence, not claims of perfection, exhaustive browser
coverage, load-tested performance, Native AOT support, or a full accessibility
audit. Guid, DateOnly and Uri retain their JSON string representation in generated
TypeScript; closed enum fields retain finite literal unions. Server validation
remains authoritative for scalar formats and business constraints.
