# Independent delivery evidence

Current accepted source: ac482e475b320d08a6298824f607760334085601. Current accepted image: `sha256:add2cb5bd59a4ebe58c352e54f4ca4e0d6ee4a3926480aa74c88c5bec431fc7f`.

- `container-storage-final.json`: **current** image identity, non-root user, 19 GET checks, three typed mutation outcomes and unchanged server seed.
- `inspect-container-storage.py`: rerun from repository root while `shalimar-crm-final` listens on 127.0.0.1:3002. Requires Python3 and Docker. Demo POSTs only validate/normalize; credentials are never logged.
- `clean-publish-storage-assets.json`: corrected published JavaScript/CSS served on 3000, matching latest passing browser-run hashes.
- `original-race.cjs` / `original-race.json`: historical lost-update reproduction; maintained coverage is `samples/Shalimar.Crm/tests/concurrency.spec.ts`.
- `concurrency-result.json` / `concurrency-source-hashes.txt`: three-test passing status and reviewed identities, coordinated with the browser reviewer.
- `container-baseline.json`, `container-final.json`, `inspect-container.py`, `clean-publish-assets.json`: **prior** image/publication evidence, preserved without overwriting history.

Preference RED/GREEN logs are one directory above: `browser-preferences-red.log` and `browser-preferences-green.log`. Corrected build logs: `production-build-storage.log` and `container-build-storage.log`.

Public Fly deployment is not evidenced; authenticated access remains unavailable. See `docs/crm/reviews/delivery.md` for the scoped PASS and external blocker.
