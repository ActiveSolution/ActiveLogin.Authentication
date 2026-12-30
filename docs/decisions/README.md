# Decision records

A decision record explains an important choice about the library: what we decided, why, and what we chose not to do. Read the ones that concern your change, so that you do not undo a decision without knowing the reason.

| Record | Status |
|---|---|
| [0001 Every build checks the public API](0001-every-build-checks-the-public-api.md) | Accepted |
| [0002 Automated tests use simulated BankID only](0002-automated-tests-use-simulated-bankid.md) | Accepted |
| [0003 Add BankIdStepUp setting (mrtd, or mrtd or face) for login, signing and payment](0003-add-bankidstepup-setting-mrtd-or-mrtd-or-face-for-login.md) | Accepted |

## When to write one

- A high-risk change touches something in `src/`. The record is then the design, and merging it is the approval.
- The choice is hard to reverse, or people will ask why.
- You want to change or replace an earlier decision.

Small and temporary choices do not need a record. Decisions about how we work, such as gates, workflows and agent instructions, do not belong here. Their design is approved in a comment on the issue, also when the risk is high, and the decision is kept in the log of the [implementation plan](../agentic-delivery/implementation-plan.md#10-decision-log).

## How

1. Copy [template.md](template.md) to `NNNN-short-title.md`, with the next free number.
2. Open a pull request with the record and its row in the table above, and nothing else.
3. A maintainer decides by merging it. Agents may write records but never approve them.

For a high-risk issue, the `Design` workflow writes the record and puts it on a branch. It starts when a maintainer approves the requirement, or writes `/design` on the issue. A person then opens the pull request.

The status is `Accepted` from the start, since a record only counts when it is on `main`.

Do not rewrite an accepted record when the decision changes. Write a new one, and set the old one's status to `Replaced by NNNN`. Correcting mistakes and updating the status is fine.
