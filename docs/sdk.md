# Build a gateway from packages

[StackChan Gateway](../README.md) · [All guides](README.md)

Use the reference host to verify the device connection first. If you need different behavior, start with a capability or replace one provider.

## Installation

In your .NET 10 ASP.NET Core project directory, install the packages for the host.
Use the same version across all StackChan packages.

```bash
dotnet add package Kkdev92.StackChan.Gateway.Abstractions
dotnet add package Kkdev92.StackChan.Gateway.Runtime
dotnet add package Kkdev92.StackChan.Gateway.Protocol.Atoms3R
```

| Package | Purpose |
| --- | --- |
| `Kkdev92.StackChan.Gateway.Abstractions` | The contracts. No NuGet package dependencies |
| `Kkdev92.StackChan.Gateway.Runtime` | Turn orchestration without HTTP or SSE dependencies |
| `Kkdev92.StackChan.Gateway.Protocol.Atoms3R` | The wire contract with the device |
| `Kkdev92.StackChan.Gateway.AgentFramework` | An `IAgent` backed by Microsoft Agent Framework |
| `Kkdev92.StackChan.Gateway.Providers` | Shared parts for writing a speech provider |
| `Kkdev92.StackChan.Gateway.Capabilities` | Shared parts for writing a capability |
| `Kkdev92.StackChan.Gateway.Diagnostics` | Fixed components for testing a device connection |
| `Kkdev92.StackChan.Gateway.TestKit` | Wire-protocol conformance checks and test fakes |

Take only what you need. Within this SDK, every package depends only on `Abstractions`; there is
no meta-package. A capability author references `Abstractions` alone.

## Build a host

This ASP.NET Core sketch assumes that you supply `MyRecognizer`, `MySynthesizer`
and `MyAgent` and register their dependencies. Set `StackChan__Atoms3R__Token`
in the host environment. An empty token would disable authentication in the
protocol package, so the example validates it at startup and listens on loopback.

```csharp
using Kkdev92.StackChan.Gateway.Abstractions;
using Kkdev92.StackChan.Gateway.Protocol.Atoms3R;
using Kkdev92.StackChan.Gateway.Protocol.Atoms3R.Endpoints;
using Kkdev92.StackChan.Gateway.Runtime;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<ISpeechToText, MyRecognizer>();
builder.Services.AddSingleton<ITextToSpeech, MySynthesizer>();
builder.Services.AddSingleton<IAgent, MyAgent>();

builder.Services.AddStackChanRuntime(builder.Configuration);
builder.Services.AddStackChanAtoms3R(builder.Configuration);
builder.Services.AddOptions<Atoms3ROptions>()
    .Validate(o => !string.IsNullOrWhiteSpace(o.Token), "Supply a device token.")
    .ValidateOnStart();

var app = builder.Build();
app.MapStackChanAtoms3RConverse();   // POST /v1/converse
app.Run("http://127.0.0.1:8787");
```

## Usage

### Add a capability

A capability is a plain class. It never names an Agent Framework type, so it can be called
directly from a test.

```csharp
using Kkdev92.StackChan.Gateway.Abstractions;

public sealed class DiceCapability : ICapability
{
    [CapabilityAction("roll_dice", "Rolls a die.", Triggers = ["dice", "die"], IsReadOnly = true)]
    public string Roll() => Random.Shared.Next(1, 7).ToString();
}
```

With the AgentFramework adapter, matching trigger phrases can run a
read-only capability before model selection. The method must have no
required arguments. Reserve this for actions that are safe to run
automatically. See the [time capability registration](../src/app/StackChan.Gateway.App/Capabilities/Time/ServiceCollectionExtensions.cs).

### Replace a provider

Add `Kkdev92.StackChan.Gateway.Providers` for the WAV conversion helper.
The example accepts a delegate for your provider's request. It must return
a size-limited WAV response and handle the provider's authentication and timeouts.
See the [reference implementation](../src/app/StackChan.Gateway.App/Providers/PiperPlus/PiperPlusTextToSpeech.cs).

```csharp
using Kkdev92.StackChan.Gateway.Abstractions;
using Kkdev92.StackChan.Gateway.Providers.Audio;

public sealed class MySynthesizer(
    Func<string, CancellationToken, Task<byte[]>> fetchWav) : ITextToSpeech
{
    public async Task<PcmAudio> SynthesizeAsync(string text, CancellationToken ct)
    {
        byte[] wav = await fetchWav(text, ct);
        return new PcmAudio(
            WavAudio.ToTargetPcm(wav),
            PcmAudio.CanonicalSampleRate,
            PcmAudio.CanonicalChannels);
    }
}
```

Register the `fetchWav` delegate in your host's service collection when using this class.

### Verify your host against the contract

Add `Kkdev92.StackChan.Gateway.TestKit` to a test project. Pass an
`HttpResponseMessage` from a successful conversation to the checks.
Use `expectedUtf8Texts` only for text that your fixture is known to return.

```csharp
using Kkdev92.StackChan.Gateway.TestKit;

response.EnsureSuccessStatusCode();
var violations = ConformanceChecks.Run(
    response.Content.Headers.ContentType?.ToString(),
    await response.Content.ReadAsByteArrayAsync());

if (violations.Count != 0)
{
    throw new InvalidOperationException($"Found {violations.Count} protocol violations.");
}
```

### Drive the wire without a device

Start the [offline gateway](../README.md#quick-start) first. Run this in the simulator window with the matching `STACKCHAN_DEVICE_TOKEN`.

```bash
dotnet run --project tools/device-sim -- --scenario all
```

The `all` scenario covers repeated turns, concurrent turns, a mid-stream disconnect, an over-long
utterance, and malformed requests. Each check has an expected status or protocol result.

Configuration is in [`docs/configuration.md`](configuration.md); running and observing a
live gateway is in [`docs/operations.md`](operations.md).
