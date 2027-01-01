#!/usr/bin/env bash
set -euo pipefail
architecture_root="${1:-$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)}"
failed=0
for application in src/Shalimar.Templates/templates/shalimar samples/Shalimar.Crm; do
  application_root="$architecture_root/$application"
  if [[ ! -d "$application_root" ]]; then
    echo "Missing application: $application" >&2
    failed=1
    continue
  fi
  while IFS= read -r forbidden; do
    echo "Architecture violation: $forbidden" >&2
    failed=1
  done < <(find "$application_root" -type d \( -name node_modules -o -name bin -o -name obj -o -name Generated -o -name wwwroot -o -name test-results -o -name playwright-report \) -prune -o -type d -name Client -print)
  for forbidden in Shared/views Shared/forms.tsx; do
    if [[ -e "$application_root/$forbidden" ]]; then
      echo "Feature UI must not be centralized in $application/$forbidden" >&2
      failed=1
    fi
  done
done
if [[ "$failed" -ne 0 ]]; then exit 1; fi
echo 'Feature architecture check passed: no Client application or centralized Shared views/forms.'
