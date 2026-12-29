# Operations

[StackChan Gateway](../README.md) · [All guides](README.md) · [Configuration](configuration.md)

## Starting it

For a local simulation, follow the [loopback quick start](../README.md#quick-start).
The steps below connect a physical device. First build the SDK and reference
host with `pwsh eng/build-all.ps1`. Stop any simulator-only host on this port.

The firmware sends its token and audio over plain HTTP. Use a trusted private
network. The script defaults to listening on all IPv4 interfaces. In PowerShell
7.1 or later, specify the computer's reachable LAN address explicitly and enter
the device token at the masked prompt. Keep the token out of command arguments.

```powershell
$lanIp = Read-Host 'Gateway computer LAN IPv4 address'
if ([string]::IsNullOrWhiteSpace($lanIp)) { throw 'Supply a LAN address' }
$listenUrl = "http://${lanIp}:8787"
$env:StackChan__Atoms3R__Token = Read-Host 'Device token' -MaskInput
if ($env:StackChan__Atoms3R__Token.Length -ne 32) { throw 'Expected 32 characters' }
pwsh eng/start-gateway.ps1 -Offline -Urls $listenUrl
```

Set [`gateway.configure`](https://github.com/kkdev92/stackchan-atoms3r/blob/main/docs/api/device-interface.md#gatewayconfigure)
to this base URL with no trailing slash. Press the device button once and wait.
After one second, the device records three seconds of audio and sends it to the
gateway. Nothing on its display marks the recording.
With the default offline settings, expect two confirmation tones.

For speech, configure and start the [providers](configuration.md). Stop the
offline host with Ctrl+C. Reuse the address and token in the same session.

```powershell
pwsh eng/start-gateway.ps1 -Urls $listenUrl
```

The reference host requires a token for live providers. In offline mode,
a tokenless listener outside loopback is rejected by default. Close the
PowerShell window after stopping the gateway to clear the session token.

## The startup dump

The gateway writes the effective runtime limits and the sections used by the selected mode at
`Information`. Secret values are replaced by their length. Endpoints and model names remain in
the output, so review and redact it before posting it publicly:

```text
config section=StackChan:Atoms3R  Token=set(32) MaxRequestBodyBytes=2097152 …
config section=StackChan:Agent    Endpoint=http://127.0.0.1:5273/v1 Model=Phi-4-mini-… …
```

The firmware requires a 32-character token. A value such as `set(31)` identifies a length error
without exposing the token itself.

There is deliberately no HTTP endpoint for this. Exposing the configuration over the network would
publish the shape of the deployment to anyone on the LAN.

## Health

Three endpoints, split because they answer different questions and cost different amounts.

|  |  |
| --- | --- |
| `GET /health` | Liveness. Does not call downstream services and is intended for restart decisions |
| `GET /health/ready` | Readiness. Returns 503 once the host begins shutting down — that is the only difference from `/health`, and it is why `/health` cannot be used to decide when to stop sending |
| `GET /health/providers` | Deep check. Whether each downstream service is listening. Costs outbound connections, so the result is cached for 2 seconds |

`/health/providers` checks only that something is listening. It does not run inference, and it
uses TCP connection checks because the configured providers do not share a common HTTP health
endpoint. A listening service may still fail an actual request, which is why the field is named
`listening`. Endpoints are omitted because they describe the deployment.

The cache is what bounds the cost. `/health/providers` needs no token, so without it one
unauthenticated endpoint could be used to make the gateway call outward repeatedly. Requests that
arrive while a check is running wait for that check instead of starting their own.

## Metrics

The SDK defines six instruments on a BCL `Meter` named `StackChan.Gateway`, plus one
`ActivitySource`. It has no OpenTelemetry package dependency, and `dotnet-counters` can read the
`Meter` directly.

```powershell
dotnet tool restore
$gatewayPid = Read-Host 'Gateway process ID'
dotnet tool run dotnet-counters monitor --process-id $gatewayPid --counters StackChan.Gateway
```

|  |  |
| --- | --- |
| `stackchan.turn.duration` | One turn, in ms. Labelled by outcome |
| `stackchan.turn.first_audio` | Turn execution start to first audio, in ms. Use it to track gateway response latency |
| `stackchan.turns.active` | Turns running now |
| `stackchan.provider.duration` | One downstream call, in ms. Labelled by provider and outcome |
| `stackchan.provider.breaker.opened` | Circuit breaker openings |
| `stackchan.capability.calls` | Capability executions. Labelled by name and outcome |

No device identifier is used as a label. Per-device labels create an unbounded label set; use the
structured log when a device-specific diagnosis is required.

To wire it into OpenTelemetry, add the names on the host side:

```csharp
builder.Services.AddOpenTelemetry()
    .WithMetrics(m => m.AddMeter("StackChan.Gateway"))
    .WithTracing(t => t.AddSource("StackChan.Gateway"));
```

**Where the time goes.** Model inference and speech synthesis usually dominate the delay before
the first audio event. The gateway synthesizes and streams one sentence at a time so the device
does not have to wait for the complete response. Use `provider.duration` to identify the slow
provider in your own deployment.

Absolute latency depends heavily on the selected model, hardware, and whether the model is warm.
For that reason, the automated performance tests isolate the gateway with fakes and verify how
its cost grows with input instead of enforcing a provider-specific wall-clock threshold.

## Deployment

The gateway, speech recognizer, model server, and synthesizer can run on one machine, but the
model and speech services determine most of the memory requirement. Measure the complete stack
with the models you intend to use and leave headroom for model warm-up and concurrent turns.
If memory is tight, select a smaller model or move one or more providers to another host.

The providers are plain HTTP services and can run in WSL, in a container, or on another machine
on the LAN. A provider that binds only to loopback must remain on the gateway host unless you add
a relay or change that provider's listen address.

## Narrowing down a failure

Work down this list. Each step removes something from the picture.

| Symptom | Next step |
| --- | --- |
| The robot says nothing at all | Try fixed-response mode. If you hear the confirmation tones, investigate the configured downstream providers |
| Fixed-response mode is also silent | Run the [single-turn simulation](../README.md#quick-start). If that passes, check the device token, gateway URL, and network path between the device and gateway |
| The robot speaks unexpected words | Inspect the recognizer output. Logs carry its length, not its text, so run the recognizer directly with the same audio |
| It worked and then stopped | `/health/providers`, then `stackchan.provider.breaker.opened`. A breaker that opened is refusing calls for its cooldown |
| Long silence before it speaks | Compare `stackchan.turn.first_audio` with `stackchan.provider.duration[model]`. If they track each other, model latency is likely the largest component |
| A request is refused and it is unclear why | Check the startup configuration log for effective limits and environment-variable overrides |
| Refusals with no explanation | The simulator’s `--scenario reject` option reproduces all eight, each with its expected status and message |

After the [loopback quick start](../README.md#quick-start), run the following
in the simulator window while the host is still running. The simulator reads
`STACKCHAN_DEVICE_TOKEN` and defaults to `http://127.0.0.1:8787`. For a host
listening only on a LAN address, append `--gateway` and that base URL to each
command, and use the matching device token.

```powershell
dotnet run --project tools/device-sim -- --scenario all
```

To save a reply, use a new filename in a private directory. The following
command writes the received WAV to disk. The gateway itself does not persist
recordings. Only run the example against live providers if you intend to send
the text to them.

```powershell
dotnet run --project tools/device-sim -- --text hello --save reply.wav
```

`--text` skips recognition. Offline mode still returns tones. With live
providers, use text supported by the configured model and voice.

## What the simulator cannot tell you

The simulator can send malformed requests that the firmware does not produce. It cannot verify
the microphone, speaker, face, emergency stop, or end-to-end latency on real hardware. The two
test paths cover different behavior; hardware testing is described in
[`architecture.md`](architecture.md#tests).
