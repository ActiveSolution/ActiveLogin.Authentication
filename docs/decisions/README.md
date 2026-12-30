# Decision records

A decision record explains an important choice about the library: what we decided, why, and what we chose not to do. Read the ones that concern your change, so that you do not undo a decision without knowing the reason.

| Record | Status |
|---|---|
| [0001 Every build checks the public API](0001-every-build-checks-the-public-api.md) | Accepted |
| [0002 Automated tests use simulated BankID only](0002-automated-tests-use-simulated-bankid.md) | Accepted |

## When to write one

- A high-risk change touches something in `src/`. The record is then the design that a maintainer approved on the issue.
- The choice is hard to reverse, or people will ask why.
- You want to change or replace an earlier decision.

Small and temporary choices do not need a record. Decisions about how we work, such as gates, workflows and agent instructions, do not belong here, also when the risk is high. They are kept in the log of the [implementation plan](../agentic-delivery/implementation-plan.md#10-decision-log).

## How

Copy [template.md](template.md) to `NNNN-short-title.md`, with the next free number, and add a row to the table above. Agents may write records but never approve them.

**For a high-risk change in `src/`,** the design is approved first and the record comes with the code:

1. The `Design` workflow proposes the design in a comment on the issue. It starts when a maintainer approves the requirement, or writes `/design` on the issue.
2. A maintainer approves it with the label `gate/design-approved`.
3. The pull request that builds the change adds the record. Copy the approved comment unchanged, from the heading *Background* to the end of the table under *Tests*, and link to the issue. If there are several pull requests, the first one adds it. If the issue is split, link to the parent issue, which has the approved design.

If the design has to change during the build, a maintainer takes away `gate/design-approved`, and the new version is approved on the issue first. If the record is already on `main`, write a new one that replaces it.

**For a decision that comes with no code,** open a pull request with only the record and its row. A maintainer decides by merging it.

The status is `Accepted` from the start, since a record only counts when it is on `main`.

Do not rewrite an accepted record when the decision changes. Write a new one, and set the old one's status to `Replaced by NNNN`. Correcting mistakes and updating the status is fine.
