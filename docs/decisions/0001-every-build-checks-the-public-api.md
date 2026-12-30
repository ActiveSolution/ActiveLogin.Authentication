# 0001 Every build checks the public API

| | |
|---|---|
| Status | Accepted |
| Decided | 2026-12-29 |

## Background

Applications depend on our public types. In [pull request #14](https://github.com/ActiveSolution/ActiveLogin.Authentication/pull/14) an agent added an optional parameter to a public constructor. That removes the old constructor for applications that are already compiled. All unit tests passed and the reviews missed it.

## Decision

.NET's built-in package validation compares every package with the last release. It runs in `build/verify.ps1` and in the `Build` workflow, which must pass before a merge. An intended break needs a maintainer's decision, an entry in `BREAKINGCHANGES.md` and a committed `CompatibilitySuppressions.xml`.

## Alternatives

- **Files that list the public API, checked by an analyzer:** shows additions too, but every change to the API means updating them.
- **Rely on review:** already failed once.

## Consequences

- A break is found within minutes, by the agent that made it.
- After each release, `PackageValidationBaselineVersion` in `src/Directory.Build.props` must be raised.
- Only signatures are compared. Changed default values, cookie names and other behaviour still need a person. See the [guardrails](../context/guardrails.md#3-public-api).
