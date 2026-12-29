# Kkdev92.StackChan.Gateway

<a name="features"></a><a name="why-kkdev92stackchangateway"></a>

**Start playing the first sentence while the model writes the next one.**

Run a .NET 10 conversation gateway for [AtomS3R firmware](https://github.com/kkdev92/stackchan-atoms3r),
or build your own host from the SDK packages. The simulator lets you try the
protocol before you have a device or a model.

[![NuGet](https://img.shields.io/nuget/v/Kkdev92.StackChan.Gateway.Abstractions?label=nuget%20%28Abstractions%29)](https://www.nuget.org/packages/Kkdev92.StackChan.Gateway.Abstractions)
[![CI](https://github.com/kkdev92/stackchan-atoms3r-gateway/actions/workflows/ci.yml/badge.svg)](https://github.com/kkdev92/stackchan-atoms3r-gateway/actions)
[![OpenSSF Best Practices](https://www.bestpractices.dev/projects/14383/badge)](https://www.bestpractices.dev/projects/14383)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](https://opensource.org/licenses/MIT)

> **Status:** Pre-release, published on NuGet.org. The wire format targets
> [stackchan-atoms3r](https://github.com/kkdev92/stackchan-atoms3r) `v0.1.0` or later. Public SDK
> APIs may change before `1.0.0`.

[Run the reference host](#quick-start) · [Build your own](#usage) · [Configuration](docs/configuration.md)

<a name="installation"></a><a name="platform-requirements"></a>

## Quick Start

Use PowerShell 7.1+ and the [.NET 10 SDK specified in global.json](global.json).
For this test the host listens on loopback and uses fixed responses and
confirmation tones. No speech services are needed.

### 1. Start the gateway

Use a fresh PowerShell window. Build the packages before starting the host.
The first restore requires access to NuGet. Choose a private 32-character test
token and enter it at the masked prompt in both windows. The simulator and host
read different environment variables.

```powershell
git clone https://github.com/kkdev92/stackchan-atoms3r-gateway.git
cd stackchan-atoms3r-gateway
pwsh eng/build-all.ps1
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
$env:StackChan__Atoms3R__Token = Read-Host 'Test token' -MaskInput
if ($env:StackChan__Atoms3R__Token.Length -ne 32) { throw 'Expected 32 characters' }
pwsh eng/start-gateway.ps1 -Offline -Urls 'http://127.0.0.1:8787'
```

<a name="drive-the-wire-without-a-device"></a>

### 2. Send one simulated turn

Wait for the host to start. Open a second PowerShell window in the repository
root and enter the same test token. The simulator sends two seconds of silence
to the loopback address. It reports the audio events without playing them.

```powershell
$env:STACKCHAN_DEVICE_TOKEN = Read-Host 'Test token' -MaskInput
dotnet run --project tools/device-sim -- --scenario single
```

Look for status 200, the time to first audio, the response events and
`conformance: all 13 checks passed`. These checks cover the response format.
The microphone, speaker and end-to-end device latency still need a real board.
Stop the host with Ctrl+C and close both test windows to discard the test token.

### 3. Connect a device when ready

Use a private network you control. The firmware sends audio and its token
over plain HTTP. [Start the gateway on the computer’s LAN address](docs/operations.md#starting-it)
with the device’s actual token. Set the same address and port on the
[firmware](https://github.com/kkdev92/stackchan-atoms3r/blob/main/docs/api/device-interface.md#gatewayconfigure).
A wildcard such as `0.0.0.0` is only a server setting.

Press the button. In offline mode you should hear **confirmation tones**.
For spoken replies, [configure the providers](docs/configuration.md) and
restart the host without `-Offline`. [Troubleshoot a silent device](docs/operations.md#narrowing-down-a-failure).

<a name="how-it-works"></a>

## How a live turn works

```mermaid
sequenceDiagram
    participant D as Device
    participant G as Gateway
    participant R as Recognizer
    participant A as Agent
    participant T as Speech synthesis
    D->>G: Send recorded audio
    G->>R: Recognize speech
    R-->>G: Transcript
    G->>A: Ask for a reply
    A-->>G: First sentence
    G->>T: Synthesize sentence
    T-->>G: Audio
    G-->>D: Start playback
    A-->>G: Next sentence
    G->>T: Synthesize while the device plays
```

<a name="table-of-contents"></a><a name="documentation"></a>
<a name="add-a-capability"></a><a name="replace-a-provider"></a><a name="verify-your-host-against-the-contract"></a>

## Usage

For your own host, choose the pieces you need. The reference app uses the
same public packages.

| Task | Starting point |
| --- | --- |
| Implement a capability | [Abstractions and capabilities](docs/sdk.md#add-a-capability) |
| Change speech recognition or synthesis | [Providers](docs/sdk.md#replace-a-provider) |
| Host the conversation endpoint | [Host registration](docs/sdk.md#build-a-host) |
| Check a response stream | [TestKit](docs/sdk.md#verify-your-host-against-the-contract) |
| Troubleshoot delay | [Metrics](docs/operations.md#metrics) |

<a name="security-and-privacy"></a><a name="properties-checked-in-ci"></a>

## Known Limitations

- The device protocol targets the AtomS3R firmware. The host and firmware
  have independent version numbers.
- Keep the device and gateway on a trusted network. Observers of the HTTP
  traffic may read the token, transcript and audio.
- The reference host is configured for Japanese. It bundles no model,
  recognizer or synthesizer. Latency depends on the services you choose.

[SDK packages](docs/sdk.md) · [Compatibility](docs/compatibility.md) · [Operating guide](docs/operations.md) · [All guides](docs/README.md)

<a name="contributing"></a><a name="support--maintenance-policy"></a>

## Help and contributions

Read the [project guide](PROJECT_GUIDE.md) before opening an issue or working on a change.
It covers [bug reports](PROJECT_GUIDE.md#reporting-a-problem), [development](PROJECT_GUIDE.md#development-instructions) and [verification](PROJECT_GUIDE.md#verifying-a-change).
Report vulnerabilities [privately](SECURITY.md).

[Changes](CHANGELOG.md) · [Contributing](https://github.com/kkdev92/.github/blob/main/CONTRIBUTING.md) · [Best-effort support](https://github.com/kkdev92/.github/blob/main/SUPPORT.md)

<a name="acknowledgments"></a>

## License

[MIT](LICENSE) · [Third-party notices](NOTICE). Keep the notices with redistributions.

[Stack-chan](https://github.com/meganetaaan/stack-chan) is a project by Shinya Ishikawa.
This is an independent community project. [Provider and framework credits](docs/compatibility.md#acknowledgments).
