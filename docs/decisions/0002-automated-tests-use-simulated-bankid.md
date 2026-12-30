# 0002 Automated tests use simulated BankID only

| | |
|---|---|
| Status | Accepted. Unit tests follow it. The browser tests are not built yet |
| Decided | 2026-12-29 |

## Background

A real BankID login needs a client certificate, a phone and a person. The library already has a simulated environment that runs through the same steps in memory.

## Decision

Tests that run automatically never call BankID. Browser tests, written with Playwright, use the sample application with the simulated environment. People check what it cannot show, such as opening the app on a phone.

## Alternatives

- **BankID's test environment in the build:** closer to reality, but the build would depend on an external service, and someone must still approve each login in the app.
- **Unit tests only:** would miss errors between the browser, the server and the cookies.

## Consequences

- Anyone can run all tests, also agents and contributors without a certificate.
- Passing tests do not prove that the real service accepts our requests. The [BankID domain](../context/domain/bankid.md#the-simulated-environment) document lists the differences.
- Changes to app launch need a [check on real devices](../context/guardrails.md#5-changes-that-need-a-real-device).
