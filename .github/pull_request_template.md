<!--
Write in English. No personal data, tokens or secrets.
Found a possible security problem? Do not write about it here. Follow SECURITY.md.
-->

## What and why

<!-- What changes, and who notices it? One purpose per pull request. -->

Fixes #<!-- number. Write "Part of #" instead if more pull requests are needed to finish the issue. -->

## Evidence

<!--
One row for each acceptance criterion in the issue, with its number.
If the issue has no criteria, write one row for each thing that should work.
Result is one of: pass, not met, needs a person.
-->

| Criterion | Test or other evidence | Result |
|---|---|---|
| AC1 |  |  |

## Checks

<!--
Tick only what you have done and seen pass. After each of the others, write one of:
"does not apply", only if the change does not need it, or "not run" or "failed", and why.
-->

- [ ] `pwsh ./build/verify.ps1` passes on the last commit
- [ ] The user documentation in `docs/articles/` is updated
- [ ] High risk and changes in `src/`: the approved design is in `docs/decisions/`

## Not verified

<!-- What a person still has to check, and how. For example opening the BankID app on a phone. Write "Nothing" if there is nothing. -->

## Noticed on the way

<!-- Other problems you saw but did not fix here. Remove this heading if there are none. -->
