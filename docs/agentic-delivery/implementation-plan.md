# Agentic delivery for ActiveLogin: design and implementation plan

| | |
|---|---|
| Status | Decisions made 2026-12-29. Phase 1 is in progress; done items are ticked in section 11. |
| Last updated | 2026-12-30 |
| Applies to | `ActiveSolution/ActiveLogin.Authentication` (fork). To be proposed for `ActiveLogin/ActiveLogin.Authentication` (upstream) after the pilot |
| Source of the method | Evidi Agentic Delivery |

This document explains how each part of the Evidi agentic delivery process can be implemented in this repository, what we recommend, and why. It is meant to be used as the brief when we implement.

**How to read it.** Section 1 is the summary. Section 2 is what we found in the repo. Sections 3 to 9 describe the design. Section 10 is the decision log, section 11 the work plan, and section 12 what is still open.

**Decision status.** D-01 to D-22 in section 10 were made by the project owner on 2026-12-29. D-23 is the project owner's suggestion from the same day; the details are our recommendation and wait for Q8 and Q9. D-24 and D-25 were decided by the project owner the same day; how D-25 is set up is our recommendation. Later decisions have their own date in the log. Numbers marked *proposed* (thresholds, sampling, caps) are starting points to be tuned. Facts marked *(verify)* could not be confirmed in documentation and have a spike in section 11.

---

## 1. Summary

**Goal.** Agents do most of the work. People decide on requirements, priorities, risk and approvals. The repository is a public showcase of that process.

**The design in seven points**

1. **GitHub holds all state.** Issues, labels, pull requests, rulesets, environments and files in the repo. No separate portal or database.
2. **Four gates on every change:** Ready, Design, Pull request, Release. Risk decides how a gate is carried out, not whether it exists.
3. **Three kinds of worker, each used for what it is good at:**
   - *GitHub Agentic Workflows* (gh-aw) for event-driven work: intake, design proposals, acceptance review, context upkeep, reports.
   - *Copilot cloud agent* for writing code.
   - *Ordinary GitHub Actions and rulesets* for enforcement.
4. **Agents advise, deterministic rules enforce.** An agent's opinion never unlocks a merge by itself. A ruleset, a required check or an environment does.
5. **One knowledge base** in the repo for people and agents. `AGENTS.md` is the map; the content lives in `docs/`.
6. **Agents prove their work** with one command that covers build, tests, public API compatibility and a real browser login against the simulated BankID service.
7. **Autonomy is earned per change type** and lives in a reviewed policy file. Everything starts at level 1 except the published user documentation, where Copilot may approve pull requests from the start (level 3). Release to nuget.org always keeps a person.

**What needs custom code.** Little: one policy check for pull requests, one gate guard for issues, one step that saves requirements, one verification script and one metrics script. Everything else is GitHub configuration or Markdown.

**Start with intake and verification, not with faster coding.** Upstream data (section 2.2) shows that work waits before a pull request exists, not during review.

```mermaid
flowchart LR
    R[Request<br/>issue form or chat] --> I[Intake agent<br/>asks, writes criteria]
    I --> G1{{Gate 1<br/>Ready}}
    G1 --> D[Design agent<br/>proposes approach]
    D --> G2{{Gate 2<br/>Design}}
    G2 --> B[Copilot cloud agent<br/>code, tests, docs]
    B --> V[Checks and<br/>review agents]
    V -->|fails| B
    V --> G3{{Gate 3<br/>Pull request}}
    G3 --> P[Preview package]
    P --> G4{{Gate 4<br/>Release}}
    G4 --> N[nuget.org]
    N --> S[Demo site<br/>our production]
    S --> L[Operate and learn]
    L -->|new issues| R
    K[(Quality context<br/>in the repo)] -.-> I & D & B & V
    L -.->|corrections become rules| K
```

---

## 2. Where we start

### 2.1 What the first experiments taught us

The repo already had two gh-aw workflows (`issue-triage`, `issue-agent-assignment`). They took issue #11, facial recognition step-up, to draft PR #14. This is the most useful evidence we have.

| What happened | What it tells us | Addressed by |
|---|---|---|
| Issue #11 had no acceptance criteria. Triage still called it suitable for an agent. | Readiness must be a gate, not an opinion. | D-07, D-08 |
| Triage said Api, Core, AspNetCore and docs were affected. The PR changed one file in Api plus one test. | Nothing checked the result against the intent. | D-15 |
| Two rules quoted in the issue (`face` cannot be the only option; `stepUp` cannot be combined with `mrtd`) were documented in comments but not enforced in code. | Criteria need to be individually testable. | D-08, D-15 |
| The PR added an optional constructor parameter. That is a **binary breaking change**, and nobody was told. | API compatibility must be checked by a tool. | D-13 |
| CI on the PR waited for a manual "approve and run". | The agent never saw the CI result. | D-14 |
| The PR was opened in the name of the person who owns the token. | That person's approval does not count on the PR. | D-12 |

For comparison, upstream issue `ActiveLogin/ActiveLogin.Authentication#576` describes the same feature with 15 acceptance criteria. That is the quality level intake should produce.

We tested the breaking-change finding: running .NET's built-in package validation against version 13.0.0 passes on the current code and fails on PR #14 with error `CP0002` (the old constructor is gone).

### 2.2 Baseline

Measured on 2026-12-29.

| Measure | Value | Comment |
|---|---|---|
| Upstream: issue opened to closed | median **48 days** (last 60 closed issues) | Includes issues closed without a code change |
| Upstream: PR opened to merged | median **2.1 hours** (59 PRs by people, Jan 2025 to Dec 2026) | Review is not the bottleneck today |
| Release build, local | about 10 s | Fast enough for an agent's inner loop |
| All 331 tests, local, projects in parallel | about 13 s, all pass | Same |
| Line coverage by each project's own tests | Api 79 %, UAParser 88 %, AspNetCore 63 %, Core 32 %, AzureKeyVault 31 % | Core is also exercised by the AspNetCore tests (49 %) |
| Projects with no test project | AzureMonitor, QRCoder | |
| Cost of one triage run | about 17 AI credits, roughly USD 0.17 | One observation |
| Cost of one intake run | 4 to 7 AI credits, roughly USD 0.04 to 0.07, including the safety check. With Claude Sonnet (D-32), about 24 with medium effort and 34 with high effort, roughly USD 0.24 and 0.34 | Four runs on issue #30 with Claude Haiku, and one each on issues #34 and #36 with Claude Sonnet |

### 2.3 Strengths to build on

- **BankID can be simulated.** We ran the MVC sample with `UseSimulatedEnvironment` and completed a QR login in a browser, without a certificate or phone. Agents can therefore verify real user flows.
- Build and tests are fast and run with standard `dotnet` commands.
- Warnings are errors, nullable is on, and CI covers Windows, macOS and Linux (macOS is turned off for now, D-26).
- An organization ruleset already requests Copilot code review on PRs to `main`.

### 2.4 Gaps to close

As found on 2026-12-29, before any changes. Section 11 shows what has been closed since.

- `main` has no branch protection beyond the Copilot review request.
- GitHub Actions is allowed to approve pull requests in the repo settings.
- Secret scanning and push protection are off.
- There is no `AGENTS.md`, no decision records and no written coding or security guidelines.
- `README.md` says .NET 8, while the projects target .NET 10. This is exactly the drift that misleads agents.
- `copilot-setup-steps.yml` installs gh-aw but not the .NET SDK version from `global.json`. The dev container is still on .NET 6.
- The `Release` workflow is disabled in the fork. Its file pattern `?.*` seems to match only one-digit major versions, which should be checked before Phase 4. How releases are published today needs to be confirmed (Q4).
- CodeQL covers C# but not the TypeScript client.

---

## 3. Which GitHub feature does what

