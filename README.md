# Flowgear Sample Nodes

Working examples of Flowgear v2 Nodes to copy from. Each one builds with the public [`Flowgear.Sdk`](https://www.nuget.org/packages/Flowgear.Sdk) package and can be published to a Flowgear tenant on its own.

For the full walkthrough of creating, testing and publishing a Node, see [Custom Nodes](https://help.flowgear.net/v2/features/custom-nodes) in the Flowgear help.

## The samples

Each sample sits in a folder named for the main idea it shows. Start with the one closest to the Node you want to build.

| Folder | Sample | What it does | Read it to learn |
| --- | --- | --- | --- |
| `Basics` | [Business Days](Basics/BusinessDays/README.md) | Counts working days between two dates, and adds working days to a date. | The basics: a Node class, Methods, scalar Parameters and returns, default values, enum drop-down lists. |
| `ComplexTypes` | [Order Pricing](ComplexTypes/OrderPricing/README.md) | Prices an order with line discounts, a customer-tier discount and tax. | Passing a nested object in, processing it, and returning several values, including lists. Reporting problems as warnings instead of failing. |
| `OAuthConnector` | [Acme CRM](OAuthConnector/AcmeCrm/README.md) | Lists and bulk-upserts contacts in a made-up CRM with an OAuth API. | Connections: OAuth sign-in, connection tests, acquiring metadata, refreshing tokens safely with delegates. Streaming, paging, batching, per-record results, logging and templates. |

### Which SDK features each sample uses

| Feature | Business Days | Order Pricing | Acme CRM |
| --- | :---: | :---: | :---: |
| `[FgNode]`, `[FgMethod.Invoke]`, `[FgParameter]` | ✓ | ✓ | ✓ |
| Default values and enum drop-down lists | ✓ | ✓ | ✓ |
| Single return value | ✓ | | |
| Nested object Parameter | | ✓ | |
| Several return values (`[FgReturnContainer]`) | | ✓ | |
| `[FgConnection]` with masked and large properties | | | ✓ |
| OAuth (`GetOAuthUri`, `GetOAuthConnectionProperties`) | | | ✓ |
| Connection test (`ConnectionTest`) | | | ✓ |
| Acquire metadata (`AcquireMetadata`) | | | ✓ |
| Token refresh under a lock (`[FgDelegate]`) | | | ✓ |
| Streamed input and output (`IAsyncEnumerable<T>`) | | | ✓ |
| Per-record results from a bulk write, with an `Outcome` object | | | ✓ |
| Writing to the Workflow log (`[FgLogger]`) | | | ✓ |
| Templates (`[FgMethod.GetTemplates]`) | | | ✓ |

## Repository layout

```text
FlowgearSampleNodes.slnx      Builds and tests every sample
Basics/                       Scalar Parameters and returns
  BusinessDays/               A Node project: what you publish
  BusinessDays.Tests/         Its MSTest unit tests
ComplexTypes/                 Nested objects and lists in and out
  OrderPricing/
  OrderPricing.Tests/
OAuthConnector/               A Connection with OAuth, metadata and templates
  AcmeCrm/
  AcmeCrm.Tests/
```

Each Node project is self-contained, with its own `.csproj`, icon, README and constants file (`<Name>Constants.cs`) holding its names, limits and messages, so you can copy one Node folder and its tests into your own repository.

## Build and test

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). From the repository root:

```bash
dotnet test FlowgearSampleNodes.slnx
```

The tests call each Method as ordinary C#. The Acme CRM tests replace the API with a fake HTTP handler, through a test subclass of the Connection.

## Package a Node

Publish one Node project in Release configuration, then zip the **contents** of its publish folder. The Node assembly must be at the root of the ZIP, not inside a folder. For example, for Business Days:

```bash
dotnet publish Basics/BusinessDays/BusinessDays.csproj --configuration Release --output artifacts/BusinessDays/publish
cd artifacts/BusinessDays/publish && zip -r ../BusinessDays.1.0.0.0.zip . && cd ../../..
```

On Windows PowerShell:

```powershell
dotnet publish Basics/BusinessDays/BusinessDays.csproj --configuration Release --output artifacts/BusinessDays/publish
Compress-Archive -Path .\artifacts\BusinessDays\publish\* -DestinationPath .\artifacts\BusinessDays\BusinessDays.1.0.0.0.zip -Force
```

## Publish a Node

1. In the Flowgear Console, open **Settings → Nodes** and click **Publish Node**.
2. Select the Account to publish to, select **V2**, upload the ZIP and click **Submit**.
3. Add the Node to a development Workflow and try it. Each sample's README describes what to try.

## Make it your own

Change these before you publish your own Node. The Node ID is permanent once published, so choose it carefully.

* The ID and display name in `[FgNode(...)]`. The ID must start with `v2.`.
* `AssemblyName` and `RootNamespace` in the `.csproj`, and the namespace in each file.
* The `[FgConnection]` name, if your Node has a Connection.
* The icon: a 64×64 PNG or SVG included as an `EmbeddedResource`, with its file name passed to `[FgNode]`.
* `SupportedClusters`. Use `CloudRuntime` or `LocalRuntime` if your Node can only run in one of them, for example because it needs a resource on your own network.
* `AssemblyVersion`. Flowgear uses it as the Node version, so increase it every time you publish a change.

The [Custom Nodes](https://help.flowgear.net/v2/features/custom-nodes) article lists the rules for Node classes, Methods and Parameters, and the security guidance to follow before publishing.

## Working with a coding agent

[`AGENTS.md`](AGENTS.md) gives coding agents such as Claude Code or Codex the rules for this kind of project, including the SDK constraints that Flowgear checks when you publish. Point your agent at it and at the sample closest to what you want, then describe the Node you want to build.
