# Changelog

Notable user-visible changes, in the spirit of
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/), with versions following
[Semantic Versioning](https://semver.org/spec/v2.0.0.html) from `1.0.0` onward.

The `0.x` line is pre-release and breaking changes are expected. All eight
`Kkdev92.StackChan.*` packages are released together at the same version; the version below is
the one in `VersionPrefix`, and the release tag is a copy of it.

The device firmware version is a separate axis. A firmware release does not appear here unless it
changes something on this side.

## [Unreleased]

## [0.3.0] - 2027-01-01

### Breaking

The SDK still targets .NET 10. If you pin dependencies in your application, update the
following minimum versions before upgrading the eight packages together.

- AgentFramework, Diagnostics and Runtime now require
  `Microsoft.Extensions.Options.ConfigurationExtensions` 11.0.1 (was 10.0.16).
- AgentFramework now requires `Microsoft.Extensions.Hosting.Abstractions` 11.0.1 (was 10.0.16).

### Added

- AgentFramework can send a short text with a tool call that a trigger word started
  (`AgentFrameworkOptions.PrefetchedCallText`, `StackChan:Agent:PrefetchedCallText`). The call has
  no text of its own, and a small local model could answer with the single word `None`. The option
  is empty by default, which sends the call as before. The reference host sets a Japanese sentence.

### Changed

- AgentFramework raises the minimum version of `Microsoft.Extensions.AI` from 11.0.1 to 11.1.0.
- AgentFramework, Capabilities and Runtime raise the minimum version of
  `Microsoft.Extensions.Logging.Abstractions` from 11.0.0 to 11.0.1.

### Fixed

- In the reference host, `get_current_time` returns the date and the time as two sentences instead
  of one line of figures. The default model often left the time out of its answer, or said that it
  did not know it.
- Protocol.Atoms3R sends emoji, rare kanji and full-width spaces as plain UTF-8. It used to write
  them as `\uXXXX`, a form that the firmware does not read, and the firmware dropped the event. The
  beginning of such a sentence was not spoken and its caption was missing, or the display did not
  show what the user had said.
- When the model cannot be reached, drops the connection during an answer or sends malformed JSON,
  AgentFramework now reports `unavailable`, which the device may retry. It used to report
  `internal`.
- AgentFramework sends each model request once. The client library used to repeat a failed request
  up to three times before the device learned of the failure. Only the time limit of the turn now
  ends a slow model call; the library also had one of 100 seconds.
- An empty `StackChan:Agent:ApiKey` stops the host at startup. The host used to start, and then
  every turn failed.
- In the reference host, an answer from whisper.cpp that is valid JSON of an unexpected shape is
  reported as `unavailable`. It used to be reported as `internal`.
- Protocol.Atoms3R answers `400` to a WAV that holds a single byte of audio. It used to accept the
  request and then report `internal`.
- Text that follows a URL without a space is spoken. Runtime used to drop everything up to the next
  space, which in Japanese is often the rest of the reply.
- When Runtime splits a sentence that has no punctuation, it no longer cuts an emoji or an expression
  marker such as `[happy]` in two.
- AgentFramework calls the model even if a capability that a trigger word started has nothing to say
  or reaches its own time limit. Either of these used to fail the turn.
- A tool call written as text with a broken Unicode escape stays in the reply as text. It used to
  fail the turn.
- In the reference host, the check that refuses unauthenticated access from the network also reads
  `Kestrel:Endpoints` and the port settings of ASP.NET Core. It used to read only `Urls`, which
  Kestrel ignores when its own section defines an endpoint.

## [0.2.0] - 2026-12-29

### Breaking

The SDK still targets .NET 10. If you pin dependencies in your application, update the
following minimum versions before upgrading the eight packages together.

- AgentFramework now requires `Microsoft.Extensions.AI` 11.0.1 (was 10.11.0).
- AgentFramework, Capabilities and Runtime now require
  `Microsoft.Extensions.Logging.Abstractions` 11.0.0 (was 10.0.13).

### Changed

- AgentFramework also raises the minimum versions of `Microsoft.Agents.AI` and
  `Microsoft.Agents.AI.OpenAI` from 1.26.0 to 1.29.0, `OpenAI` from 2.14.0 to 2.15.0
  and `Microsoft.Extensions.Hosting.Abstractions` from 10.0.13 to 10.0.16.
- AgentFramework, Diagnostics and Runtime raise the minimum version of
  `Microsoft.Extensions.Options.ConfigurationExtensions` from 10.0.13 to 10.0.16.

### Fixed

- `WavAudio.ToTargetPcm` rejects audio whose sample rate is outside 4 kHz to 384 kHz with
  `InvalidDataException`. A rate near zero could make the converted audio up to 16,000 times
  larger than its input, and a rate of 2^31 Hz or more failed with `OverflowException`.
- In the reference host, speech recognition and synthesis responses are no longer received past
  `MaxResponseBytes`, and weather responses past 64 KB. The whole body used to be held in memory
  first. If your own provider calls `ProviderResponse.ReadAtMostAsync`, send the request with
  `HttpCompletionOption.ResponseHeadersRead` so that the limit works the same way.
- In the reference host, requests to `/health/providers` that arrive during a check share its
  result. Each of them used to open its own connections to the downstream services.

The public API and device protocol are unchanged. No firmware update is required.

## [0.1.2] - 2026-11-19

The code of the eight packages is what 0.1.1 shipped. Only one dependency floor moves, to the
version the repository has built and tested against since 0.1.1.

### Changed

- `Kkdev92.StackChan.Gateway.AgentFramework` depends on `Microsoft.Agents.AI` and
  `Microsoft.Agents.AI.OpenAI` 1.26.0 or later, up from 1.25.0. In 1.26.0 the experimental
  `AgentSessionStore` has a new abstract method, `DeleteSessionAsync`. This package does not use
  that type, but an application that derives from it is moved to 1.26.0 or later with this release
  and has to implement the method

## [0.1.1] - 2026-10-24

The code of the eight packages is what 0.1.0 shipped. Only dependency floors move, to the versions
the repository has built and tested against since 0.1.0.

### Changed

- `Kkdev92.StackChan.Gateway.AgentFramework` depends on `Microsoft.Agents.AI` and
  `Microsoft.Agents.AI.OpenAI` 1.25.0 or later, up from 1.17.0; `Microsoft.Extensions.AI` 10.11.0,
  up from 10.9.0; `OpenAI` 2.14.0, up from 2.13.0; and `Microsoft.Extensions.Hosting.Abstractions`,
  `Microsoft.Extensions.Logging.Abstractions` and `Microsoft.Extensions.Options.ConfigurationExtensions`
  10.0.13, up from 10.0.11. `Microsoft.Agents.AI` 1.18 through 1.22 carry changes that project marks
  as breaking; none of them reach the types this package uses, but an application that also uses
  `Microsoft.Agents.AI` directly is moved to 1.25.0 or later with this release
- `Kkdev92.StackChan.Gateway.Runtime` depends on `Microsoft.Extensions.Logging.Abstractions` and
  `Microsoft.Extensions.Options.ConfigurationExtensions` 10.0.13 or later, up from 10.0.11
- `Kkdev92.StackChan.Gateway.Capabilities` depends on `Microsoft.Extensions.Logging.Abstractions`
  10.0.13 or later, up from 10.0.11
- `Kkdev92.StackChan.Gateway.Diagnostics` depends on
  `Microsoft.Extensions.Options.ConfigurationExtensions` 10.0.13 or later, up from 10.0.11

## [0.1.0] - 2026-08-31

First release, published to NuGet.org.

### Added

- **`Kkdev92.StackChan.Gateway.Abstractions`** — the contracts, with no dependencies of any kind.
  Six interfaces, all of them extension points: `ISpeechToText`, `ITextToSpeech`, `IAgent`,
  `ITurnRuntime`, `ISessionRegistry`, `ICapability`. Also the device limits and the telemetry
  definitions
- **`Kkdev92.StackChan.Gateway.Runtime`** — turn orchestration with a deadline, one turn per
  session, an admission gate, idle eviction, sentence splitting, expression markers and text
  shaping for speech. Knows nothing about HTTP or SSE
- **`Kkdev92.StackChan.Gateway.Protocol.Atoms3R`** — the wire contract. SSE envelopes, base64
  PCM, `seq` numbering, header validation and `POST /v1/converse`
- **`Kkdev92.StackChan.Gateway.AgentFramework`** — an `IAgent` backed by Microsoft Agent Framework
  against an OpenAI-compatible endpoint, with capabilities projected as tools. Includes three
  layers for small local models: parsing tool calls that arrive as body text, running a capability
  ahead of time on a trigger word, and collapsing type arrays on optional parameters
- **`Kkdev92.StackChan.Gateway.Providers`** — WAV parsing and writing, resampling to 16 kHz,
  non-speech annotation stripping, endpoint validation, a response size cap and a circuit breaker
- **`Kkdev92.StackChan.Gateway.Capabilities`** — `CapabilityCall.AnswerAsync`, which returns words
  instead of throwing, culture-independent number formatting for speech, and endpoint validation
- **`Kkdev92.StackChan.Gateway.Diagnostics`** — fixed responses for recognition, the agent and
  synthesis, so a device can be brought up with no downstream service at all
- **`Kkdev92.StackChan.Gateway.TestKit`** — 13 conformance checks against raw wire bytes, SSE
  reassembly, device-shaped requests and hand-written fakes. Depends only on `Abstractions`, with
  no test framework
- **Reference host** (`src/app`, not published) — whisper.cpp and Piper-plus with VOICEVOX
  providers, time and weather capabilities, three health endpoints, a startup configuration dump,
  and a refusal to start when an unauthenticated gateway would be exposed to the LAN
- **`tools/device-sim`** (not published) — drives the wire without a device across repeated
  turns, concurrency, disconnects, long input, and malformed requests, including eight refusal
  cases with their expected status and message

### Notes

- Targets `net10.0` only, built with C# 14. Packages carry SourceLink and a separate `.snupkg`
- The wire contract is defined by
  [stackchan-atoms3r](https://github.com/kkdev92/stackchan-atoms3r). `TestKit` allows a host to
  verify that it conforms
- Verified on real hardware. Regression coverage includes admission ordering, malformed WAV
  chunk lengths, and parser complexity

[Unreleased]: https://github.com/kkdev92/stackchan-atoms3r-gateway/compare/v0.3.0...HEAD
[0.3.0]: https://github.com/kkdev92/stackchan-atoms3r-gateway/releases/tag/v0.3.0
[0.2.0]: https://github.com/kkdev92/stackchan-atoms3r-gateway/compare/v0.1.2...v0.2.0
[0.1.2]: https://github.com/kkdev92/stackchan-atoms3r-gateway/compare/v0.1.1...v0.1.2
[0.1.1]: https://github.com/kkdev92/stackchan-atoms3r-gateway/compare/v0.1.0...v0.1.1
[0.1.0]: https://github.com/kkdev92/stackchan-atoms3r-gateway/releases/tag/v0.1.0