| Need | We use | Why this one |
|---|---|---|
| Structured requests | Issue forms, issue types | Built in; the form can set type and labels |
| Reacting to events with an agent | GitHub Agentic Workflows | Generally available since October 2026. The agent has read access only; writes go through declared "safe outputs" in a separate job, after a threat scan |
| Writing code | Copilot cloud agent | Own environment and branch, cannot approve or merge, runs CodeQL, secret and dependency checks itself |
| First review | Copilot code review | Already enabled for the organization |
| Stopping a merge | Rulesets with required checks and required reviewers | Cannot be talked around by an agent |
| Path-based ownership | "Required reviewer" ruleset rule | Requires a named team for given file patterns |
| Stopping a release | Environment with required reviewers | Named approver, logged, can block self-approval |
| Release integrity | nuget.org trusted publishing, immutable releases | No long-lived API key; tag and files cannot change |
| Planning view | GitHub Projects | One [public board](https://github.com/orgs/ActiveSolution/projects/23) over the same issues, with a tab for each decision that waits for a person (D-36) |
| Code health | GitHub Code Quality | Built in; finds new quality problems in C# and TypeScript with fixed rules, and a ruleset can block on them |

### Event-driven agents: the three options

| | gh-aw | Copilot cloud agent | Own script calling a model |
|---|---|---|---|
| Good at | Read, judge, comment, label, propose | Multi-file changes with build and test | Anything |
| Write access | Only declared outputs | One branch, one draft PR | Whatever we build |
| Cost cap | Per run and per day | Budget in Copilot settings | Build ourselves |
| Our use | Intake, design, acceptance review, upkeep | Build stage | Avoid |

---

## 4. The quality context

The context has five layers. Each gets one home, used by people and agents alike.

| Layer | Location | Content for ActiveLogin |
|---|---|---|
| Domain knowledge | `docs/context/domain/` | BankID concepts and glossary, order lifecycle, hint codes, API rules, links to official BankID pages |
| Architecture | `docs/context/architecture.md`, `docs/decisions/` | Package boundaries, extension points, flows (from `bankid-architechture.md`), decision records |
| Engineering guidelines | `docs/context/engineering.md` | Coding standards, test strategy, definition of done, golden examples as links to real code |
| Guardrails | `docs/context/guardrails.md` | What must never happen (below) |
| Agent setup | `AGENTS.md`, `.github/agents/`, `.github/skills/`, `.github/instructions/` | How agents find and use the rest |

**`AGENTS.md` is a map, not a manual.** Aim for under 150 lines: what the repo is, the verify command, the absolute rules and where to read more. Copilot cloud agent and Copilot code review both read it. `CLAUDE.md` contains only an import of `AGENTS.md`, so there is one source.

**First guardrails to write down**

- No new logging of personal identity numbers, tokens or certificates. (The first version of this rule also said order references. The code logs those on purpose, so `guardrails.md` describes what is logged today instead.)
- No breaking change to a public API without the breaking-change process and an entry in `BREAKINGCHANGES.md`.
- No new third-party dependency without human approval.
- No weakening of certificate validation, TLS, state protection or cookies.
- Changes to app launch or device detection need a check on real devices, which agents cannot do.

**How it stays up to date**

| When | How | Type |
|---|---|---|
| In every PR | Definition of done includes affected docs. The acceptance reviewer checks it. | Agent |
| In every PR | Link check, and a check that documented .NET versions match the projects | Deterministic |
| Weekly | A *context gardener* reads merged PRs and human review comments. When a correction would apply again, it opens a PR with a rule. | Agent, human approves |
| Weekly | A *BankID watch* compares official BankID API changes with our domain docs and opens an issue | Agent |

Every new rule goes through a PR. Agents propose rules and people accept them. If a rule can be a test, analyzer or linter setting, it should be that instead of text.

> **Security note.** Copilot code review reads instructions from the PR's own branch. A PR could therefore change the rules it is reviewed against. All context, agent and workflow files are high risk for that reason (section 5).

---

## 5. Risk and complexity

These are two different questions, so they are two different labels.

- **Risk** = how bad is it if this is wrong? It controls the **gates**.
- **Complexity** = how hard is it to do? It controls **how the work is done**: whether to split it, which model to use, and whether an agent should do it at all.

### 5.1 Risk levels

| Label | Meaning | Examples here |
|---|---|---|
| `risk/low` | Cannot affect applications using the packages | Docs, tests, samples |
| `risk/medium` | Affects behaviour, but not security or compatibility | New optional setting, UI text, Azure Monitor events |
| `risk/high` | Security, identity, compatibility or the process itself | Certificates, TLS, cookies, state, data protection, app launch, public API breaks, dependencies, workflows, policy, context |

Prototypes live on branches that are never merged.

### 5.2 How risk is set

1. **Floor from file paths.** A path list in the policy file gives the lowest allowed level. This is deterministic.
2. **Agent assessment.** Intake proposes a level with reasons. It can raise the level above the floor, never lower it.
3. **Recalculated on the PR** from the files actually changed. If the level went up, the stricter rules apply and earlier gates may have to be repeated.
4. **People can raise it at any time.** Lowering it needs a maintainer, with a reason in a comment.

Most of `src/` in a login library is sensitive. We should expect many high-risk changes and be open about it: full agent approval will only suit a small share of the work here.

### 5.3 What risk changes

| | Low | Medium | High |
|---|---|---|---|
| **1 Ready** | Maintainer confirms need and approach in one step | Maintainer confirms | Maintainer confirms; security considerations written down |
| **2 Design** | Covered by gate 1 (short approach note) | Maintainer approves a design comment on the issue | As for medium risk. For changes in `src/`, the build PR also adds the design as a decision record (6.2) |
| **3 Pull request** | 1 approval; reviewer looks at test evidence. For `docs/articles/**` only, the approval may be Copilot's (section 8) | 1 approval; reviewer looks at evidence and the main code | 2 approvals, one from the maintainer team; full code review; device check if relevant |
| **4 Release** | Person | Person | Person, with a security note in the release |

| Complexity | What happens |
|---|---|
| `complexity/low` | Agent builds |
| `complexity/medium` | Agent builds; design states the steps |
| `complexity/high` | Must be split into sub-issues that are low or medium, or be led by a person |

---

## 6. The process, stage by stage

### 6.1 Intake and Gate 1: Ready

**Two ways in, one skill.** Both use the same `requirements-interview` skill, so quality does not depend on the channel.

- *Asynchronous:* the stakeholder fills in an issue form. A maintainer writes `/intake` on the issue, and the intake agent writes the requirement or asks questions as a comment. When they are answered, the maintainer writes `/intake` again. Works for the public, but only a maintainer can start it, which decides what gets worked on and keeps outsiders from spending our credits (D-30).
- *Interactive:* an `intake` custom agent in Copilot interviews the stakeholder and creates the issue. Best for our own people.

**Rules for the agent.** It assumes what it reasonably can and lists each choice under *To confirm*, where a maintainer can reject it at Gate 1 (D-31). It asks only when a wrong guess would change most of the requirement: at most three questions per round and two rounds, then it hands over to a maintainer. It checks facts about BankID in BankID's API file and searches for duplicates.

**Result.** The agent rewrites the issue into this structure and keeps the original request at the bottom:

```markdown
## Need            who, what problem, why it matters
## To confirm      choices the agent made and facts it could not check
## Acceptance criteria
- [ ] AC1  When ... then ...
- [ ] AC2  ...
## Out of scope
## Assessment      risk, complexity, and the reasons
```

**Definition of ready:** the need and value are clear, every criterion can be tested and has an ID, scope limits are stated, risk and complexity are set, and there are no open questions. Three to eight criteria are normal. What applies to every change, such as the public API and logging, stays in the guardrails.

**Gate.** The agent sets `gate/ready-proposed`. A maintainer sets `gate/ready-approved`. A small workflow (*gate guard*) checks that the person is allowed to do so and otherwise removes the label. If the issue text is edited after approval, the approval is removed. Without this, an outside author could change the requirement after it was approved.

**An approval is for one version, not for a label.** The label only shows the state. When a gate is approved, the gate guard writes a comment that records who approved it and a fingerprint (hash) of the exact text. This applies to both gates:

| Gate | What is fingerprinted | The approval is removed when |
|---|---|---|
| 1 Ready | The issue text, including the short approach note for low risk | The issue text changes |
| 2 Design, medium and high risk | The design comment | That comment is edited or deleted, or another comment replaces it |

Losing Gate 1 also removes Gate 2, because the design was made for the old requirement. Only comments written by the gate guard itself count as records.

**The gate guard comes in Phase 5** (moved from Phase 2 on 2026-12-30 by the project owner). While one person approves everything, it would mostly check that person's own approvals. Until it exists:

- the labels are the only record of an approval. GitHub lets people with triage access or more set them, and the issue shows who did,
- nothing removes an approval when the text changes or an approved design is deleted or replaced. Before work starts and before merging, the maintainer checks the edit history of the issue and of the approved design comment, confirms that the design has not been deleted or replaced, and removes the relevant approval label if the approved text has changed or the design has been deleted or replaced,
- if a requirement loses its approval, the maintainer also takes away the approval of the design.

The gate guard is built earlier if a second person starts to approve, or if the move to upstream comes first.

### 6.2 Design and Gate 2

A design agent starts when a maintainer sets `gate/ready-approved`, or writes `/design` on the issue to get a new version (D-33). It reads the context and proposes one approach: affected packages, public API changes shown as signatures, alternatives, steps to build it in, a test plan with each criterion mapped to a test, and documentation impact. It checks the proposal against the guardrails and existing decision records. If the requirement cannot be met as it is written, it hands over to a person instead.

The agent only writes the text. Our own job saves it, and first checks that the requirement is still approved and unchanged, that every heading is there, and that every criterion has a test. It can set `gate/design-proposed`, but never `gate/design-approved`.

Low risk skips this, since the approach note was approved at Gate 1. Medium and high risk work the same way: the design is a comment on the issue, and a maintainer approves it with `gate/design-approved`, which applies to that version of the comment only (6.1). Everything about the decision is then in one place.

High risk keeps all its rules at Gate 3, and also leaves a lasting record. Where depends on what the change touches (D-34):

- **Something in `src/`, which is what users of the packages receive:** the PR that builds the change also adds the approved design to `docs/decisions/`, unchanged. If the change is built in several PRs, the first one adds it. If the issue is split, the sub-issues share the design and the record of the parent issue. If the design turns out to be wrong during the build, it goes back to Gate 2 and is not corrected in the record only. If the record is already on `main`, the new version gets a new record that replaces it.
- **Nothing in `src/`,** such as workflows, policy, agent instructions and build scripts: no decision record. A lasting decision is added to the decision log (section 10, later `docs/process.md`) in the PR that makes the change.

The line is drawn by path so that a script can check it (6.4). A change that touches both needs the decision record. Until the gate guard and its fingerprints exist, the reviewers at Gate 3 compare the record with the approved comment.

### 6.3 Build

When Gate 2 passes, the workflow [`implement.yml`](../../.github/workflows/implement.yml) starts Copilot cloud agent (D-38). For low risk, it starts after Gate 1. The workflow has no AI. It checks that a maintainer set the label, that the gates and the risk level are in place, that the approved design is still the newest and has not changed since, that no open PR already builds the issue or a part of it, and that no earlier agent task for the issue is still active or has an open PR. Otherwise it writes the reason on the issue. It does not start work on a sub-issue whose design is on the parent issue. A maintainer starts that by hand for now. The agent works on its own branch and runs the verify command (section 7) until it passes. It opens a draft PR containing an **evidence table**:

```markdown
| Criterion | Test or evidence | Result |
|---|---|---|
| AC1 | Requirement_Tests.FaceOnly_Throws | pass |
```

The result is *pass*, *not met* or *needs a person*. If the agent cannot meet a criterion, it says so in the table and stops. It must not change the criterion.

The instructions are in the custom agent [`implementer`](../../.github/agents/implementer.md), and the [pull request template](../../.github/pull_request_template.md) has the same headings for people and agents. The agent first checks that the issue has the gates it needs, and does not build without them. That is an instruction and not a control: `implement.yml` starts the agent only after the gates, and the policy check in 6.4 is what blocks the merge.

### 6.4 Review and Gate 3: Pull request

| # | Check | Type | Blocks merge |
|---|---|---|---|
| 1 | Build and tests on three operating systems | Deterministic | Yes |
| 2 | Public API compatibility | Deterministic | Yes |
| 3 | End-to-end login, sign and payment against simulated BankID | Deterministic | Yes |
| 4 | CodeQL, secret scanning, dependency review | Deterministic | Yes |
| 5 | GitHub Code Quality: no new findings at warning level or above | Deterministic | Yes |
| 6 | Copilot code review | Agent | Comments must be resolved |
| 7 | Acceptance review, criterion by criterion | Agent | Through check 8 |
| 8 | **Policy check** | Deterministic | Yes |

**Code Quality.** Check 5 fits the rule that only deterministic checks may stop or allow a merge: on PRs GitHub uses fixed CodeQL rules only, and the AI findings stay turned off. GitHub adds an AI-written suggestion for a fix to each finding, but it does not affect the result. Limits to know about:

- It reports new problems, not a score. Code that slowly gets more complex without breaking a rule passes. Copilot code review and the person at Gate 3 have to notice that.
- The rule has no effect while Code Quality is turned off for the repo, so turning it off opens the gate. This can be done through the API by an admin, so the token that agents get in Phase 3 must not have admin rights.
- A finding can be dismissed with a reason, by a button on the PR. GitHub documents no API for it, and not who may use the button. Agents must not dismiss findings.
- Only PRs to `main` are scanned, when they are opened and on each push. A PR first opened against another branch stays blocked after its base is changed to `main`, until the next push.

**Acceptance reviewer.** The workflow [`acceptance.md`](../../.github/workflows/acceptance.md) did not write the code and uses another model than the implementer (D-39). It starts when a PR is opened or marked as ready, and when a maintainer writes `/acceptance` on it. Drafts and PRs from forks are reviewed only with `/acceptance`. It reads the approved criteria, the approved design, the diff and the files, and gives each criterion one result with evidence: *pass*, *not met* or *needs a person*. A PR that builds only a part of an issue can also have *not in this pull request*. PR #14 would have been stopped here.

The agent only writes the table. Our own job checks that every criterion has exactly one result, works out the overall result, which is the worst one, and saves it as a comment. If the PR, the requirement or the design changed during the review, nothing is saved. The comment states the commit and a fingerprint of the requirement, for the policy check below. A PR that does not name an approved issue gets no review.

**Policy check.** One custom script, run as a required check. It reads the policy file **from `main`, never from the PR**, and verifies:

- the PR links to an issue with the gates approved that this kind of PR needs (table below). A PR that only builds a part of an issue says `Part of #`, which GitHub does not count as a link, so the check must read the text as well. It compares the fingerprints with the current requirement and design itself, and does not rely on the labels alone. The fingerprints come with the gate guard in Phase 5, so until then it reads the labels only (6.1),
- the risk level from the changed files, and the right number of approvals for it,
- that the acceptance verdict passes **and belongs to the current version**: the verdict states the commit it reviewed and the version of the approved requirement, and both must match the PR's latest commit and the issue as approved. A verdict on an earlier version counts as missing,
- that agent approval is only counted where the policy allows it.

The workflow and script must also come from `main` (a `pull_request_target` trigger that never checks out or runs code from the PR). Otherwise a PR could edit its own gate.

| Kind of PR | Gates that must be approved first | Approval of the PR |
|---|---|---|
| Decision record on its own, for a decision that comes with no code: changes **only** `docs/decisions/**` | Gate 1. Merging it *is* Gate 2 | One maintainer, never an agent. No acceptance verdict, since nothing is built |
| Low risk | Gate 1, which covers the design | As in 5.3 |
| High risk that changes `src/` | Gates 1 and 2. A decision record that links to the issue, or to its parent issue, must also be in the PR or already on `main` | As in 5.3 |
| All others | Gates 1 and 2 | As in 5.3 |

**When the policy check runs again.** An old green result must never survive a change in what it was based on. Every event below sets the result to *pending* on the latest commit of each affected PR, which blocks merging, and then runs the check again:

| What changed | How the check is started |
|---|---|
| New push, a review given or dismissed, or the PR edited, for example to link another issue | Pull request events |
| Gate or risk label changed, or the issue edited | Issue events; finds the open PRs linked to the issue |
| Design comment edited or deleted | Issue comment events; same lookup |
| Acceptance review finished | When that workflow completes |
| Policy file changed on `main` | Push to `main`; all open PRs |
| `AUTONOMY_FREEZE` changed | GitHub sends no event for variables. The workflow that sets it therefore also starts the check for all open PRs. Someone who changes it by hand starts the check by hand, and a scheduled run catches it if they forget |

Issue events do not belong to a PR, so the check must report its result to the PR's latest commit itself. It should do that as a separate GitHub App, with the ruleset accepting the result only from that app. Otherwise a workflow changed in a PR could report a false result under the same name.

This is the main custom piece. It is needed because rulesets can vary rules by file path but not by label or autonomy level.

**Failure loop.** Failed checks and Code Quality findings that block the merge go back to the agent, at most three times. The findings are comments on the PR, and the scan itself passes even when it finds something, so the loop must read the comments too. Then a person takes over and the issue gets `needs-human`.

### 6.5 Release and Gate 4

1. Every merge to `main` publishes a **preview package** to GitHub Packages.
2. A release agent drafts release notes, a version proposal and the breaking-change section as a PR.
3. A maintainer starts the release workflow. It waits in a `nuget-org` environment for approval from someone other than the person who started it.
4. After approval, the package is published through trusted publishing, and an immutable GitHub release is created.

Gate 4 always needs a person, because every package here is part of a login solution.

### 6.6 Operate and learn

A library has no production environment of its own. We plan to use the public demo site, [demo.activelogin.net](https://demo.activelogin.net), as ours (D-23), if its owners agree (Q8). It is a real application in Azure App Service that runs the published packages and is open to anyone.

**Why it fits**

- It uses the packages the way a customer does, for login, sign, payment and ID card verification.
- Its front page shows which Active Login version it runs (13.0.0 on 2026-12-29, the latest release).
- Users already treat it as the reference. Upstream bug reports #508, #533 and #543 all say the problem was reproduced there.
- Its page `/Debugger/Info` shows how the library identifies a given browser and how it would open the BankID app. It takes the browser signature as a parameter. We tried four mobile browsers and each gave a readable answer in about 0.3 s. App launch and device detection is what those three reports are about, so this is a cheap check in the right place.

**What it does not show.** It is one site with one configuration and demo traffic. Customers' own setups, traffic levels and certificates stay invisible to us, so bug reports remain the most important signal.

**The loop**

```mermaid
flowchart LR
    REL[Published release] --> UP[Demo site upgraded<br/>person approves]
    UP --> CHK[Checks from outside<br/>and telemetry]
    CHK -->|deviation| AG[Agent analyses,<br/>opens an issue]
    AG --> G1{{Gate 1<br/>Ready}}
    G1 --> FIX[Normal process] --> REL
```

**During the pilot, only half of the loop runs.** The demo site runs published packages, and the fork does not publish any. Signals from the site can start work in the fork, but a fix made in the fork does not reach the site. The full loop runs after the move to upstream.

**Three steps, each useful on its own**

| Step | What | Needs |
|---|---|---|
| 1. Check from outside | A scheduled workflow with ordinary requests: do the pages answer, is the version the latest release, does `/Debugger/Info` give the expected result for a fixed list of browsers | Nothing beyond the public site |
| 2. Read telemetry | A scheduled job runs a **fixed set of queries** against Application Insights and passes only totals to an agent: failed logins by error code, exceptions, response times, compared with the week before | Read access in Azure (Q8) |
| 3. Follow the release | After each release: upgrade the site, run step 1, compare step 2 before and after. If it got worse, roll back and open an issue | Agreement with the site's owners (Q8), upstream |

The repo already has a workbook with queries for step 2 (`samples/AzureProvisioningSample/ActiveLogin-Monitor.json`) and describes the events in `docs/articles/monitor.md`.

**Rules for using the site**

- **Automation never starts a BankID order there.** Checks only read pages. Full login flows are tested against simulated BankID (section 7).
- **No personal data leaves Azure.** Depending on its settings, the library's event listener can log details derived from the personal identity number. How the demo site is configured is for its owners to describe (Q9). The rule is the same either way: we treat telemetry as if it could hold personal data. Agents and public issues get totals and error codes, never single events, names, IP addresses or order references.
- **Agents get read access only.** Changing or redeploying the site needs a person.
- **Text in telemetry is untrusted.** Visitors control values such as the browser signature, so it could contain instructions aimed at an agent.
- One deviation gives one issue. A repeat becomes a comment on it, not a new issue.

**All signals**

| Signal | Reaction |
|---|---|
| Demo site down, on an old version, or giving an unexpected device detection result | Workflow opens an issue |
| More failed logins or exceptions on the demo site | Agent analyses the totals and recent releases, and opens an issue |
| Nightly end-to-end run fails | Agent analyses the log and opens an issue |
| Dependency or code scanning alert | Triage agent sets risk and proposes a fix |
| BankID API change | BankID watch opens an issue |
| New bug reports | Normal intake |
| Certificates bundled for the test environment near expiry | Scheduled check opens an issue |

These issues enter at Gate 1 like all others.

---

## 7. How agents verify their own work

One command, the same for people, agents and CI: `pwsh ./build/verify.ps1`. It runs levels 1 to 3 today. `-Level 1` and `-Level 2` stop earlier and are for use while working.

Package validation is set in `src/Directory.Build.props`, so it also runs every time the `Build` workflow packs, and the required `Build` checks fail on a break (D-13). An intended break is accepted by committing a `CompatibilitySuppressions.xml`. That file is high risk (8.2), because it silences the check. After each release, raise `PackageValidationBaselineVersion`.

| Level | What it proves | Tool | Status today |
|---|---|---|---|
| 1 | It compiles and unit tests pass | `dotnet build`, `dotnet test` | In `verify.ps1` |
| 2 | No unintended API break | .NET package validation against the last release | In `verify.ps1` and `Build`. All seven packages pass against 13.0.0; PR #14 fails, although all its unit tests pass |
| 3 | Login, sign and payment work in a browser | Playwright with simulated BankID | In `verify.ps1` and `Build`. 19 tests: success on same and other device, cancel, failed order and error at start for each flow, plus QR code, retry and Swedish text |
| 4 | The change adds no new quality problems | GitHub Code Quality | Required for `main`. GitHub runs it on PRs and on `main`, so it is not part of `verify.ps1`. The agent gets the findings through the failure loop in 6.4 |
| 5 | Each acceptance criterion is met | Evidence table, then acceptance reviewer | The table is in the pull request template. The reviewer is written, and gives its verdict as a comment on the PR (D-39) |

**What agents cannot verify:** switching to the BankID app on real phones, and behaviour of the live BankID service. Changes in those areas get the label `needs-device-check` and a checklist for a person. Once a release runs on the demo site (section 6.6), that is a good place for a person to repeat the check on real phones.

The cloud agent also needs a working environment: `copilot-setup-steps.yml` installs the .NET SDK from `global.json`, restores packages and installs the browser for level 3. If a setup step fails, GitHub starts the agent anyway, so the file also runs as a check on PRs that change it. Copilot's built-in browser tool can reach `localhost`, which fits the simulated flow.

---

## 8. Approval by agents: earned autonomy

### 8.1 Levels

| Level | Who approves | How it works on GitHub |
|---|---|---|
| 1 | Human approves | A person's approval is required. Agent verdicts are recorded for comparison only. |
| 2 | Agent proposes, human confirms | The agent's verdict and evidence are the basis. The person confirms. |
| 3 | Agent approves, human samples | Copilot approval counts, limited to allowed file patterns. A sample is reviewed afterwards. |
| 4 | Agent approves, human informed | As level 3, with a weekly summary instead of samples. |

GitHub supports level 3 directly. Since October 2026, Copilot's approval can count as a required approval, and it can be limited to file patterns. **Every** changed file has to match a pattern. It is off by default, can be blocked by the organization or enterprise, and is withdrawn when new commits are pushed.

**Starting point.** All change types start at level 1, with one exception: changes that touch **only `docs/articles/**`** start at level 3 at the pull request gate. The need is still approved by a person at Gate 1.

- *Not included:* `README.md` (it ships inside the packages), `BREAKINGCHANGES.md`, `SECURITY.md`, `AGENTS.md`, `docs/context/**` and `docs/decisions/**`.
- *Sampling (proposed):* a maintainer reads the first five after merge, then one in three, and at least one a week. Results are recorded, since this change type has no track record yet. The log starts in Phase 5. Until then nothing is sampled, but a person still merges every PR.
- *Known risk:* these articles include certificate and configuration instructions, and in the upstream repo they are published when merged. Wrong security advice could go live before anyone reads it. Before the move to upstream, review the sampling results and decide whether level 3 stays.
- *Deliberate exception:* starting everything at level 1 is the more cautious choice. D-18 explains why we did not, and it is worth explaining in the showcase.

### 8.2 Policy file

[`.github/agentic-policy.json`](../../.github/agentic-policy.json) is the single source for who may approve what. Today it has the lowest risk level per path (D-35):

- **High:** certificates and TLS, cookies and state, the entry points for login, signing and payment, what BankID is asked to check, app launch, dependencies and build, and the process itself. The file gives the reason for each group.
- **Low:** `docs/articles/`, `samples/` and `test/`, except project files and instructions to agents.
- **Medium:** everything else.

The highest level that matches any changed file applies. The intake skill reads it when it sets the risk. Nothing enforces it yet. The policy check in Phase 3 will.

The autonomy levels are added together with the policy check, since nothing would read them before that. Illustration:

```yaml
autonomy:            # level per change type and gate
  default:           { ready: 1, design: 1, pull_request: 1, release: 1 }
  user-docs:         { ready: 1, design: 1, pull_request: 3, release: 1 }   # only docs/articles/**
  tests-only:        { ready: 1, design: 1, pull_request: 1, release: 1 }
maximum:
  risk/high:         { pull_request: 2, release: 1 }
  release:           2
```

**Keeping the list complete.** A path list goes stale when code moves. `build/test-policy.ps1` therefore runs in `verify.ps1`, and fails if:

- a file in `src/` uses security-sensitive code, such as TLS and certificate settings, cookies, data protection or antiforgery, but does not have high risk,
- a path no longer matches any file,
- one of about 20 example files does not get the expected level.

The search knows only the code patterns that we have listed. New kinds of sensitive code, and a path that is removed on purpose, must be noticed by the person who approves the change.

### 8.3 Moving up and down

**Up.** Proposed criteria, to be tuned as we get data. For one change type and one gate:

- at least 10 consecutive changes over at least 4 weeks,
- the agent's recorded verdict matched the human decision in at least 95 % of them, and never passed something a person rejected for correctness or security,
- no reverts or bugs traced to them,
- no new Code Quality findings were let through, and coverage is not lower.

A person opens a PR against the policy file and the maintainer team approves it.

**Down.** Automatic. A revert, an escaped bug or a security finding sets the repository variable `AUTONOMY_FREEZE`. The policy check then requires human approval everywhere. The change type goes back to level 1 until someone raises it again. This includes user documentation. Until the policy check exists (Phase 3), freezing means turning off Copilot approvals in the repo settings by hand.

**Next candidate:** test-only changes. High-risk changes never go above level 2.

---

## 9. Security, identity and cost

### 9.1 Main threats in a public repo

| Threat | Protection |
|---|---|
| Instructions hidden in an issue or comment by an outsider | gh-aw ignores content from non-members on public repos by default. **Intake is the exception**, because it must read outsiders. It therefore gets no secrets and no web access (a step of ours fetches BankID's API file for it), can only read, and may ask for three things: one comment, the label `needs-human`, and saving a requirement. A small job of our own does the saving. It never touches the original request or an approved issue, and can only set risk, complexity and `gate/ready-proposed` (D-30). |
| Requirement or design changed after approval | Approvals are tied to a fingerprint of the text; gate guard removes them on edit, and the policy check compares again (6.1, 6.4). **Not in place until Phase 5.** Until then a maintainer checks the edit history |
| Agent changes its own rules | Context, workflow and policy files are high risk and need the maintainer team |
| Agent changes a workflow to read secrets | The repo holds no secrets. When Phase 3 needs one, it goes in an environment limited to `main`, so a PR branch cannot reach it (9.2). |
| Agent approves its own work | Actions may not approve PRs; Copilot approvals limited to `docs/articles/**`; policy check reads policy from `main` |
| Personal data from the demo site ends up in a public issue | Fixed queries that return totals only; the agent never gets access to raw events (6.6) |
| Access to Azure is misused | Read-only role on the telemetry only, short-lived sign-in from GitHub without a stored key, limited to `main` |
| Agent opens a PR upstream by mistake | Agent instructions and `gh repo set-default` point to the fork |

### 9.2 Who the agent is

Assigning work to Copilot from a workflow needs a personal access token; GitHub App tokens are rejected. The PR is then attributed to the token's owner, and **that person cannot approve it**. With a maintainer's token, we lose that maintainer as a reviewer.

**Decision (D-12).** The pilot runs on the maintainer's token. A dedicated machine account, with a Copilot seat and write access to this repo only, replaces it before the move to upstream. During the pilot:

- another maintainer approves every agent PR, normally the second approver (D-24). High-risk PRs need two others, which with a team of three means **both** of them. If one is away, high-risk agent PRs wait,
- agent work shows up under the maintainer's name, so PRs opened by agents get the label `agent-pr` to keep the metrics correct.

**Solo period (D-25).** At first the project owner works alone, so nobody else is there to approve. GitHub never lets a person approve their own PR, and agent PRs count as the owner's while they use the owner's token. Until a second maintainer is active:

- the rules for `main` are split into two rulesets:
  - *Always:* PR required, `Build` checks pass, no new serious CodeQL alerts (D-28), no new Code Quality findings at warning level or above (D-29), conversations resolved, no force push or deletion. No exceptions, not even for admins.
  - *Approval:* one approval, latest push approved by someone else. Repository admins may bypass this one, and only when merging a PR.
- the owner reads the change and then merges with the bypass. That merge **is** the human approval at Gate 3, and GitHub records it as a bypass,
- for high-risk changes the owner also writes a short comment on what was checked, since the second approval is missing,
- if the policy check (Phase 3) is in place before the solo period ends, it must accept this. Otherwise it would block every PR for lack of approvals.

This is weaker than the target: nobody but agents gives a second opinion. It ends when a second maintainer is active, and at the latest before the move to upstream. Ending it means removing the bypass from one ruleset. Getting the machine account earlier (D-12) should let the owner approve agent PRs the normal way even when working alone; S4 will confirm that.

**Accepted risk: token plus automatic CI (D-14).** CI runs on agent PRs without a click from the start. A workflow file changed on an agent's branch could read a token stored as a repository secret. The token acts as a real person, so the damage could reach everything that person's token allows. The first token was therefore removed on 2026-12-29, and until Phase 3 there is nothing to steal. What remains is that such a workflow could give itself write access inside this repo, for example to labels and other branches, but not push to `main` or approve a PR. When agents are assigned work in Phase 3 and a token is needed again:

1. use a fine-grained token limited to this one repository, with only the permission *Agent tasks*, read and write (D-38). It lasts 60 days and must be renewed before 2027-03-02. When it expires, `implement.yml` stops starting the implementer until the token is renewed, and nothing else is affected. Whoever gets hold of it can start and follow agents here, which costs credits, but cannot write code, labels or workflows with it directly,
2. keep it in an environment that only `main` can use (S6),
3. keep the default workflow token read-only, as it is today.

### 9.3 Cost

- gh-aw's default cap is 1,000 AI credits (about USD 10) per run and 5,000 per workflow and day. The triage run used 17, and the first four intake runs used 4 to 7 each. Start at **100 per run and 500 per day**, and adjust with `gh aw logs`. Intake has 200 per run, and design has 300 per run and 1,000 per day, because they use a stronger model (D-32, D-33).
- Set a Copilot budget for the machine account.
- Show the cost of each change in the metrics.

### 9.4 Metrics

One speed target and one quality target.

| | Metric | Baseline |
|---|---|---|
| **Speed target** | Median time from Gate 1 approved to released | None yet; issue to closed is 48 days upstream |
| **Quality target** | Share of merged PRs that are reverted or need a fix | To be calculated |
| Supporting, demo site | Days from release to running on the demo site; share of logins that fail for technical reasons; time from deviation to issue | To be collected; the first one after the move to upstream |
| Supporting | Waiting time per gate, rework rounds per PR, agent and human agreement, share of agent PRs, open Code Quality findings, coverage, AI cost per change | To be collected from the first change |

A weekly workflow collects these from the GitHub API and `gh aw logs` and publishes a report as an issue. A public dashboard page can be built from the same data later.

---

## 10. Decision log

| ID | Decision | Status | Why | Alternatives rejected | Reconsider when |
|---|---|---|---|---|---|
| D-01 | Use built-in GitHub features first; custom code only where GitHub has a gap | Decided | Easy for others to copy; little to maintain | Own portal or orchestrator | A gap keeps costing us time |
| D-02 | Pilot in the fork, then propose the process to upstream, which would be the final showcase | Decided (2026-12-29) | Safe place to fail; upstream has real users | Start upstream: mistakes would affect users. Stay in the fork: fewer real requests to show the process on | Phase 4 exit criteria are met, or upstream's maintainers prefer something else |
| D-03 | gh-aw for event-driven agents, Copilot cloud agent for code | Decided (2026-12-29) | Each is safest at its own task; both worked in our tests | gh-aw for everything: weaker for longer coding. Copilot for everything: no event triggers or typed outputs | Assignment by token stays troublesome |
| D-04 | Pin the gh-aw version | Decided (2026-12-29) | An upgrade can change how the workflows run, so it should be a deliberate step (S1) | - | - |
| D-05 | One knowledge base in `docs/`, with `AGENTS.md` as the map | Decided (2026-12-29) | One source for people and agents; reviewed like code | Wiki: no PR review. Separate AI docs: drift apart | - |
| D-06 | Rules are proposed by agents and accepted by people through PRs | Decided (2026-12-29) | Keeps context current without letting agents rewrite their own rules | Agents may approve rule changes | Not planned; also excluded from level 3 for docs |
| D-07 | Labels carry gate state, risk and complexity | Decided (2026-12-29) | Public, portable to upstream, logged with a name, can trigger workflows | *Issue fields:* shared by the whole organization and hidden from the public by default. *Project status:* harder to trigger on. *Environments for gates 1 and 2:* approval sits on a run page, not on the issue | Issue status leaves preview |
| D-08 | Requirement lives in the issue body with numbered, testable criteria | Decided (2026-12-29) | Everyone, including the coding agent, reads the same text | Separate spec files: heavy for small changes | Specs become too long |
| D-09 | Risk and complexity are separate; risk drives gates | Decided (2026-12-29) | A one-line certificate change is easy but dangerous | One combined score | - |
| D-10 | Risk has a floor from file paths; agents can only raise it | Decided (2026-12-29) | Not open to persuasion | Agent-only assessment | The floor is often wrong |
| D-11 | All gates apply to all changes; low risk combines gates 1 and 2 | Decided (2026-12-29) | Keeps the promise of four gates without slowing small changes | Skip gates for low risk; full ceremony for all | - |
| D-12 | Pilot on the maintainer's token; dedicated machine account before the move to upstream | Decided (2026-12-29) | No setup before the pilot can start | Machine account from the start (was recommended): all maintainers could approve. Keep the token for good: agent work stays under a person's name | A second approver is hard to find, or before upstream at the latest |
| D-13 | .NET package validation as a required check | Decided (2026-12-29) | Built in; caught a real break in PR #14 | Public API analyzer files: more upkeep. Agent review only: missed it | - |
| D-14 | CI runs on agent PRs without a click from the start | Decided (2026-12-29) | Agents need the CI result to correct themselves | Wait until secrets are in protected environments (was recommended): avoids the risk in 9.2. Keep the click: a person is needed for each push | An agent PR changes a workflow file unexpectedly, or S6 shows the token cannot be protected |
| D-15 | Separate acceptance reviewer that checks each criterion | Decided (2026-12-29) | Code review finds bugs, not missing scope | Rely on Copilot code review | - |
| D-16 | One custom policy check as a required check | Decided (2026-12-29) | Rulesets cannot use labels or autonomy levels | Separate rulesets per path only | GitHub adds label conditions |
| D-17 | CodeScene for Code Health | Replaced by D-29 (2026-12-30) | Free for open source; supports C# and TypeScript | GitHub Code Quality: more native, with coverage rules in preview, but licence cost for public repos is unclear | The check cannot block merges |
| D-18 | Everything starts at level 1, except `docs/articles/**`, which starts at level 3 at the pull request gate; agent verdicts are recorded from day one | Decided (2026-12-29) | Shows agent approval in practice on the change type with least impact on the code | Everything at level 1 (was recommended): gives a track record first | Sampling finds an error that mattered, and always before the move to upstream |
| D-19 | Release to nuget.org always needs a person | Decided (2026-12-29) | Login library with many users | Automatic patch releases | Not planned |
| D-20 | Trusted publishing and immutable releases | Decided (2026-12-29) | No stored key; nuget.org announced a 30-day limit for new API keys from August 2026 | Stored API key | - |
| D-21 | Playwright end-to-end tests on the simulated environment | Decided (2026-12-29) | Proves real flows without BankID hardware | BankID test environment in CI: external dependency, needs a person with the app | - |
| D-22 | Process documents and agent output in English | Decided (2026-12-29) | Public international project; existing docs are English | Swedish, as in some current issues | - |
| D-23 | The demo site is our production environment for Operate and learn, if its owners agree; agents only read from it | Suggested by the project owner (2026-12-29); details and access to confirm (Q8, Q9) | A real, public application on the published packages, already used to reproduce bugs | *No production environment:* leaves the last stage mostly theory. *New site for the pilot:* could run the fork's own builds and close the loop earlier, but costs setup and has no real users | The pilot needs the full loop before the move to upstream, or access cannot be arranged |
| D-24 | Maintainer team of three in the fork: the project owner, a second approver for agent PRs and a third maintainer | Decided (2026-12-29); people to be confirmed | Smallest team that can approve high-risk agent PRs while the pilot uses the project owner's token | A larger team: more slack, can be added later | High-risk PRs wait because someone is away, or the machine account is in place (D-12) |
| D-25 | Solo period first: the project owner can merge without another person's approval, but never without a PR and passing checks | Decided (2026-12-29), temporary | One person works on the project at first, and GitHub does not allow approving your own PR | *Require no approvals at all:* simpler, but any token that can merge could then do so without a person, and the exception would leave no trace. *Wait for a second maintainer:* stops the work | A second maintainer is active, and at the latest before the move to upstream |
| D-26 | macOS is left out of the `Build` workflow and the required checks for now | Decided (2026-12-29), temporary | The macOS package job took about 6.5 minutes, and the slowest of the others under 3. Every PR waited for it | *Run macOS but do not require it:* still possible later, but keeps a slow job on every PR | An error shows up on macOS only, and at the latest before the move to upstream |
| D-27 | `docs/decisions/` holds decisions about the library only. Process decisions stay in this log, and those still in force move to a lasting `docs/process.md` when all phases are done. This plan is then kept as history. High-risk changes outside `src/` have their design approved in a comment on the issue (6.2) | Decided (2026-12-30) | Those who change the library should not have to read about the process. Upstream can take the library decisions without taking the process | *Records for process decisions too:* five of the first seven were about the process and hid the two about the library. *Write the process document now:* it would be rewritten several times | - |
| D-28 | CodeQL is required through the ruleset rule for code scanning results. It blocks a PR that adds an alert of high or critical security severity, or another alert at error level. The workflow file stays | Decided (2026-12-30) | The CodeQL job passes as soon as the scan has finished, also when it finds something, so requiring the job would stop nothing. The rule does not depend on job names either. The workflow file keeps the setup under review, and it moves to upstream with the code | *Require the jobs by name:* blocks on a failed scan only. *GitHub's default setup:* no file to maintain and also scans the workflows, but the setup is then a repository setting that no PR shows | False alarms block PRs often |
| D-29 | GitHub Code Quality is the code health check at Gate 3. CodeScene moves to Phase 5. Replaces D-17 | Decided (2026-12-30) by the project owner. Required for `main` since the same day | Built in, which fits the aim to use standard GitHub features. Blocks through a ruleset rule and needs no outside app with access to the code | *CodeScene now:* gives a score that shows gradual decline, and has a tool agents can use before the PR, but is one more service to connect. *Both at once:* two opinions on the same code | S9 shows that it cannot work as a gate, it starts to cost money for public repos, or code gets harder to maintain without findings |
| D-30 | A maintainer starts intake with `/intake`. Our own job saves the requirement instead of gh-aw's built-in issue update | Decided (2026-12-30) by the project owner, by merging PR #32 | Intake reads text from anyone, so it must not be able to open a gate. The built-in update has no limit on which labels the agent can add, so it could set `gate/ready-approved`. Labels set by a workflow do not start other workflows, so the gate guard would not notice | *Start on every new issue:* no waiting, but anyone can spend credits. *Built-in update:* no code of our own, but a hole in Gate 1. *Requirement as a comment:* no such risk, but goes against D-08 | gh-aw can limit labels in issue updates, or waiting for a maintainer slows intake down |
| D-31 | Intake assumes what it reasonably can instead of asking, and keeps requirements short | Decided (2026-12-30) by the project owner, after a review of the first runs on issue #30 | A maintainer reads every requirement at Gate 1 anyway, so rejecting an assumption costs a minute, while a question stops the work. A short text is read, a long one is skimmed | *Ask about every open point:* fewer surprises at Gate 1, but five questions and three runs for one issue. *Assume without listing it:* faster, but hides choices from the maintainer | Assumptions are often rejected at Gate 1, or wrong ones are found later |
| D-32 | Intake uses Claude Sonnet with high reasoning effort, and a limit of 200 AI credits per run | Decided (2026-12-30) by the project owner, after ten local trials on the request in issue #30. High effort was added the same day, after the run on issue #34 | Everything after Gate 1 builds on the requirement, so a weak one costs more than the run. Seven of eight trials with Claude Haiku had serious faults, and neither of the two with Sonnet. The workflow names `sonnet` without a version, so it follows the newest one in our Copilot plan. Without a set effort, the agent looked up too little and wrote a wrong claim. The safety check keeps its small model | *Let GitHub choose:* about a tenth of the cost, but it picks the cheapest model. *GitHub's balanced or robust level:* may choose a good model, but not the same one each time, and we have not tried it | Measured cost is much higher than estimated, or a cheaper model passes the same trials |
| D-33 | The design workflow starts when a maintainer approves the requirement, or with `/design`. For high risk in `src/`, the workflow puts the decision record on a branch, and a person opens the PR. It uses the same model as intake (D-32), with higher limits: 300 AI credits and 25 minutes per run, and 1,000 credits per day | Proposed (2026-12-30). The part about high risk is replaced by D-34 | Gate 1 is already a person's decision, so nobody needs to ask for the next step. Low risk is skipped and only maintainers can start it, which limits the cost. Workflows may not open PRs in this repo, which also stops them from approving any, and a PR opened by a person starts the build | *Only `/design`:* one more thing to remember for every issue. *gh-aw's built-in pull request:* it is blocked here, and would create an extra public issue each time. *Let workflows open PRs:* the same setting also lets them approve PRs. *The whole record as a comment:* a person would have to copy it | Runs that nobody needed, or designs that are often sent back |
| D-34 | Every design is approved in a comment on the issue, also for high risk in `src/`. The PR that builds it adds the approved design as a decision record. Replaces the part of D-33 about high risk | Decided (2026-12-30) by the project owner | A maintainer had to find a branch, open a PR, merge it and set a label for one decision, and the discussion was split between the issue and the PR. Now it is one label in one place. The record reaches `main` together with the code it describes, and the workflow no longer needs write access to the code | *Keep D-33:* gives comments line by line, and an approved text that is harder to change, but takes four steps. *Let a GitHub App open the PR, and set the label when it is merged:* fewer steps, but one more identity to manage, and the discussion is still split | Several maintainers review designs in detail and miss comments line by line, or records often differ from the approved design |
| D-35 | The policy file is JSON, and gives a reason for each group of paths. It has more high-risk paths than the first draft of this plan: the flow to BankID, requirements, QR code, claims, device detection and the browser client | Decided (2026-12-31) by the project owner, with PR #44 | PowerShell, Node and .NET read JSON without a new dependency. JSON has no comments, so the reasons are part of the data. The added paths are areas that the guardrails or the intake skill already call high risk | *YAML:* easier to read, but needs a package or our own parser in the script. *All of `src/` as high:* simpler, but texts and models would need two approvals and a decision record | The floor is often wrong, or the file gets hard to maintain |
| D-36 | The board has a tab for each question a maintainer has, and each tab filters on the labels of the issues. It does not have columns that follow the gates | Decided (2026-12-31) by the project owner | The labels are what the workflows and maintainers use, so the tabs are always right and need no upkeep. GitHub cannot use labels as columns | *Columns that follow the gates:* shows the flow better, but needs a workflow of our own, and a GitHub App or a token stored as a secret. *Move cards by hand:* one more thing to remember, and it would soon be wrong | There are so many issues at once that the tabs do not give an overview |
| D-37 | Work on the delivery process does not change the library or its user documentation. A trial may end in a pull request, but we close it without merging | Decided (2027-01-01) by the project owner | A trial shows whether the agents and the gates work. It is not a way to deliver changes to the library, and keeping the two apart makes both easier to review | *Merge what a trial produces when it is right:* useful corrections reach `main` sooner, but work on the process then also changes the library | The process is ready to be used for real changes |
| D-38 | An ordinary workflow starts the implementer through GitHub's API for agent tasks, when a maintainer sets `gate/design-approved`, or `gate/ready-approved` for low risk. GitHub chooses the model | Token that lasts 60 days: decided (2027-01-01) by the project owner, instead of a year as first chosen. The rest: proposed | Nothing in this step needs an AI, and fixed rules can be tested. The token needs one permission, *Agent tasks*, while assigning the issue to Copilot needs write access to code, issues, pull requests and Actions. In both trials, the model that GitHub chose was good enough | *GitHub's built-in automations:* no workflow and no token of our own, but not available in public repositories. *Assign the issue with gh-aw:* the plan until now, and links the issue to the work, but needs the wider token. *Run the implementer in GitHub Actions, like intake and design:* no stored token and nothing to renew, but more code of our own, and a person must open each pull request. *A token for a year:* fewer renewals, but a lost token can be used for longer. *A token that never expires:* the limit would have to be loosened for the whole organization. *Keep starting by hand:* no token, but one more step to remember. *Choose the model from the complexity label:* the plan until now, but one more list to maintain, and nothing shows yet that it is needed | The API is in preview and may change. The implementer does poor work on issues with `complexity/medium`. GitHub opens automations for public repositories |
| D-39 | The acceptance reviewer starts when a PR is opened or marked as ready, and with `/acceptance`. It does not start on each new commit. It uses Claude Sonnet with high effort, and at most 200 AI credits per run and 1,000 per day. Our own job works out the overall result and saves it as a comment | Proposed (2027-01-02) | A review costs credits, and a PR often gets several commits before it is finished. An old verdict does no harm, since it states its commit and counts as missing on a newer one. Fixed rules can be tested, so the agent does not decide the overall result. The workflow comes from `main` and only reads the files of the PR, so a PR cannot change its own review | *Review every commit:* always up to date, but most of the reviews would be thrown away. *Only `/acceptance`:* simplest and cheapest, but one more step to remember on every PR. *A check on the commit instead of a comment:* looks like a gate, but only the policy check should be one. *Read the PR on GitHub with the agent's own tools:* less code of our own, but the PR could change while the agent reads it | Maintainers often have to write `/acceptance` after a last commit. The verdicts are wrong too often. GitHub blocks `pull_request_target` in public repositories by default, and this workflow with it |

---

## 11. Work plan

Each phase ends with something that can be shown. A phase starts when the previous one meets its exit criteria.

### Phase 0: Safe foundation

- [x] (2026-12-29) Settle the questions in section 12 that block this phase (Q3)
- [x] (2026-12-29) Enable the `CodeQL` workflow in the fork. It was off because the repo is a fork. Make it a required check once it has run reliably on a few PRs
- [x] (2026-12-29, `main: always`) Ruleset *Always* for `main`: PR required, conversations resolved, all `Build` checks, no force push or deletion, no bypass. `Test` is not required: it is disabled in the fork, and `Build` runs the same tests. Code scanning results were added on 2026-12-30 (D-28)
- [x] (2026-12-29, `main: approval`) Ruleset *Approval* for `main`: 1 approval, last push approved by someone else, bypass for repository admins on PRs only (D-25)
- [ ] Required reviewer rule: maintainer team for high-risk paths, when the solo period ends
- [x] (2026-12-29) Turn off "Allow GitHub Actions to create and approve pull requests". It is one setting for both, so workflows can no longer **open** PRs with their built-in token either (Q10)
- [x] (2026-12-29) Turn on secret scanning and push protection. The broader search for generic private keys is left off, since the repo contains BankID test certificates on purpose
- [x] (2026-12-29) Create labels: `gate/ready-proposed`, `gate/ready-approved`, `gate/design-proposed`, `gate/design-approved`, `risk/low`, `risk/medium`, `risk/high`, `agent-pr`, `needs-human`, `needs-device-check`. The `complexity/*` labels already existed
- [x] (2026-12-29) Remove the stored token `GH_AW_AGENT_TOKEN`. Only the old assignment workflow used it, so the repo now holds no secrets. A new, limited one is created in Phase 3 (9.2)
- [x] (2026-12-29) Turn off "Require approval for workflow runs" for the cloud agent (D-14). The agent's firewall stays on
- [x] Name the maintainer team and a second approver for agent PRs (D-24)
- [ ] When the solo period ends: confirm the two other maintainers, create the team with write access to the fork (no team has access today), and remove the bypass
- [x] (2026-12-29) Decide what happens to the two existing workflows: deleted on `feature/agentic`, to be replaced by intake and gate guard. They are disabled in the fork's Actions settings, and the files leave `main` when that branch is merged

> Required checks are matched by exact job name. Renaming a job or changing the matrix in `build.yml` blocks every PR until the ruleset is updated. This does not apply to CodeQL, which is required through its results.

**Spikes, all small, before anything depends on the answer**

| Spike | Question |
|---|---|
| S1 | Does gh-aw keep working in a fork? **Answered 2026-12-29 by the project owner:** yes, no test needed. The first workflows also ran in this fork on 2026-12-16. The documentation says workflows skip themselves in forks, so after each gh-aw upgrade, check that a run was not skipped (D-04). |
| S2 | Can the CodeScene check be a required status check, and does the free plan include its MCP server for agents? **Partly answered (2026-12-29), not tested here:** CodeScene reports as an ordinary GitHub check from its own app (`CodeScene Code Health Review (main)`, seen on a public repo), which is the kind a ruleset can require. The free plan for open source lists PR reviews. It does not list the MCP server, so ask CodeScene. The app can read code and write checks and PR comments, but not push code. **Still to confirm when it is set up:** that the free plan accepts this fork, and that the check blocks a merge. |
| S3 | Does a Copilot approval satisfy the required reviewer rule or code owners? It must not. **Answered from the documentation (2026-12-29), not tested:** the reviewer rule counts approvals from members of the named team, and code ownership counts approvals from the owner. Copilot is neither. Confirm in practice when the team exists. |
| S4 | Who can approve an agent PR that a maintainer requested? **Answered from the documentation (2026-12-29), not tested:** not the person who asked for it, but any other person with write access. The extra approval applies only when Copilot opens the PR under its own identity, not on behalf of a person. PR #14 was opened on behalf of the maintainer. Confirm with a second person, and with the machine account. |
| S5 | Can a workflow choose the custom agent and model when assigning? **Answered (2026-12-29) from the gh-aw 1.4.8 source and a compiled test workflow, no live assignment made:** yes. Both are set in the workflow's configuration, and can depend on the issue's labels. The AI in the assignment workflow cannot choose them itself. The complexity label is part of what a person approves at Gate 1. gh-aw can only assign Copilot this way, not other coding agents. **Still to confirm in Phase 3:** that Copilot uses the chosen model. |
| S6 | Does gh-aw support reading its token from a protected environment? This decides how long the risk in 9.2 stays open. **No longer needed (2027-01-01):** the implementer is started by an ordinary workflow (D-38), and GitHub supports environments there. The environment accepts only `main`, and a workflow that starts on a label always runs from `main`. **Tested (2027-01-01):** a workflow on another branch asked for the environment, and GitHub refused the job before any step ran. Without the environment, the secret was empty. |
| S7 | Can Copilot approve a PR written by Copilot cloud agent? **Answered by a test (2026-12-29, PR #16, closed without merging): yes, and it counts.** The coding agent fixed a spelling mistake in `docs/articles/monitor.md`. A person marked the PR as ready, Copilot code review approved it about a minute later, and with the checks passed GitHub allowed the merge without a bypass, even with "someone else approves the last push" turned on. The PR was opened on behalf of a maintainer; one under Copilot's own identity may behave differently. **The file limit works too (PR #17):** Copilot approved a change to this plan, which is outside `docs/articles/**`, and GitHub still required an approval. Not tested: a PR with files both inside and outside the folder. |
| S8 | Should Azure SRE Agent do step 2 in 6.6 instead of our own workflow? It reads Application Insights and can open GitHub issues. Check cost, and whether personal data can be kept out of what it writes. Needed before Phase 5, not Phase 0. |
| S9 | Does Code Quality work as a gate here? **Answered by test (2026-12-30, PRs #25 to #27, closed):** yes. A PR with a new warning was blocked. A PR without it was not, although it had a new note and changed a file with old warnings. Until the scan is done, the PR is blocked. Resolving the comment or silencing the finding in the code did not open the gate, and GitHub refused to delete the comment. It works in a fork and next to our own CodeQL workflow. **Not tested:** who can use the dismiss button, and PRs from other forks. |

**Exit:** nothing reaches `main` without a PR, checks and a person's approval (shown with PR #15 on 2026-12-29: all required checks passed, and the approval was a recorded bypass under D-25). Spike results are in the decision log.

### Phase 1: Context and verification

- [x] (2026-12-30, PR #18) `AGENTS.md`, `CLAUDE.md` import, and the four context documents. Drafted by an agent from the code and BankID's documentation, merged by the project owner
- [ ] Handle what writing the context documents uncovered, as separate issues. They are good first cases for Gate 1:
  - `UseDeviceData` in `AddBankId` is overwritten by a later `AddBankIdAuth`, `AddBankIdSign` or `AddBankIdPayment` (confirmed with a test program for `AddBankIdAuth`)
  - `docs/articles/bankid.md`: the device data example for mobile apps throws an exception, the name of the UI options cookie is wrong, and Edge is missing from the Android browsers that do not use the app link
  - eight hint codes in BankID's documentation are missing from `CollectHintCode`
- [ ] Before the move to upstream: `docs.yml` copies every Markdown file in the root to the public documentation site. Leave out `AGENTS.md` and `CLAUDE.md`
- [x] (2026-12-30) First decision records: two in `docs/decisions/` (from D-13 and D-21), with an index and a template. Only decisions about the library go there. Decisions about the process stay in section 10 (D-27)
- [x] (2026-12-30) Correct the .NET version in `README.md`
- [x] (2026-12-29) `build/verify.ps1` with levels 1 and 2; package validation for all seven packages. Levels 1 and 2 take about a minute
- [x] (2026-12-30) The `Build` workflow calls `verify.ps1` instead of running the same steps itself. The names of the required checks are unchanged. The old test step measured code coverage, but nothing used the result, so that is gone
- [ ] Before the move to upstream: turn macOS on again in `build.yml`, and add both macOS jobs back to the required checks in `main: always` (D-26)
- [x] (2026-12-30) Playwright project covering login, sign and payment, including cancel and error. It is level 3 in `verify.ps1`, which is now the default level and takes about two minutes. New dependency, in the tests only: `Microsoft.Playwright`. The project is in the solution, so the tests show up in editors, and they download the browser themselves. `-p:SkipBrowserTests=true` leaves them out, which `verify.ps1` uses for its unit test step. Checked by planting six faults in a copy: the 14 tests expected to fail did, and the other five passed
- [x] (2026-12-30) New `copilot-setup-steps.yml` (the old one was removed in PR #15) and a dev container with .NET 10. `verify.ps1` passes at level 2 in a clean Linux container
- [x] (2026-12-30, PR #21) Let a cloud agent run `verify.ps1` from a clean start. It passed at level 2 on the first try, with nothing to install or work around. The task did not name the command: the agent found it in `AGENTS.md`, and read the guardrails and engineering guidelines too. The whole session took about 3 minutes
- [ ] When Phase 2 starts: decide whether the cloud agent needs the gh-aw tool, which the old setup file installed
- [x] (2026-12-30) CodeQL also scans the TypeScript client, on version 4 of the action since version 3 is deprecated. `main: always` requires its results (D-28)
- [x] (2026-12-30) GitHub Code Quality turned on for C# and TypeScript, with AI findings off. The first scan of `main` found 34 existing problems
- [x] (2026-12-30) Code Quality tested as a gate (S9) and required at warning level in `main: always` (D-29)
- [ ] Check with a second person, without admin rights, who can dismiss a finding
- [x] (2026-12-29) Copilot approvals turned on, limited to `docs/articles/**`. The limit was confirmed with PR #17 (S7)

**Exit:** a cloud agent session can run `verify.ps1` successfully from a clean start (met 2026-12-30). Package validation fails on PR #14 (met 2026-12-29).

### Phase 2: Intake and Gates 1 and 2

- [x] (2026-12-30) Issue forms for bug, feature and task. They set the issue type, warn about personal data and send security problems to the security policy. They replace the two old templates
- [x] (2026-12-30) `requirements-interview` skill, the `intake` workflow and the `intake` custom agent. The workflow runs on GitHub. The custom agent has not been tried yet
- [x] (2026-12-30) First real runs of intake, on issue #30, which has the same text as #11. Results below
- [x] (2026-12-30) Rework intake after a review of the first runs: fewer questions, shorter requirements, and BankID's API file for the agent (D-31)
- [x] (2026-12-30) Choose the model for intake: Claude Sonnet, with a limit of 200 AI credits per run (D-32)
- [x] (2026-12-30) Run the reworked intake on issue #34, a copy of #30, and compare with the first result and with upstream #576. Better, but not ready for Gate 1. Results below
- [x] (2026-12-30) Run intake with high reasoning effort, on issue #36, which is a new copy of the same request. Results below
- [x] (2026-12-30) Gate 1 approved for the request, first on issue #36 and then on #41, a new copy that tests the whole flow. The earlier copies (#11, #30, #34 and #36) have been deleted, so their numbers in this plan no longer lead anywhere
- [x] (2026-12-31) Try intake on a new and less complete request, issue #46, to see that it asks when it should. It does. Results below
- [x] (2026-12-31) Answer the last question on issue #46 and see that the requirement that follows is good enough for Gate 1. It is not. Results below
- [ ] Run the improved intake on a new copy of issue #46, with the answers in the text, and see that it finds issue #41 and sets the right risk
- [x] (2026-12-30) Policy file with the lowest risk level per path, and the test that keeps the high-risk list complete (8.2, D-35)
- [x] (2026-12-30) Design workflow, `solution-design` skill and decision record template (D-33). Tried locally, not yet on GitHub
- [x] (2026-12-30) High-risk designs are approved on the issue, like medium risk (D-34)
- [x] (2026-12-30) First real run of the design workflow, on issue #36. Results below
- [x] (2026-12-31) [Public project board](https://github.com/orgs/ActiveSolution/projects/23) with five tabs (D-36). Issue #41 is on it, and the filters were tested against that issue
- [ ] Turn on automatic adding of new issues to the board. It is a setting on the board's web page
- [ ] Decide on Gate 2 for issue #41

**Trials of the design workflow (2026-12-30).** Two local trials with Claude Sonnet: the requirement in issue #36, before it was approved, and a small invented one about missing hint codes. The rules of the save job were tested with 46 cases. The first run on GitHub was on issue #36, after its requirement was approved. It worked, but used 158 of 200 AI credits and 13 of 15 minutes. A run that reaches a limit is stopped without saving a design, so the limits are now 300 credits and 25 minutes. The limit per day is raised from 500 to 1,000 credits, which is room for three full runs. The second run, on issue #41, took 14 minutes and about 124 credits. In both runs, most of the time went to long thinking after small lookups, where the agent made the same decisions again. The skill now says to look up everything first and then decide once. With that change, a new run on issue #41 took 9 minutes and about 62 credits.

| | Issue #36, high risk | Invented, medium risk |
|---|---|---|
| Length | about 1,150 words | about 770 words |
| Criteria with a test | 9 of 9 | 3 of 3 |
| Breaks in the public API | None proposed | None proposed |
| Found something the requirement did not say | The library always sends `mrtd: false`, which may not be combined with the new setting | BankID recommends no message for some codes, and payment shares the same messages |

We checked the claims that matter most against the code, and they were right. Two instructions were not. We had told the agents that BankID's API file contains the messages for users, but it only has their numbers, so someone must fetch the texts. And in the design for issue #36, a change to `docs/context/` was part of the work, although the guardrails want it in a PR of its own. The skill now says so.

**First runs of intake (2026-12-30).** Four runs on issue #30: two rounds of questions, a requirement with 14 criteria, and an update after a maintainer's corrections. Each took 7 to 11 minutes, and together they cost about 20 AI credits. GitHub chose the model, Claude Haiku 5.5. Signing in through the organization's Copilot plan worked, and the original request was never changed.

The process worked, but the result was weaker than it looked at first. A review of the questions and criteria showed:

| What we saw | What we did |
|---|---|
| Five questions, of which only one was partly needed. The rest were answered by the request, the code or BankID's API file | Assume and list it under *To confirm*. Ask only when a wrong guess would change most of the requirement |
| One choice that mattered was never raised: what happens when the old setting and the new one are used together | The skill now asks about similar settings that already exist |
| The agent could not check facts about BankID, and a wrong answer from a maintainer became a criterion. We thought that BankID's documentation needs a browser, but it is also published as one text file | A step in the workflow fetches the file before the agent starts. The agent still has no web access |
| 14 criteria that overlapped. Two only repeated the guardrails, and two would have passed with any text | Three to eight criteria, one per behaviour. What applies to every change is left out |
| *Constraints* and *Impact* made up a quarter of the text, but were of no use to the maintainer | Removed. The guardrails cover the first, and the design covers the second |
| Two statements about the repository were wrong. The agent had searched, but not opened the file | State only what the agent has read |
| Documentation was put out of scope | It is on the list of things to think through |

**Trials of the reworked skill (2026-12-30).** Ten local trials on the request in issue #30 and two on an invented request, with the skill and BankID's API file but without the workflow on GitHub. The skill was improved between the trials, so they are not a strict comparison.

| Model | Trials on issue #30 | Result |
|---|---|---|
| Claude Haiku 5.5, which GitHub chose for the first runs | 8 | No questions, and six to nine criteria. Only one was free of serious faults. Four allowed facial recognition alone in one criterion and refused it in another, three left out the settings for login, signing and payment or the messages and the result, and one handed over to a person for no good reason |
| Claude Sonnet | 2 | No questions, eight criteria, and two points to confirm that were real choices. No serious faults |

On the invented request, that the QR code should be valid for five minutes, the agent at first asked its questions without saying that BankID's limit is 30 seconds. The skill now says to start with such a limit and to propose what is possible.

More rules did not make the smaller model reliable. GitHub chooses it because the default goal is low cost. Intake therefore uses Claude Sonnet (D-32). We estimated 40 to 110 AI credits per run.

**First run of the reworked intake on GitHub (2026-12-30).** One run on issue #34, which is a copy of the original request in #30, with Claude Sonnet 5.5 and no reasoning effort set, which means medium. The download of BankID's API file worked, the original request was not changed, and the safety check kept its small model.

| | Issue #30, before | Issue #34, reworked |
|---|---|---|
| Runs and rounds of questions | 4 runs, 2 rounds | 1 run, no questions |
| Time per run | 7 to 11 minutes | 5 minutes |
| Cost | about 20 AI credits in total | about 24 AI credits |
| Criteria | 14 | 9 |
| Length | about 1,050 words | about 740 words |

It covers the same functionality as upstream #576. Unit tests are left out because the guardrails cover them, and app versions because BankID's API file does not state them. It adds BankID's message numbers, the Swedish texts, and which setting applies to an order.

It is still not good enough for Gate 1:

- One claim was wrong: that users would see no message for the new hint codes. They see BankID's general messages.
- Two things were left open that a search in the code would have answered.
- Three of the seven hint codes were missing.
- What happens when the old setting is on for all orders and one order uses the new one was decided in a criterion, but not listed under *To confirm*.

The agent made 7 lookups, against about 20 in the local trials with Sonnet. It did not open the BankID document, and did not search for duplicates, so it missed that issue #30 is the same request. The skill already asks for both, so more instructions are unlikely to help. Intake therefore runs with high reasoning effort from now on.

**Run with high effort (2026-12-30).** One run on issue #36, a new copy of the same request. No questions, 9 criteria, about 890 words, 6 minutes and about 34 AI credits.

- **Better:** the agent opened the BankID document, made 11 lookups instead of 7, and found that issues #30, #34 and #11 are the same request. All seven hint codes are there with the right message numbers, and we found no wrong claims about the code.
- **Still wrong:** one criterion includes a change to `docs/context/`, which the guardrails say must be a change of its own. Another promises that orders in progress survive an upgrade, which makes the change harder than it needs to be.
- **Not a fair comparison:** the agent also read issue #30 and followed the decisions there. That is what it should do, but it means that some of the improvement does not come from the higher effort.

**Trial with an incomplete request (2026-12-31).** We wrote a deliberately vague request, issue #46: when a login fails, it is hard to know why, and there should be better information. It can mean what the person logging in sees, or what the people who run the service get to know. Three runs, with a maintainer's answers in between.

| | First run | Second run | Third run |
|---|---|---|---|
| Result | Three questions | One question | A requirement with 7 criteria |
| Time | 5 minutes | 7 minutes | 7 minutes |
| Cost | about 25 AI credits | about 49 AI credits | about 53 AI credits |

- **It asked when it should.** Both times it left the requirement unwritten. The first question, who needs the information, was the one that everything else depends on. It did not ask about names, settings or wording.
- **It corrected a wrong answer.** We had answered that the application is never told when BankID ends a login as failed. The agent showed that event listeners already get to know it, with the reason, and asked what we meant. In the first runs, on issue #30, a wrong answer from a maintainer became a criterion.
- **One suggested answer was wrong.** It built on a failed login result that does not exist when BankID ends the login. A quick "yes" would have sent the requirement in the wrong direction. The skill now says that a suggested answer must be checked in the code like any other claim.
- **The questions were hard to read** for someone who does not know the code, with names of classes and methods. The skill now asks for the author's own words. Neither change has been tried yet.

The requirement from the third run follows the answers, and what it says about today's events matches the code. It is still not ready for Gate 1:

- **It contradicts issue #41,** which was approved at Gate 1 before. Issue #41 gives three failed hint codes their own values and messages. The new requirement says that the same three stay `Unknown` and keep today's message. The agent did not mention issue #41. The skill only asked for issues about the same need. It now also asks for open issues that touch the same values, and for criteria that say what the change does not affect instead of how things are today.
- **One reason was wrong.** It says that adding the missing hint codes would change what the user sees. It would not, since a code without a message of its own gets the general one. The skill now says that a reason is a claim like any other.
- **The risk was too low.** It says medium, but the change touches the login handler and the login flow, which the policy file sets to high. The skill now tells the agent to read that file.

We did not correct the requirement by hand. The purpose of the trial is an agent that gets this right, not a finished issue #46. The three changes have not been tried yet.

**Exit:** issue #36, which replaces #34, #30 and #11, is taken through intake and reaches at least the coverage of upstream #576.

### Phase 3: Build and Gate 3

- [x] (2026-12-31) Implementer agent profile and PR template with evidence table. For high risk in `src/`, the profile says how to add the approved design as a decision record (6.2)
- [x] (2027-01-01) Try the implementer on GitHub with a small approved issue (#50, results below)
- [x] (2027-01-01) Try the implementer on an issue with an approved design that changes code (#53, results below)
- [ ] Start the implementer when Gate 2 passes (D-38). The workflow is written, and its rules are tested with simulated issues. The environment `implementer` exists, accepts only `main`, also for admins, and holds the token as `AGENT_TASKS_TOKEN` (9.2). The workflow is on `main`, a test showed that another branch cannot read the token (S6), and it has started the implementer on issue #53. Left: see in the next trial that the pull request keeps its link to the issue
- [ ] Upload code coverage from the `Build` workflow to Code Quality, for the metrics (9.4) and the criteria in 8.3. Decide whether a drop should block a PR. That rule does not wait for the upload, so the job that uploads must be required too
- [ ] Acceptance reviewer workflow (D-39). Written, tried locally and run once on GitHub (results below). Left: see it save a verdict, hide an earlier one and start by itself, and run it on the old PR #14
- [ ] Policy check with the rerun rules in 6.4, first in report-only mode, then required

**First trial of the implementer (2027-01-01).** Issue #50 asks for corrections of a few errors in `docs/articles/bankid.md`. It went from a new issue to a draft pull request, #51, in about ten minutes.

| | Intake | Implementer |
|---|---|---|
| Result | 4 criteria, no questions, risk low | A draft PR that changes one file, with the evidence table filled in |
| Time | 5 minutes | 4 minutes |
| Model | Claude Sonnet, high effort | Chosen by GitHub: GPT-6 Luna |

Claude Code set `gate/ready-approved`, since the project owner asked it to for this issue. That is an exception for the trial. Gate 1 is still a decision for a person.

- **It worked as intended:** Copilot used the `implementer` profile, read the issue and the documents that the profile names, committed the change before it ran the full `verify.ps1`, and used the headings of the PR template. The correction is right: we started a small application with the old example, which failed, and with the new one, which worked.
- **The evidence was too generous.** One criterion says that an application starts when the example is copied into it. The agent wrote *pass* because existing tests cover the same method, and *Nothing* under *Not verified*, without saying that it had not run the example. The profile now says that a test of something similar does not count.
- **Intake lost a part of a criterion.** A safety step in GitHub Agentic Workflows removes every address that does not begin with `https://`, also inside code, so `bankid:///` became "(redacted)". We keep the safety step. The agents now write `bankid:`, which it leaves alone. Our own jobs also removed `https://app.bankid.com/`, and now allow the same BankID and ActiveLogin addresses as the rest of the workflow.
- **Two gaps that Copilot code review found in the profile:** it did not stop at `complexity/high`, and it stopped at a break in the public API or a new dependency even when the approved design names it. Both are corrected.

We closed #51 without merging it, although the correction is right (D-37).

The trial was an easy case, without a design and without code.

**Second trial of the implementer (2027-01-01).** Issue #53 reports a real bug: after a failed login in the simulated environment, the next login is refused. It has medium risk, so it went through both gates. Claude Code wrote the issue. The project owner approved it at both gates, and set the first label. Claude Code set the second one at their request.

| | Intake | Design | Implementer |
|---|---|---|---|
| Result | 5 criteria, no questions, risk medium | A small change, with a test for each criterion | Draft pull request #54, with one changed line of code, 9 new test cases and one changed paragraph of documentation |
| Time | 5 minutes | 5 minutes | 8 minutes |
| Cost | About 26 AI credits | About 29 AI credits | Not shown in the log |
| Model | Claude Sonnet, high effort | Claude Sonnet | Chosen by GitHub: mostly GPT-6.1 Terra |

- **It followed the design and the order of work.** It read the issue and its comments, wrote the tests, ran them, changed the code and ran them again. After the last commit it ran the full `verify.ps1`.
- **The tests are good.** We ran them ourselves. With the old code, the seven that show the bug fail for the right reason. With the change, all pass. The other two check behaviour that should stay the same.
- **It was more honest about what it had not verified.** It asked a person to try a second login in the browser, and said that it had not checked app launch or the live BankID service.
- **The evidence was hard to follow.** The table described the tests without naming them, and did not say that AC3 and AC4 worked before the change too. The profile asked for the second, but showed the first only in an example. It now asks for both next to each other.
- **The design agent wrote a local address as `localhost:5000`,** as it is now told to, and nothing was removed.

We closed #54 without merging it, so the bug remains (D-37).

**Third trial of the implementer (2027-01-01).** The same issue, #53, with the same approved design. This time `implement.yml` started the implementer, when the label `gate/design-approved` was set again. Claude Code set it at the project owner's request.

- **The start works.** The first attempt failed, because the token could only read agent tasks. The workflow said so on the issue, and no task was started. With write access, the workflow checked the gates and started the implementer within seconds.
- **The right agent and version ran.** GitHub's task data and the session's log both name `implementer`, and the branch began at the newest commit on `main`.
- **The result is as good as before.** Draft pull request #57 had the same changed line of code, 14 new test cases and one changed paragraph of documentation. 12 of the tests failed before the change for the right reason, and all passed after it. It took 8 minutes and about 20 AI credits. This time the table named the tests.
- **The pull request lost its link to the issue.** The implementer's last report said "Fixes #53", which criteria already worked, and that app launch and the live BankID service need a person. A last step, after the implementer had finished, wrote a shorter text without them. Without the link, merging does not close the issue. That step sees only the implementer's final answer, which was two sentences. The profile and the request from `implement.yml` now say that the final answer is the whole description. They are instructions, so the policy check in 6.4 must still block a PR without a link.
- **`implement.yml` would not have noticed the pull request.** It looks for one that says that it builds the issue. With the link gone, and the agent finished, setting the label again would have started the same work a second time. It now asks GitHub which pull requests all earlier tasks for the issue opened, and stops if one of them is still open.

We closed #57 without merging it (D-37).

Not tried yet: an issue that several pull requests share, high risk with a decision record, and an issue where the implementer should stop.

**Local trials of the acceptance reviewer (2027-01-02).** Claude Sonnet followed the skill on the files of two closed pull requests, with read access only. It was not told what we expected.

| | PR #57, complete | Old PR #14, incomplete |
|---|---|---|
| Requirement | Issue #53, 5 criteria | Issue #41, 8 criteria |
| Result | *Pass* on all 5 | *Not met* on 7, *pass* on 1 |
| Time | Less than a minute | Less than a minute |

- **It finds missing scope.** For PR #14 it says that step-up cannot be chosen in any of the three flows, that no rule stops a wrong combination, and that the result, messages and documentation are missing. The one criterion that passed says that nothing changes without step-up. It also noticed that the PR breaks the public API and does not follow the design. That design is only proposed, and since this trial the reviewer gets a design only if it is approved and unchanged.
- **The evidence can be followed.** We looked up every test it named for PR #57, and all of them exist.
- **The rules around the agent** were tested with simulated pull requests, and the part that collects the files also with PRs #14, #54 and #57.

Neither pull request names its issue, so the trials were told which one to use. On GitHub, both would get the answer that an issue is missing. Requirement and design for #41 were written after PR #14, so the trial shows what the reviewer finds and is no judgment of that work.

**First run of the acceptance reviewer on GitHub (2027-01-02).** A maintainer wrote `/acceptance` on PR #54, a closed pull request for issue #53.

- **The review was right.** All 5 criteria were *pass*, and we agree after reading the code. Every test it names exists. It also says that a person still has to check a second login in a browser.
- **The verdict was not saved.** The agent put its remarks below the table instead of in their own field. One of them mentioned a criterion, so our job took it for a row that it could not read, and stopped. Without that mention, the remarks would have been lost without a warning.
- **Fixed since.** Text below the table is now kept as remarks, and the agent is told which field to use. A row that cannot be read still stops the save. The output of this run gives the right comment when we repeat the last step locally.
- **Time and cost.** 5 minutes and about 20 AI credits, of which the safety check used less than 1.

**Exit:** facial recognition step-up is rebuilt through the whole process and replaces PR #14. The acceptance reviewer, run on the old PR #14, reports the missing criteria. In a test, a withdrawn gate, an outdated verdict and a freeze each block a PR that was green before, and a decision record PR can be merged with only Gate 1 approved. A high-risk PR that changes `src/` is blocked when there is no decision record for its issue or parent issue.

### Phase 4: Release and Gate 4

- [ ] Fix the preview package workflow
- [ ] Release workflow with protected environment, trusted publishing and immutable releases
- [ ] Release notes agent

**Exit:** a preview package is published from a merge, and a release has been rehearsed up to the approval step. Moving to upstream is its maintainers' decision. Before we propose it, the machine account must be in use (D-12), level 3 for docs must be reviewed (D-18), the solo period must be over (D-25), and a move checklist must exist: rulesets, labels, environments, secrets, machine account access and Code Quality are settings that do not follow along when code is merged (D-02).

### Phase 5: Learn and earn autonomy

- [ ] Gate guard workflow, and the comparison of fingerprints in the policy check (6.1, 6.4). Moved here from Phase 2 on 2026-12-30 by the project owner. Build it earlier if a second person starts to approve, or if the move to upstream comes first
- [ ] Context gardener, BankID watch, nightly failure analysis
- [ ] Demo site, step 1: checks from outside. Needs no access, so it can be moved to an earlier phase
- [ ] Demo site, step 2: fixed telemetry queries and analysis, after Q8 and S8
- [ ] Demo site, step 3: upgrade and follow-up after each release, after the move to upstream
- [ ] Weekly metrics report
- [ ] Automatic freeze when quality drops
- [ ] Evaluate CodeScene against what Code Quality has found and missed. Set it up if it adds enough (D-29, S2)
- [ ] Start the sampling log for changes that Copilot approved (8.1). Moved here from Phase 1 on 2026-12-30 by the project owner. Start it earlier if the move to upstream comes first, since that decision needs the results
- [ ] First review of autonomy levels, based on recorded verdicts
- [ ] Close this plan (D-27): write `docs/process.md`, a short description of how we work with the reasons for the decisions still in force. Mark this plan as finished, and point `AGENTS.md` and `docs/decisions/README.md` to the new document

**Exit:** four weekly reports with real data, one documented decision on whether to raise a level, and one issue that started from a demo site signal (a planned test counts) and reached Gate 1 without personal data in it. In a test, an unauthorized approval is reverted, and so are approvals after the requirement or the design comment is edited. An edited design blocks a PR that was green before.

### The showcase story

Facial recognition step-up is the pilot because we have a "before". The same feature was first built from a vague issue: narrow scope, rules not enforced, hidden breaking change. Rebuilding it through the gates shows what the process adds, with public evidence on both sides.

---

## 12. Open questions

| ID | Question | Our recommendation | Blocks |
|---|---|---|---|
| Q1 | Is the final showcase the fork or upstream? | **Answered 2026-12-29:** upstream, if its maintainers agree, after a pilot in the fork (D-02) | - |
| Q2 | Who arranges the machine account with a Copilot seat, and when? | Order it early; needed before the move to upstream (D-12) | Phase 4 |
| Q3 | How large is the maintainer team, and who approves agent PRs? | **Answered 2026-12-29:** three people, one of them second approver (D-24). Confirm with them before the solo period ends | - |
| Q4 | How are packages published to nuget.org today, and who owns that setup? | Replace with the workflow in 6.5 | Phase 4 |
| Q5 | What is the monthly budget for AI credits? | Set it after Phase 2, based on measured cost | Phase 3 |
| Q6 | Are the thresholds in 8.3 right? | Start with these; review after the first data | Phase 5 |
| Q7 | Should public contributors use the same process? | Yes for gates 1, 3 and 4; they may write code themselves | Phase 2 |
| Q8 | Do the demo site's owners agree to this use, to read access to telemetry, and to upgrades after each release? | Ask early; step 1 needs no access | Phase 5, steps 2 and 3 |
| Q9 | Which BankID environment does the demo site use, and what does its telemetry contain? | Confirm with the owners; use totals only whatever the answer | Phase 5, step 2 |
| Q10 | Which identity opens the PRs that workflow agents create: release notes (6.5) and rule proposals (section 4)? The built-in workflow token may not open PRs. | The machine account (D-12) or a small GitHub App. Do not turn the setting back on, since it would also let workflows approve PRs | Phase 4 |
| Q11 | Which rules apply to PRs without an issue: dependency updates, release notes and rule proposals? As written, the policy check would block them. | Give each its own row in the table in 6.4. They need no gates 1 and 2, but always a person's approval | Phase 3 |
| Q12 | What does Code Quality cost for this repo? | **Answered 2026-12-30:** nothing per person. GitHub states USD 0 per committer for public repos. AI findings are billed by use, so they stay off. The suggested fixes on PRs are billed by use as well, about one US cent each in our test, and we found no setting that turns off only those | - |

---

## 13. Sources

Read on 2026-12-29. GitHub's agent features change quickly, so check them again before implementing.

**GitHub agents**
- [Agentic Workflows generally available](https://github.blog/changelog/2026-10-28-github-agentic-workflows-generally-available/)
- gh-aw reference: [safe outputs](https://github.github.com/gh-aw/reference/safe-outputs/), [authentication](https://github.github.com/gh-aw/reference/auth/), [integrity filtering](https://github.github.com/gh-aw/reference/integrity/), [cost management](https://github.github.com/gh-aw/reference/cost-management/), [assigning Copilot](https://github.github.com/gh-aw/reference/copilot-cloud-agent/), [fork support](https://github.github.com/gh-aw/reference/fork-support/), [triggering CI](https://github.github.com/gh-aw/reference/triggering-ci/), [threat detection](https://github.github.com/gh-aw/reference/threat-detection/)
- [Copilot cloud agent: risks and mitigations](https://docs.github.com/en/copilot/concepts/agents/cloud-agent/risks-and-mitigations), [agent settings](https://docs.github.com/en/copilot/how-tos/use-copilot-agents/cloud-agent/configuring-agent-settings), [supported instruction files](https://docs.github.com/en/copilot/reference/custom-instructions-support), [custom agents](https://docs.github.com/en/copilot/reference/custom-agents-configuration)
- [Copilot approvals generally available](https://github.blog/changelog/2026-10-28-copilot-code-review-merge-with-confidence-with-max-and-approvals/), [configuring code review and approvals](https://docs.github.com/en/copilot/how-tos/copilot-on-github/set-up-copilot/configure-code-review)

**GitHub platform**
- [Ruleset rules](https://docs.github.com/en/repositories/configuring-branches-and-merges-in-your-repository/managing-rulesets/available-rules-for-rulesets), [environments](https://docs.github.com/en/actions/reference/workflows-and-actions/deployments-and-environments), [immutable releases](https://docs.github.com/en/code-security/concepts/supply-chain-security/immutable-releases)
- [Issue fields](https://docs.github.com/en/issues/tracking-your-work-with-issues/using-issues/managing-issue-fields-in-your-organization), [issue forms](https://docs.github.com/en/communities/using-templates-to-encourage-useful-issues-and-pull-requests/syntax-for-issue-forms), [workflow events](https://docs.github.com/en/actions/reference/workflows-and-actions/events-that-trigger-workflows)
- [Code Quality](https://docs.github.com/en/code-security/concepts/about-code-quality), [what blocks a PR](https://docs.github.com/en/code-security/how-tos/maintain-quality-code/unblock-your-pr), [code coverage](https://docs.github.com/en/code-security/how-tos/maintain-quality-code/set-up-code-coverage), [its billing](https://docs.github.com/en/billing/concepts/product-billing/github-code-quality) and [its price](https://github.com/features/code-quality)

**Demo site and Azure**
- [Demo site](https://demo.activelogin.net) and its [device detection page](https://demo.activelogin.net/Debugger/Info)
- Upstream reports reproduced there: [#508](https://github.com/ActiveLogin/ActiveLogin.Authentication/issues/508), [#533](https://github.com/ActiveLogin/ActiveLogin.Authentication/issues/533), [#543](https://github.com/ActiveLogin/ActiveLogin.Authentication/issues/543)
- [Azure SRE Agent](https://azure.microsoft.com/en-us/products/sre-agent) and its [FAQ](https://learn.microsoft.com/en-us/azure/sre-agent/faq) (search summary only, not read in full), [Azure sign-in from GitHub Actions without a stored key](https://learn.microsoft.com/en-us/azure/app-service/deploy-github-actions)

**Other**
- NuGet: [trusted publishing](https://learn.microsoft.com/nuget/nuget-org/trusted-publishing), [shorter API key lifetime](https://devblogs.microsoft.com/dotnet/strengthening-nuget-supply-chain-security-reducing-api-key-lifetime/)
- CodeScene: [free for open source](https://codescene.com/community-edition), [language support](https://codescene.io/docs/usage/language-support.html), [MCP server](https://github.com/codescene-oss/codescene-mcp-server)
- Anthropic: [The path to an AI-native SDLC](https://claude.com/resources/articles/the-path-to-an-ai-native-sdlc-where-and-how-to-start)
