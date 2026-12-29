# Deployment and compatibility

[StackChan Gateway](../README.md) · [All guides](README.md)

Check firmware compatibility, transport and provider requirements before deploying.

## Properties Checked in CI

- **Package boundaries.** Forbidden reference directions are asserted, including
  `HttpContext` reaching `Runtime` and `Runtime` seeing which agent framework is in use
- **`Abstractions` has no package, project, or explicit framework dependencies.** Zero
  `PackageReference`, zero `ProjectReference`, zero `FrameworkReference`, checked in CI
- **A package that does not work as a package fails before release.** The reference host
  restores the SDK from a local feed, so its tests run against packed `.nupkg` files rather than
  project references
- **The conformance checks can detect violations.** Mutation tests feed malformed streams to the
  13 checks and require the corresponding violations to be reported
- **A capability failure does not end the turn.** `CapabilityCall.AnswerAsync` returns words on
  failure and lets only cancellation through
- **No device or conversation identifiers in metrics.** The instruments carry counts, durations,
  outcomes, provider names, and capability names without device or conversation labels
- **One version across all eight packages.** Releasing one alone would leave the others
  pointing at an older contract, so the tag, `VersionPrefix` and the eight central entries are
  checked against each other

---

## Known Limitations

- **One device family.** The scope is AtomS3R stack-chan firmware. The SDK implements that wire
  format directly and does not expose a device-protocol abstraction
- **Plain HTTP between device and gateway.** The firmware does not implement TLS, so the audio,
  the transcript and the token are visible to anything watching the local network. This is a
  property of the device, not a setting here — see the [project guide](../PROJECT_GUIDE.md#transport-is-not-encrypted--action-required)
- **Provider latency is deployment-specific.** Model inference and speech synthesis usually
  dominate time to first audio. Sentence-at-a-time synthesis streams completed sentences but
  does not make the configured providers faster
- **`net10.0` only.** The packages do not multi-target other frameworks
- **No retry.** A circuit breaker refuses calls to a service that keeps failing, but nothing is
  resent: re-posting audio would send it twice, and the firmware decides whether to retry
- **The reference host is configured for Japanese.** The SDK itself does not impose a language;
  other languages require appropriate prompts, recognition, and synthesis providers
- **The reference host is not published.** It is in the repository to be read and forked, not
  installed; there is no `dotnet tool` and no container image
- **No management API.** The gateway does not call back into the device. Device-side settings go
  through the firmware's own HTTP API

---

## How It Works

The [firmware](https://github.com/kkdev92/stackchan-atoms3r/blob/main/docs/api/device-interface.md#5-device-to-gateway-conversation)
sends a WAV recording or JSON text to `POST /v1/converse`. The protocol layer
checks headers, the token and size limits before it starts the response.
The runtime manages one turn per session and applies the turn deadline.

For audio input, the recognizer returns a transcript. The agent streams
sentences to the synthesizer. The protocol layer sends the resulting PCM
in SSE events of up to 4,096 audio bytes each. A successful turn ends with
`conversation.finished`. See the [turn sequence](architecture.md#one-turn).

## Platform Requirements

| Component | Requirement |
| --- | --- |
| .NET | `net10.0` — single target, no multi-targeting |
| Language | C# 14; `LangVersion` is never `latest` or `preview` |
| SDK (to build) | The version in `global.json`, pinned with `rollForward: latestPatch` (later patches in the same feature band only) |
| Runtime dependencies | none in `Abstractions`; `Microsoft.Extensions.*` abstractions elsewhere; Microsoft Agent Framework and the OpenAI client in `AgentFramework` only |
| Scripts | PowerShell 7 (`pwsh`), cross-platform |
| Device | AtomS3R with M5Stack Atomic Voice Base, running [stackchan-atoms3r](https://github.com/kkdev92/stackchan-atoms3r) `v0.1.0` or later |
| Downstream services | speech-to-text, an OpenAI-compatible model endpoint, and text-to-speech. None are bundled |
| CI host OS | Windows and Ubuntu |

The device firmware version and this package version are **independent axes**. A firmware
release does not by itself cause a major bump here; only a breaking change to *this* public API
does.

---

## Security and Privacy

- **No Outbound Telemetry**: metrics and traces remain in process unless the host configures an
  exporter. The gateway opens connections only to services configured by the operator
- **A Token Is Required**: unless fixed-response mode is on, startup fails without
  `StackChan:Atoms3R:Token`; for values of equal byte length, comparison time does not depend on
  which bytes match
- **Tokenless LAN Listeners Are Rejected by Default**: if an unauthenticated gateway would listen
  on a non-loopback address, startup stops. `StackChan:Security:AllowUnauthenticatedLan=true` is
  the only way through
- **Conversation Content Stays Out of Logs**: transcripts and replies are logged by length, not
  by value; query strings are stripped from provider logs; the startup configuration dump prints
  the length of a secret rather than the secret
- **Tracked Defaults Contain No Secrets**: `appsettings.json` uses empty credentials or a local placeholder. Do not put real secrets in it. Instead,
  provide tokens and API keys through environment variables
- **Untrusted Input Is Bounded**: request bodies, identifier length and character set, utterance
  length and downstream response size all have caps, and a downstream response is read under a
  byte limit rather than buffered freely
- **The Gateway Does Not Persist Audio**: the repository writes a recording to disk only when
  `device-sim` is run with `--save`; downstream services may have their own retention policies

**Transport is not encrypted.** The device firmware does not implement TLS. Use a network you
control, and do not expose the gateway to the internet. The
[security section of the project guide](../PROJECT_GUIDE.md#security-and-private-reports) has the
threat model and the reporting process.

## Acknowledgments

- Stack-chan is a project by [Shinya Ishikawa](https://github.com/meganetaaan/stack-chan),
  licensed Apache-2.0. This is a third-party community project, not affiliated with, endorsed by
  or sponsored by the Stack-chan project
- The device it talks to is [stackchan-atoms3r](https://github.com/kkdev92/stackchan-atoms3r),
  which owns the wire contract this implements
- Built on [Microsoft Agent Framework](https://github.com/microsoft/agent-framework) and
  [Microsoft.Extensions.AI](https://github.com/dotnet/extensions)
- Exercised against [whisper.cpp](https://github.com/ggml-org/whisper.cpp),
  [Foundry Local](https://learn.microsoft.com/azure/ai-foundry/foundry-local/) and
  [VOICEVOX](https://voicevox.hiroshiba.jp/). None are bundled, and each carries its own terms —
  VOICEVOX in particular has terms on the use of its voices
- Tested with [xUnit](https://xunit.net/) and [Shouldly](https://github.com/shouldly/shouldly)
