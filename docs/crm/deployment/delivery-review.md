# Independent deployment delivery review

**Verdict: PASS for the two-file configuration correction and observed public HTTPS delivery.**

Reviewed the two-file change on `fix/crm-fly-deployment-path`, based on `cbbc637`. No production edits, builds, deployment commands, or account operations were performed by this reviewer.

The failed deployment log records an attempted Dockerfile path with `samples/Shalimar.Crm` repeated twice. Setting `build.dockerfile = "Dockerfile"` correctly locates the Dockerfile beside the selected `fly.toml`. The README now specifies `fly deploy . --config samples/Shalimar.Crm/fly.toml --ha=false` from the repository root. The explicit root context is necessary: the Dockerfile copies the repository, publishes a project with sibling framework references, installs root tooling, and then builds the sample client. Using the sample directory as context would omit those dependencies.

The two edits are narrow and agree with each other. `git diff --check` passed. Static review confirms the image combines published .NET output with the Vite distribution, uses the runtime image's non-root user, and listens on the same port configured in Fly. The `/health` route matches the service check. The public-demo storage model does not require a database or persistent volume. Single-machine and restart/antiforgery limitations remain documented.

The corrected retry passed Fly configuration validation but failed while establishing trusted TLS to the remote builder. A later remote-builder transport attempt also failed. Root subsequently built the container with environment-specific certificate trust supplied through a build secret, pushed the image, and deployed that image successfully. I inspected the completion portions of `docker-build.log` and `fly-deploy-image.log`. The successful image deployment does not establish that the earlier `fly deploy .` remote build completed; the path correction is supported by the observed original doubled-path error and subsequent progress beyond path resolution.

## Independent public checks

Read-only checks against **https://shalimar-crm-marafiq.fly.dev** passed using curl's default certificate verification, HTTPS-only requests/redirects, and no insecure TLS options. The probe made no mutations, authenticated account operations, or deployment changes.

- `/health`: HTTP 200 with `{ "status": "ok", "demo": true }`.
- `/`, `/contacts`, `/companies`, `/pipeline`, `/tasks`, `/reports`, `/settings`: all seven HTML routes returned HTTP 200 with their expected bootstrap component and URL, protocol 1, demo context, and one consistent asset version.
- All seven routes also returned HTTP 200 with the page JSON media type under the page-protocol Accept/version headers. Component, URL, protocol and asset version matched. `Vary` includes Accept and X-Shalimar-Version.
- The hashed main JS, stylesheet, and Contacts/Pipeline/Reports feature JS assets all returned HTTP 200 with the expected JavaScript/CSS content types. File sizes and SHA-256 digests were recorded.
- An unknown route returned HTTP 404 and the expected “Page not found” page.

[Sanitized public evidence](public-delivery.json) records timestamps, statuses, component names, public asset-version/digests, sizes, and relevant delivery headers. [Probe source](check-public-delivery.py) makes the checks reproducible. It does not retain raw page bodies, cookies, nonces, credentials, or tokens; the temporary HTML used during inspection was removed.

These are delivery and protocol checks, not a load/uptime guarantee or a browser mutation replay. Root's separate public browser regression is outside this independent verdict. Cold-start timing and persistent key behavior across machine replacement were not measured. The Reports chunk remains above the documented 500 KB warning threshold; successful delivery does not erase that route's payload cost.

Reviewed SHA-256 identities:

- `samples/Shalimar.Crm/fly.toml`: `9c893401a929c4d26b2199e5b91e8282d8eeec5280a1c64cd36a93de90894d9e`
- `samples/Shalimar.Crm/README.md`: `3ad90d4fdca6a55082fcc7945d3177b1110513ae161cbc21b22c8af4ef7d5781`
- `samples/Shalimar.Crm/Dockerfile`: `8e1b7a4aec529eac92302509e123848fef45dc4819b2578619f040cf492f27b3`
- `.dockerignore`: `4253a63f54a44c5c237ccab3511e20678ac01331715b814f9412da99a602d59c`
