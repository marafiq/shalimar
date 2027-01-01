# Independent delivery evidence

- `original-race.cjs` / `original-race.json`: historical fresh-browser red reproduction. Script retains its original local dependency path; portable maintained coverage is `samples/Shalimar.Crm/tests/concurrency.spec.ts`.
- `concurrency-result.json` / `concurrency-source-hashes.txt`: corrected three-test passing status and reviewed source identities, coordinated with browser reviewer.
- `container-baseline.json`: earlier image checks, superseded by final verification.
- `container-final.json`: final image identity, non-root user, 19 GET checks, three typed mutation outcomes and unchanged server seed.
- `inspect-container.py`: rerun from repository root while `shalimar-crm-final` listens on 127.0.0.1:3002. Requires Python3 and Docker. Demo POSTs only validate/normalize; credentials are never logged.
- `clean-publish-assets.json`: published manifest and linked assets served on 3000.

Fly deployment is not evidenced; authenticated access remains unavailable. See `docs/crm/reviews/delivery.md` for the scoped verdict.
