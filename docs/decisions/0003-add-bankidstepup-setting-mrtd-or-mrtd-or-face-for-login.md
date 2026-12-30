# 0003 Add BankIdStepUp setting (mrtd, or mrtd or face) for login, signing and payment

| | |
|---|---|
| Status | Accepted |
| Decided | 2026-12-30 |
| Issue | [#36](https://github.com/ActiveSolution/ActiveLogin.Authentication/issues/36) |

## Background

Applications can require MRTD with `BankIdRequireMrtd`, but cannot ask for facial recognition or read the result ([issue #36](https://github.com/ActiveSolution/ActiveLogin.Authentication/issues/36)). BankID's `requirement.stepUp` takes `mrtd` alone or `mrtd` with `face`, never `face` alone, and cannot be combined with `requirement.mrtd` (`bankid-openapi.yaml`, `requirement.stepUp`). The change touches public types with public constructors and protected UI options and state, so it must be additive and must keep `BankIdDataSerializer.FormatVersion` (11) unchanged ([guardrails](https://github.com/ActiveSolution/ActiveLogin.Authentication/blob/main/docs/context/guardrails.md)).

## Decision

- Add a public flags enum in `Core` (`BankIdStepUpMethods`: `None`, `Mrtd`, `Face`) and a new setting `BankIdStepUp` next to `BankIdRequireMrtd`. It is a general option for login, signing and payment, and a per-order value (nullable) in `BankIdAuthRequirements`, `BankIdSignProperties`, `BankIdPaymentProperties`. A per-order value, including `None`, replaces the general value completely. `BankIdRequireMrtd` is unchanged. A flags enum is used so that `Face` alone and `Mrtd` + `BankIdRequireMrtd` can be expressed and then rejected (AC3).
- Enforce the rule once, in `BankIdFlowService`, which every flow passes before BankID is called. `Face` alone, or any step-up together with `RequireMrtd == true`, throws `InvalidOperationException` with a message that names the rule (no order data in the message).
- No existing public constructor or interface changes. New data goes in new init/get properties and new constructor overloads (see Design). The result is `StepUp.Face` (bool) next to `Mrtd`. No claim is added.
- Protected data: the new value is appended at the end of the UI options, sign state, payment state and UI result. The readers use the new value only if bytes remain; otherwise they use "not used". `FormatVersion` stays 11.
- When a step-up is requested, `Requirement.Mrtd` is sent as `null` (omitted). Today every request carries `"mrtd": false`, because the flow passes a non-null bool. When step-up is not used the request stays byte-for-byte the same (AC4).
- The simulated client completes with `mrtd` by default, and with `face` when the new `CompleteStepUpWithFace` setting is on.

## Alternatives

- **Enum with only `Mrtd` and `MrtdOrFace`:** impossible states, but then AC3's "face alone" cannot be expressed, and nothing could be rejected.
- **Add `stepUp` as an optional parameter to the constructors of `Requirement`, `BankIdFlowOptions`, `BankIdUiOptions`, `BankIdUiResult`:** breaks compiled applications ([guardrails §3](https://github.com/ActiveSolution/ActiveLogin.Authentication/blob/main/docs/context/guardrails.md)).
- **Raise `FormatVersion`:** simplest for the serializers, but gives every returning user a new device identifier.
- **Add a claim for the face result:** not asked for; a new claim is a behaviour change for every application.

## Consequences

- Applications can require identity confirmation with a choice of ID document or face, and read the outcome in `CompletionData.StepUp.Face`.
- During a rolling deploy an old instance reading a cookie from a new instance ignores the trailing value, so the order is created without step-up. Accepted, since the value is short-lived.
- The rule fails when the order starts (`Initialize`), not when the sign or login is initiated. The application sees a normal unhandled exception on that request.
- **Facts a person must check before release:** (1) BankID accepts the request when `mrtd` is omitted and `stepUp` is present (the API text says they cannot be combined, so omission is the safe reading, but the test environment must confirm it). (2) The texts of RFA24 to RFA30 in English and Swedish. They are not in this repository or in `bankid-openapi.yaml`, only the numbers are. A maintainer must copy them from BankID's published user message guidelines before step 5. The other steps do not depend on them.

## Design

- **Affected packages:** `Api` (request and result models, hint codes, message mapping, simulated client), `Core` (enum, flow options, rule, texts, simulated options), `AspNetCore` (options, properties, UI options, state and result serialization, controllers, services, handler). No change to `AzureMonitor`, `QRCoder`, `UAParser`, `AzureKeyVault`.
- **Changes to the public API (all additions):**

```csharp
// Core
[Flags] public enum BankIdStepUpMethods { None = 0, Mrtd = 1, Face = 2 }

BankIdAuthRequirements.StepUp { get; set; }            // BankIdStepUpMethods?
BankIdSignData.StepUp / BankIdPaymentData.StepUp { get; set; }   // BankIdStepUpMethods?
BankIdFlowOptions.StepUp { get; init; }                // BankIdStepUpMethods, default None
BankIdSimulatedEnvironmentOptions.CompleteStepUpWithFace { get; set; }  // bool

// AspNetCore
BankIdAuthOptions.BankIdStepUp / BankIdSignOptions.BankIdStepUp / BankIdPaymentOptions.BankIdStepUp { get; set; } // BankIdStepUpMethods
BankIdSignProperties.StepUp / BankIdPaymentProperties.StepUp { get; set; }  // BankIdStepUpMethods?
BankIdUiOptions.StepUp { get; init; }                  // BankIdStepUpMethods
BankIdUiResult.FaceVerified { get; init; }             // bool

// Api (netstandard2.0, so no init)
public Requirement(List<string>? certificatePolicies, bool? pinCode, bool? mrtd, string? personalNumber, CardReader? cardReader, List<string>? stepUp)
    : this(certificatePolicies, pinCode, mrtd, personalNumber, cardReader);
[JsonPropertyName("stepUp"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
public List<string>? StepUp { get; }                   // "mrtd" / "face"

[JsonConstructor] public StepUp(bool mrtd, bool face);  // existing StepUp(bool mrtd) stays
public bool Face { get; }
BankIdSimulatedAppApiClient.CompleteStepUpWithFace { get; set; }
CollectHintCode: UserStepUp, UserFace, MrtdVerificationFailed, FacialRecognitionFailed, NfcNotSupportedByDevice, MultipleBankIdsOnDevice, StepUpFailed  // appended after TransactionRiskBlocked
MessageShortName: RFA24 to RFA30                       // appended after RFA23
```

  `[JsonConstructor]` is required because `System.Text.Json` cannot choose between two constructors. A missing `face` in the response reads as `false`.
- **Security:** No change to certificate validation, TLS, antiforgery, cookie flags or data protection. Values stay inside the encrypted cookies. `FormatVersion` is not raised. The exception message and the `face` result carry no personal data, and nothing new is logged or sent to events.
- **Documentation:** `docs/articles/bankid.md` (AC9): the setting for login, signing and payment, the per-order replacement rule, and that `face` alone is rejected. A separate pull request updates `docs/context/domain/bankid.md`, which says that `stepUp` and RFA24 to RFA30 are not supported.

### Steps

1. **Api models:** `Requirement.StepUp` overload, `StepUp.Face` with `[JsonConstructor]`. (AC1, AC6, AC4)
2. **Core flow and rule:** `BankIdStepUpMethods`, `StepUp` on `BankIdFlowOptions`, `BankIdAuthRequirements`, `BankIdSignData`, `BankIdPaymentData`; one helper in `BankIdFlowService` used by `GetAuthRequest`, `GetSignRequest`, `GetPaymentRequest` that resolves per-order or general, enforces the rule, and builds `stepUp` (and passes `mrtd: null` when used). (AC1, AC2, AC3, AC4)
3. **AspNetCore settings and protected data:** `BankIdStepUp` on the three options classes, `StepUp` on sign and payment properties, `BankIdUiOptions.StepUp`, `ToBankIdFlowOptions`, `BankIdAuthHandler`, `BankIdSignService`, `BankIdPaymentService`, the two sign and payment controllers, and the appended, end-of-stream-guarded fields in `BankIdUiOptionsSerializer` and `BankIdUiStateSerializer`. (AC1, AC2, AC7)
4. **Result:** `BankIdUiResult.FaceVerified`, `BankIdUiResultSerializer` (guarded read), `BankIdUiApiControllerBase.ConstructProtectedUiResult`, `ParseStepUp`. (AC6)
5. **Hint codes and texts:** enum values, `MessageShortName`, mappings in `BankIdRecommendedUserMessage` (pending `userFace` RFA24, `userStepUp` RFA25; failed RFA26 to RFA30), English and Swedish text in `BankIdUserMessageLocalizer`. **Blocked until a maintainer supplies the texts.** (AC5)
6. **Simulated environment:** `CompleteStepUpWithFace` on the client and in `BankIdSimulatedEnvironmentOptions` (wired in `UseSimulatedEnvironment(Action<...>)`), step-up result in `GetCompletionData`. (AC8)
7. **User documentation** in `docs/articles/bankid.md`. (AC9)
8. **Separate pull request:** update `docs/context/domain/bankid.md` ("Hint codes and messages", "Requirements on an order").

### Tests

| AC | Test |
|---|---|
| AC1 | `Core.Test` (new `BankIdFlowService_Tests`, Moq on `IBankIdAppApiClient`): for login, signing and payment, `Mrtd` combined with `Face` sends `stepUp` `["mrtd","face"]`, `Mrtd` sends `["mrtd"]`, and `mrtd` is omitted. `Api.Test` `BankIdAppApiClient_Tests`: JSON of `Requirement` with `stepUp`. |
| AC2 | `Core.Test`: per-order value replaces the general one (including per-order `None` over a general `Mrtd`), and null uses the general one, in all three flows. `AspNetCore.Test`: per-order value in `BankIdSignProperties` and `BankIdPaymentProperties` reaches the request through the state cookie. |
| AC3 | `Core.Test`: `Face` alone, and `Mrtd` with `RequireMrtd = true`, in all three flows, throw `InvalidOperationException` whose message names the rule, and the API client mock is never called. |
| AC4 | `Core.Test` and `Api.Test`: with no step-up the JSON has no `stepUp` and still has `"mrtd": false` as before (all three request types). |
| AC5 | `Api.Test` `BankIdRecommendedUserMessage_CollectResponse_Tests`: each of the seven hint codes maps to RFA24 to RFA30, and none to RFA21 or RFA22. `Core.Test`: the localizer returns a non-empty English and Swedish text for each of RFA24 to RFA30 and none equals the RFA21 or RFA22 text. Texts must match BankID's wording; a person checks that against BankID's guidelines. |
| AC6 | `Api.Test`: collect JSON `{"stepUp":{"face":true}}` and `{"stepUp":{"mrtd":true}}` parse to `Face` and `Mrtd`. `AspNetCore.Test`: `BankIdUiResult` with `FaceVerified` round-trips through `BankIdUiResultSerializer` and appears in `GetCompletionData().StepUp.Face`; `Mrtd` is unchanged. |
| AC7 | `AspNetCore.Test`: byte arrays written in the old layout (no trailing value) for UI options, sign state and payment state deserialize and give `StepUp == None` / null; new layout round-trips. The old layout bytes are built in the test by writing the current format without the last field. |
| AC8 | `Api.Test` `BankIdSimulatedAppApiClient_Tests`: with `stepUp` `["mrtd","face"]` the completion data has `Mrtd` true and `Face` false, and with `CompleteStepUpWithFace` it has `Face` true and `Mrtd` false. `Core.Test` `BankIdBuilder_Tests`: the option reaches the registered client. `Browser.Test` (`Flow_Tests`, simulated, no phone): one case for each flow that the order completes with the step-up setting on. |
| AC9 | Review of `docs/articles/bankid.md` by a person. No automated test. |

Not tested here: that BankID accepts the request without `mrtd` and with `stepUp`, and that the app shows the new messages. A person must check both against BankID's test environment and a real phone.
