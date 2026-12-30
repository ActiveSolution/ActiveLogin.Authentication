# Engineering guidelines

How code is written, tested and finished here. If a rule can be a compiler setting, an analyzer or a test, make it that instead of adding it to this page.

## Build

- The .NET SDK version is in `global.json`. The packages target .NET 10, except `Api`, which targets .NET Standard 2.0.
- Shared settings are in `src/Directory.Build.props` and `test/Directory.Build.props`. Do not repeat them in a project file.
- Warnings are errors and nullable reference types are on in `src/`. Do not silence a warning with `!`, `#pragma` or `NoWarn` to get past it. If you have to, explain why in a comment.
- The browser client is compiled during the normal build. You do not need Node.js.

## Code

`.editorconfig` has the formatting rules. In addition:

- One public type per file, named after the type. Use file-scoped namespaces that match the folder.
- Public types start with `BankId` or `IBankId`. Models in `Api/Models` are the exception: they are named after BankID's own API. Make new types `internal` unless an application needs them, since everything public is hard to change later.
- Give new public members an XML comment that says what they do for the application developer.
- Take dependencies through the constructor and register the default in the matching `Add...` method. Use `IBankIdFlowSystemClock` or `TimeProvider` for time, never `DateTime.Now`.
- Use `ConfigureAwait(false)` in `Api`. The other packages run in ASP.NET Core and do not need it.
- Comments explain why. Much in this code depends on how phones and browsers behave, and a comment is the only trace of it. Keep those comments when you move code.
- Texts that end users see exist in English and Swedish. Buttons and headings go in both resource files with the same keys, and BankID's status messages in `BankIdUserMessageStringLocalizer`.

## Tests

The tests use xUnit v3 on Microsoft.Testing.Platform, and Moq.

```console
pwsh ./build/verify.ps1 -Level 1
dotnet test --project test/ActiveLogin.Authentication.BankId.Core.Test/ActiveLogin.Authentication.BankId.Core.Test.csproj
```

- Every change in behaviour has a test that fails without it. For a bug, write that test first.
- Test through public behaviour: the JSON sent to BankID, the HTTP response or the resulting claims, not private methods.
- Name the file after the class, with `_Tests`. Test names are words separated by underscores that state the condition and the expected result.
- A change to a shared part of the flows is tested for login, signing and payment.
- Tests never call BankID or any other network address. Use the simulated client or a mocked `HttpMessageHandler`.
- Use made-up data only. See [guardrails](guardrails.md#1-personal-data-and-secrets).
- If a test fails only sometimes, find out why. Do not add a wait or a retry to hide it.

**Good examples to follow**

| For | Look at |
|---|---|
| A pure function checked against BankID's examples | [`BankIdQrCodeContentGenerator_Tests`](../../test/ActiveLogin.Authentication.BankId.Core.Test/Qr/BankIdQrCodeContentGenerator_Tests.cs) |
| What is sent to BankID and how answers are read | [`BankIdAppApiClient_Tests`](../../test/ActiveLogin.Authentication.BankId.Api.Test/BankIdAppApiClient_Tests.cs) |
| Many combinations of device and browser | [`BankIdLauncher_Tests`](../../test/ActiveLogin.Authentication.BankId.Core.Test/BankIdLauncher_Tests.cs) |
| Pages and calls in a test server | [`BankId_UiAuth_Tests`](../../test/ActiveLogin.Authentication.BankId.AspNetCore.Test/BankId_UiAuth_Tests.cs) |
| A whole flow in a browser | [`Flow_Tests`](../../test/ActiveLogin.Authentication.BankId.Browser.Test/Flow_Tests.cs) |
| Unreadable cookies | [`BankIdDeviceDataCookieRecovery_Tests`](../../test/ActiveLogin.Authentication.BankId.AspNetCore.Test/UserContext/Device/Resolvers/BankIdDeviceDataCookieRecovery_Tests.cs) |

**Browser tests**

They run the MVC sample with simulated BankID in headless Chromium, and are the only tests of the browser client. `verify.ps1` runs them at level 3. You can also run them from the test explorer in your editor, or alone:

```console
dotnet test --project test/ActiveLogin.Authentication.BankId.Browser.Test/ActiveLogin.Authentication.BankId.Browser.Test.csproj
```

The first run downloads the browser. On Linux, first run `pwsh ./build/install-browser.ps1` once, since the browser also needs system packages. To leave these tests out when you run the whole solution, add `-p:SkipBrowserTests=true`.

- Put what must work in every flow in `Flow_Tests`. It runs for login, signing and payment.
- `OrderScript` decides what BankID answers. Each test has its own server.
- They take longer than unit tests. Use them for what needs a browser, and unit tests for the rest.
- A failed test saves a trace with screenshots and network calls in `traces`, next to the built test project. The `Build` workflow uploads it.
- They do not cover opening the BankID app, returning from it on a phone, or browsers other than Chromium. If you change that code, say in the pull request that a person has to check it.

## Documentation

- `docs/articles/bankid.md` is for developers who use the packages. Update it when they will notice the change.
- `docs/context/` is for those who work in this repository. Update it when a rule or a structure described there changes.
- `README.md` in each package is shown on nuget.org.
- Code in documentation must compile and run. Try it before you write it.

## Definition of done

- [ ] `pwsh ./build/verify.ps1` passes
- [ ] Each acceptance criterion is met, and the pull request says how it was verified
- [ ] New behaviour has tests, for all flows it affects
- [ ] No break in the public API, or an approved one with an entry in `BREAKINGCHANGES.md`
- [ ] User documentation and context documents are updated where they are affected
- [ ] The pull request states what could not be verified, such as opening the app on a phone
- [ ] Nothing in the diff is unrelated to the purpose
