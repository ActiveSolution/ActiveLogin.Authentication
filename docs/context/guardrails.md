# Guardrails

What must not happen in this repository, and why. These rules apply to people and agents. A rule changes through a pull request that a maintainer approves, never as a side effect of another change.

## 1. Personal data and secrets

**Do not add anything that writes these values to logs, telemetry, exception messages, URLs, tests or documentation:**

- personal identity numbers, names, IP addresses and device identifiers
- `autoStartToken`, `qrStartToken`, `qrStartSecret`, signatures and OCSP responses
- client certificates, private keys and connection strings

**What the code does today.** Know this before you change it:

| Component | Active by default | What it writes |
|---|---|---|
| `BankIdLoggerEventListener` | Yes | Order references at `Information` and `Error`. Personal identity numbers, names, signatures and OCSP responses at `Trace` only |
| `BankIdResultTraceLoggerStore` | Yes | The completed order, including personal data, at `Trace` only |
| `BankIdDebugEventListener` | No | Whole events, including personal data, at `Debug` |
| `BankIdApplicationInsightsEventListener` | No | Order references, date of birth, age, gender and the detected device by default. Identity number, names, IP address and hardware ID only when switched on |

So:

- Never move personal data to a level above `Trace` in the first two components.
- Never switch on one more option in `ApplicationInsightsBankIdEventListenerOptions` by default.
- Order references are logged on purpose, so that a failed login can be traced. Do not log them in new places without a decision by a maintainer.
- A new event or a new property on an event reaches every listener, including listeners written by users of the packages. Treat it as new logging.

Use the test identities that already exist in the code, such as the default person in `BankIdSimulatedAppApiClient`. Never use a real person's data.

## 2. Security controls

Do not remove, bypass or loosen any of these, not even in a sample or temporarily:

| Control | Where |
|---|---|
| TLS 1.2 and 1.3 only | `BankIdBuilder` in `Core` |
| BankID's server certificate is checked against BankID's own root, and any name mismatch is rejected | `X509CertificateChainValidator` in `Core` |
| `ValidateAntiForgeryToken` on every UI API call, and antiforgery validation when the result is posted back | `Controllers` and the `Auth`, `Sign` and `Payment` folders in `AspNetCore` |
| State, options, order reference, QR state and result are encrypted before they leave the server | `DataProtection` in `AspNetCore` |
| `returnUrl` must be a local URL | `BankIdUiControllerBase`, `BankIdUiApiControllerBase` |
| Cookies are `HttpOnly`, `SameSite=Lax` and follow the security of the request | `BankIdAuthOptions`, `BankIdSignOptions`, `BankIdPaymentOptions`, `BankIdUiOptionsCookieManager`, `BankIdEndUserWebDeviceDataResolverBase` |
| `qrStartSecret` never reaches the browser unencrypted | `BankIdQrStartStateProtector` |

A change that touches one of these areas is high risk, even when the change looks small.

If you find what might be a vulnerability, do not describe it in an issue, pull request or commit. Follow [SECURITY.md](../../SECURITY.md).

## 3. Public API

The packages are used by applications we cannot see. A break costs every one of them.

**These are breaks:**

- removing, renaming or changing the signature of a public or protected member
- **adding an optional parameter to a public constructor or method.** The code still compiles, but applications that are already compiled fail when they run
- adding a member to a public interface. Applications implement many of ours
- adding a constructor parameter to a public class, including classes that are normally created by dependency injection

Add an overload that calls the existing one instead.

`verify.ps1` and the `Build` workflow find most of these with .NET package validation. **They cannot find changes in behaviour**, so check these yourself:

- default values of options, scheme names, callback paths, cookie names and claim types
- which services are registered by default, and in which order
- event IDs, event names and telemetry property names, which people build dashboards on
- the format of protected data. `BankIdDataSerializer.FormatVersion` covers all of it, including the device cookie, which lives for a year. Raising it gives every returning user a new device identifier, which can affect BankID's risk indication

An intended break needs a maintainer's decision first, then an entry in [BREAKINGCHANGES.md](../../BREAKINGCHANGES.md) and a committed `CompatibilitySuppressions.xml`. Adding that file without a decision is the same as switching off the check.

## 4. Dependencies

Do not add, remove or upgrade a package, a GitHub Action or the .NET SDK without a maintainer's decision. Every dependency in `src/` also becomes a dependency of the applications that use us. Major upgrades can break them, as the move to Application Insights 3.x did.

## 5. Changes that need a real device

Agents and CI cannot check that the BankID app opens and returns correctly. Changes to these need a person with real phones, and the label `needs-device-check`:

- `src/**/Launcher/**` and `src/**/SupportedDevice/**`
- `src/ActiveLogin.Authentication.BankId.UAParser/**`
- launch and resume logic in `Client/activelogin-main.ts`
- how return URLs are built

The browser-specific rules in `BankIdLauncher` come from tests on real phones. Do not simplify them because they look odd.

## 6. The process itself

- Do not enable or run the `Release` workflow. It is switched off in the fork on purpose.
- Do not change workflows, rulesets, `build/`, `AGENTS.md` or `docs/context/` as part of another change.
- Do not approve or merge your own work.
