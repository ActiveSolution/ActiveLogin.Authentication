# BankID domain

What you need to know about BankID to change this code safely. It describes BankID's rules and how our code follows them. For how to use the packages, see the [user documentation](../../articles/bankid.md).

BankID's own documentation is the source of truth. Facts about BankID below were checked against it on 2026-12-29. Check again before you build on them, since BankID adds things without a new API version.

## Words

| Word | Meaning |
|---|---|
| Relying party (RP) | The organisation that uses BankID in its service. Here: the application that uses our packages |
| Order | One request to identify, sign or approve a payment. It has one user and one result |
| `orderRef` | The ID of an order, used to collect or cancel it |
| `autoStartToken` | Opens the BankID app with the right order on the same device |
| `qrStartToken`, `qrStartSecret` | Used to calculate the QR code |
| Hint code | The reason for the current status of an order |
| RFA | BankID's numbered texts to show the user, such as RFA1 |
| Same device | The BankID app is on the device where the user is browsing |
| Other device | The user browses on one device and scans a QR code with another |
| Personal identity number | The Swedish *personnummer*. BankID calls it `personalNumber`. Personal data |
| MRTD | Passport or national ID card with a chip that the app can read |
| Step-up | An extra identity check with an ID document or facial recognition |
| Certificate policy | A code that limits which kind of BankID may be used, for example only Mobile BankID |

## API versions

`BankIdUrls` sets the versions: 6.0 for the app API and 1 for the API that verifies digital ID cards. Every call is an HTTP POST and needs a client certificate that BankID accepts.

Our app API client supports `auth`, `sign`, `payment`, `phone/auth`, `phone/sign`, `collect` and `cancel`. BankID also has `payment/bulk`, `phone/payment`, `phone/payment/bulk` and `other/payment`, which we do not support.

## The life of an order

1. The server creates an order and gets `orderRef`, `autoStartToken`, `qrStartToken` and `qrStartSecret`.
2. The user opens the app, by a link on the same device or by scanning a QR code.
3. The server calls `collect` every two seconds while the status is `pending`.
4. The order ends as `complete`, with the user's data, or `failed`.

Rules to keep:

- **Never collect an order again after `complete` or `failed`.** BankID answers with an error. This is why the browser client retries other calls after an HTTP error but not `Status`.
- **An order that nobody opens is valid for 30 seconds.** It then fails with `startFailed`, and `BankIdFlowService` tells the browser client to create a new order. That is why a QR code appears to live longer. It gives up after five such retries in a row, but the client resets the count each time an order is reported as `pending`.
- **`cancelled` and `userCancel` are different.** The first can also mean that a new order was started for the same person. The second means that the user cancelled.
- **`endUserIp` must be the user's address**, not that of a proxy. BankID uses it to judge risk.

## Hint codes and messages

`CollectHintCode` lists the codes we know. `BankIdRecommendedUserMessage` maps status, hint code, device and flow to an RFA message. The texts, in English and Swedish, are in `BankIdUserMessageStringLocalizer` in `Core`.

BankID may add hint codes at any time, so **an unknown code must never be treated as an error in itself.** The converters turn it into `Unknown`. A pending order then shows RFA21 and continues, and a failed order shows RFA22.

These codes are in BankID's documentation but not in `CollectHintCode`, so today they are handled as `Unknown`:

| Status | Codes |
|---|---|
| Pending | `processing`, `userStepUp`, `userFace` |
| Failed | `mrtdVerificationFailed`, `facialRecognitionFailed`, `nfcNotSupportedByDevice`, `multipleBankIdsOnDevice`, `stepUpFailed` |

The user gets a general text instead of BankID's specific one (RFA24 to RFA30). To add a code: the enum, the mapping, both text files, the simulated client if it applies, and tests.

## QR codes

The content is `bankid.<qrStartToken>.<seconds>.<code>`, where the code is an HMAC-SHA256 of the number of seconds, with `qrStartSecret` as the key. The seconds count from when the order was created.

- The code changes every second. Never calculate codes in advance.
- **`qrStartSecret` must stay on the server.** We send it to the browser only in encrypted form (`BankIdQrStartStateProtector`), and the browser sends it back to get the next image.
- `BankIdQrCodeContentGenerator_Tests` uses BankID's published examples. If they fail, the code is wrong, not the test.

## Opening the app and coming back

- Phones use the link `https://app.bankid.com/`. Computers use `bankid:///`.
- Some Android browsers do not open the app from the link and get `bankid:///` instead. `BankIdLauncher` has the list and the reasons.
- The return URL is sent from the server when the order is created. The `redirect` parameter in the link is deprecated at BankID and is kept for older app versions.
- On iOS we send Safari, Chrome, Firefox and Edge users back to the browser they came from. Safari then reloads the page, so the client keeps the encrypted order reference in `sessionStorage` to continue.

None of this can be verified without real phones. See [guardrails](../guardrails.md#5-changes-that-need-a-real-device).

## Requirements on an order

`Requirement` supports certificate policies, PIN code, MRTD, personal identity number and card reader.

- A QR login allows only Mobile BankID unless the application chooses a policy. `BankIdFlowService` adds that.
- A card reader requirement should be combined with a certificate policy for smart cards. Otherwise BankID does not define what happens.
- BankID's guide to extra control uses the requirement `stepUp`. It takes `mrtd` alone, or `mrtd` together with `face`. **`face` can never be the only choice**, because facial recognition must be voluntary. We support the separate `mrtd` requirement but not `stepUp`.

## The simulated environment

`UseSimulatedEnvironment` replaces BankID with an in-memory client. A login, signing or payment runs through the usual states and succeeds without an app.

It differs from the real service, so passing against it does not prove everything:

- The signature and OCSP response are empty.
- QR codes are drawn but never scanned, and the app is never opened.
- **It knows one person.** If a new order starts while another is active, the first is cancelled and the new one fails with `AlreadyInProgress`. The page tries again by itself, but two tests that log in at the same time against the same server disturb each other. Give each test its own server.
- `AddSimulatedApiErrors` makes calls fail at a chosen rate, for testing error handling.
- `BankIdSimulatedEnvironmentOptions.CollectStates` sets which states an order goes through.

## BankID's documentation

These pages need JavaScript, so tools that only download the page get an empty result. Use a browser.

- [API overview](https://developers.bankid.com/api-references/auth--sign/overview), with change log and an OpenAPI file
- [Create a login order](https://developers.bankid.com/api-references/auth--sign/auth), [signing](https://developers.bankid.com/api-references/auth--sign/sign), [payment](https://developers.bankid.com/api-references/auth--sign/payment)
- [Collect, with all hint codes](https://developers.bankid.com/api-references/auth--sign/collect)
- [QR codes](https://developers.bankid.com/how-to-guides/qr-code)
- [Opening the app](https://developers.bankid.com/how-to-guides/autostart)
- [Return URL](https://developers.bankid.com/how-to-guides/return-url)
- [Extra control, step-up](https://developers.bankid.com/how-to-guides/extra-control)
- [Risk indication](https://developers.bankid.com/how-to-guides/risk-indication)
