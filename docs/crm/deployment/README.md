# Public Fly.io deployment

This records the earlier workbench release. See the
[current architecture and validation repair](../repair/README.md) for the latest
deployed image and public checks.

The CRM is deployed at **https://shalimar-crm-marafiq.fly.dev/**. This record supersedes the earlier reviews' pending Fly.io status.

## Deployed artifact

- Application source: `c6bab3d4585a4a26983d589e17d46fb84c1ed745`, containing the merged workbench and the Fly path correction. Subsequent changes in this PR are documentation/evidence only.
- Registry image: `registry.fly.io/shalimar-crm-marafiq@sha256:66287abb9e4d57934350027befbb849366dc9ae9a1cb72308a1c8772c52ea122`.
- Local image ID: `sha256:903d2c307ad95cd206b080b7373207d04271f5572d95b73cf3c41709a91af06f`; non-root UID 1654; exposed port 8080.
- One shared-CPU, 512 MB machine in `iad`; HTTPS enforced, `/health` passing. Automatic stop/start is enabled with zero minimum running machines. An idle app can have a cold start.
- Fictional seed data and browser-local edits; no database, shared persistence, or outbound messages.

## Verification

The complete Docker build passed .NET publish, frozen-lockfile installs, Vite and strict TypeScript. The resulting image was pushed and deployed by immutable registry digest. See [build](docker-build.log), [push](docker-push.log), and [Fly rollout](fly-deploy-image.log).

**19 public Chromium browser tests passed in one run**, covering direct routes/history/404 recovery, full entity CRUD and relationships, isolation, grid sorting/selection/CSV, pointer and keyboard drag, failed saves, stale cross-tab writes, exact report math and the Independent-contact regression. These tests ran against the public Fly URL and asserted no unhandled browser errors. See [raw browser output](browser-public.log) and [run summary](browser-last-run.json). The existing sample tests were invoked with `CRM_BASE_URL=https://shalimar-crm-marafiq.fly.dev`, selecting navigation, CRUD and workbench specs and excluding the visual-artifact case. This is a deployment replay of selected tests, not a fresh run of every framework suite.

The [independent delivery review](delivery-review.md) passed all seven HTML routes, seven JSON routes, five hashed assets, health and 404 behavior with normal TLS verification. [Sanitized metadata](public-delivery.json) includes the public asset hashes. The [probe](check-public-delivery.py) was copied with only its output and temporary-directory locations made relative to this directory.

## Build transport and configuration correction

The first Fly attempt looked for a doubled `samples/Shalimar.Crm` Dockerfile path. Fly resolves the configured Dockerfile relative to `fly.toml`; `dockerfile = "Dockerfile"` fixes that path, and the documented deployment command explicitly selects the repository root as context.

Remote building was blocked by this Cloud environment's proxy transport: Depot failed its TLS handshake and the standard remote builder's h2c upgrade returned 403. The successful deployment used a local image build instead. A session-only copy of the existing Dockerfile mounted the environment CA bundle as a BuildKit secret for dependency restore/install; it did not disable TLS or embed that bundle in image layers. The repository Dockerfile remains unchanged. The temporary remote-builder app and its resources were removed after successful delivery.

The Reports chunk remains approximately 515.6 KB minified; lazy loading keeps it off Overview but does not eliminate its route cost. These checks establish observed delivery and workflow correctness, not load capacity, uninterrupted uptime or a multi-user persistence model.
