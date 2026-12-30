# Architecture

How the packages fit together and where a change belongs. The published article [bankid-architechture.md](../articles/bankid-architechture.md) has flow diagrams for login and signing.

## Packages

```mermaid
flowchart TD
    AspNetCore --> Core
    AspNetCore --> Api
    AzureKeyVault --> Core
    AzureMonitor --> Core
    QRCoder --> Core
    UAParser --> Core
    Core --> Api
```

All names start with `ActiveLogin.Authentication.BankId.`

| Package | Target | Responsibility | Must not contain |
|---|---|---|---|
| `Api` | .NET Standard 2.0, strong named | Calls to BankID's REST APIs, request and response models, user message selection, simulated clients | Anything from ASP.NET Core or newer .NET APIs |
| `Core` | .NET 10 | The order flow, certificates, environments, QR content, app launch, device detection, events | HTTP requests from users, cookies, views |
| `AspNetCore` | .NET 10 | Login handler, sign and payment services, controllers, views, cookies, data protection, browser client | Calls to BankID that bypass `Core` |
| `AzureKeyVault` | .NET 10 | Loads the client certificate from Azure Key Vault | |
| `AzureMonitor` | .NET 10 | Sends events to Application Insights | |
| `QRCoder` | .NET 10 | Draws QR codes with the QRCoder library | |
| `UAParser` | .NET 10 | Device detection with the UAParser library | |

Two consequences:

- **`Api` must keep working on .NET Framework.** That is why it targets .NET Standard 2.0 and is strong named. `ConfigureAwait(false)` and older APIs in it are deliberate.
- **A new third-party library belongs in a package of its own** that depends on `Core`, as the last four do. Then only the applications that need it get it.

## The three flows

Login, signing and payment share almost everything. They differ in how an application starts them and gets the result.

| | Login | Signing | Payment |
|---|---|---|---|
| Registered with | `AddBankIdAuth` | `AddBankIdSign` | `AddBankIdPayment` |
| Started by | An ASP.NET Core challenge | `IBankIdSignService.InitiateSignAsync` | `IBankIdPaymentService.InitiatePaymentAsync` |
| Result from | `BankIdAuthHandler`, as an authentication ticket | `GetSignResultAsync` | `GetPaymentResultAsync` |
| Order created by | `InitializeAuth` | `InitializeSign` | `InitializePayment` |

What happens in each of them:

1. The start method stores the state and the UI options in two encrypted cookies and redirects to the `Init` page.
2. The page loads `activelogin-main.ts`, which calls `Initialize`. `BankIdFlowService` creates the order at BankID.
3. *Same device:* the browser opens the BankID app. *Other device:* the page shows a QR code and asks for a new one every second.
4. The browser calls `Status` about every two seconds, and `BankIdFlowService.Collect` asks BankID.
5. When the order is complete, the result is encrypted and posted to the callback, which checks the state cookie and the antiforgery token before it accepts the result.

**When you change one flow, check the other two.** `BankIdFlowService`, the controllers and the options classes have parallel code for each of them. A change made in only one place is a common mistake.

## Where things are

| To change | Look in |
|---|---|
| Fields sent to BankID | `Api/Models`, then the three `Get...Request` methods in `Core/Flow/BankIdFlowService.cs` |
| A setting for application developers | `BankIdAuthOptions`, `BankIdSignOptions`, `BankIdPaymentOptions`, then `BankIdUiOptions`, its serializer and `BankIdFlowOptions` |
| Status messages to end users | `Api/UserMessage` for which message, `BankIdUserMessageStringLocalizer` in `Core/UserMessage` for the text in English and Swedish. Buttons and headings are in `AspNetCore/Resources/*.resx` |
| How the BankID app is opened | `Core/Launcher` |
| QR content | `Core/Qr` |
| Events and logging | `Core/Events` |
| Certificates and environments | `Core/BankIdCertificates.cs`, `Core/IBankIdBuilderExtensions.cs`, `Core/BankIdResources` |
| Claims | `AspNetCore/ClaimsTransformation` |
| The page and its script | `AspNetCore/Areas/ActiveLogin/Views`, `AspNetCore/Client/activelogin-main.ts` |

`wwwroot/activelogin-main.js` is generated from the TypeScript file during the build and is not in Git. Edit only the TypeScript file.

A new setting often touches the full chain: options, UI options, serializer, flow options, request, tests for all three flows, and user documentation. UI options travel in an encrypted cookie, so a new field also changes the format of protected data. See [guardrails](guardrails.md#3-public-api).

## Extension points

Applications replace or add to our behaviour through public interfaces. Changing one of them is a break for everyone who implements it.

| Interface | Used for |
|---|---|
| `IBankIdClaimsTransformer` | Adding claims |
| `IBankIdEventListener` | Reacting to events |
| `IBankIdResultStore` | Storing completed orders |
| `IBankIdAuthRequestUserDataResolver`, `IBankIdAuthRequestRequirementsResolver` | Setting text and requirements for each login |
| `IBankIdEndUserIpResolver` | Finding the user's IP address behind a proxy |
| `IBankIdEndUserDeviceDataResolver` and its factory | Device data for risk indication |
| `IBankIdLauncherCustomBrowser` | Returning to a custom browser or app |
| `IBankIdQrCodeGenerator` | Drawing QR codes |
| `IBankIdSupportedDeviceDetector` | Device detection |
| `IBankIdInvalidStateHandler` | Missing or invalid state cookie |

### Registration order

Each `Add...` method registers its defaults first and then runs the application's own configuration. For a service with a single implementation the last registration wins, so the application's choice replaces the default. Listeners, result stores, claims transformers and custom browsers are lists, and all of them are used. Keep that order when you add a default.

**Known problem.** `AddBankIdAuth`, `AddBankIdSign` and `AddBankIdPayment` each register the shared defaults in `BankIdCommonConfiguration` again. When they are called after `AddBankId`, which is the usual order, they replace what the application set up there with `UseDeviceData`. An application that configures device data for a mobile app then sends web data instead. Until this is fixed, do not add settings to `AddBankId` for services that `BankIdCommonConfiguration` registers.

## Environments

| Environment | Method | Needs |
|---|---|---|
| Simulated | `UseSimulatedEnvironment` | Nothing. In memory, for development and tests |
| Test | `UseTestEnvironment` | Network access to BankID, and a test BankID in the app. The test certificate is included |
| Production | `UseProductionEnvironment` | An agreement and a client certificate |

Agents and automated tests use the simulated environment only. Its limits are described in the [BankID domain document](domain/bankid.md#the-simulated-environment).
