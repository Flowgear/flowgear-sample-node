# AGENTS.md

Guidance for coding agents building Flowgear v2 custom Nodes from these samples. Read `README.md` for what each sample shows, then the README of the sample closest to the task.

## Commands

Run from the repository root with the .NET 10 SDK:

```bash
dotnet build FlowgearSampleNodes.slnx
dotnet test FlowgearSampleNodes.slnx
dotnet publish <Topic>/<Project>/<Project>.csproj --configuration Release --output artifacts/<Project>/publish
```

Run the tests after every change. The package to upload is a ZIP of the **contents** of `artifacts/<Project>/publish`, with the Node assembly at the root.

## Layout

Each sample sits in a topic folder named for the main idea it shows: `Basics/BusinessDays`, `ComplexTypes/OrderPricing` and `OAuthConnector/AcmeCrm`. Each is a self-contained Node project with a matching `.Tests` project beside it in the same topic folder, its own `README.md`, and one constants file (`<Name>Constants.cs`). Keep them independent: no shared projects or `Directory.Build.props`, so any one can be copied out on its own. Keep each project's README in step with its public surface. Put a new sample in the topic folder that matches its main idea, or a new topic folder, and add both projects to `FlowgearSampleNodes.slnx` under that folder.

## How a Node is defined

Flowgear finds a Node by reflecting over the published assembly for public classes marked `[FgNode]`, and reads everything else from attributes in the `Flowgear.Sdk` namespace. Nothing is registered in code.

### Node class

* `public sealed`, a public parameterless constructor, and no state kept between calls.
* `[FgNode(id, displayName, supportedClusters, logo)]`. `id` must start with `v2.` and is permanent once published: do not change it on an existing Node. Keep `displayName` to 40 characters or fewer. `logo` is the file name of a 64×64 PNG or SVG included as an `EmbeddedResource`, with a matching `<None Remove="...">` so the SDK does not also list it as a None item. Use `SupportedClusters.Anywhere` unless the Node needs services available only in the cloud, such as Flowgear-managed email, then use `CloudRuntime`. The value only controls which Workflows may use the Node: one with a cluster key runs on a local runtime, one without runs in the cloud.

### Invoke Methods

* `[FgMethod.Invoke(NodeTypes.X, displayName, description, returnValueName)]`. `description` is required.
* Use `NodeTypes.Connector` for Methods that call an external system and `NodeTypes.Processor` for Methods that transform data.
* Return `Task`, `Task<T>`, `IAsyncEnumerable<T>` or `Task<IAsyncEnumerable<T>>`. `void` and synchronous return types fail when the Node is published. For `IAsyncEnumerable<T>`, `T` must be a reference type.
* A Method that returns a value must set `returnValueName`, unless it returns a return container.
* Return containers: mark the class `[FgReturnContainer]` and each returned member `[FgReturn(displayName, description)]`. Members without `[FgReturn]` are not returned. Containers can nest at most 3 levels deep.

### Parameters

* Mark each designer-visible Parameter `[FgParameter(displayName, description, displayAs)]`.
* The display name becomes the Step's Parameter name and the key used by templates. Use PascalCase without spaces, for example `StartDate`. Use the same convention for `returnValueName` and `[FgReturn]` names.
* Give optional Parameters both a C# default value and `[DefaultValue(...)]` from `System.ComponentModel`; the designer reads the attribute. For `decimal`, use `[DefaultValue(typeof(decimal), "15")]`.
* Enum Parameters are shown as drop-down lists. A mapped value can still be a number outside the enum, so check `Enum.IsDefined` and throw an `ArgumentException` that lists the choices. Make each enum its own Parameter, not a property of an object Parameter: an enum nested in an object currently accepts only the number, not the name. `ParameterDisplayAs.Multiline` suits long text.
* Return a list of strings as one CSV value (`First, Second, Third`), quoting items that contain a comma or a double quote. See `ComplexTypes/OrderPricing/Csv.cs`.
* Object Parameters are ordinary classes with a parameterless constructor and public get/set properties. Their properties, including nested objects and lists, become fields in the designer.
* Flowgear supplies these Parameters itself; they are hidden from the designer:
  * `CancellationToken`: accept one in every Method and pass it to every async call.
  * `[FgLogger] Action<LogLevel, object?, Exception?>? log = null`: writes to the Workflow log. A Method may have only one, with exactly this type.

### Streaming

* Return `IAsyncEnumerable<T>` for large results, and accept `IAsyncEnumerable<T>` for bulk input, so data never has to fit in memory.
* Do the first real unit of work before returning: validate arguments, then read the first page or send the first batch inside the `Task`, and return a private iterator for the rest. A bad Connection then fails the Step that received it, not the Step that first reads a result. See `AcmeCrmNode`.
* When a streamed input is `null` (not mapped), throw `InvalidOperationException("<ParameterName> was not provided.")` before touching the Connection. An empty stream is not an error.
* Use `[EnumeratorCancellation]` on the iterator's token. Never `yield return` inside a `try` block that has a `catch`.
* Dispose an input enumerator you acquire: when startup fails, when the input is empty, and in the iterator when the output stream ends or is abandoned.
* Every page loop must end. Throw `InvalidOperationException` when a page has more items than requested, or repeats the previous page's cursor or first record, and cap the number of pages with a named constant. A short page alone is not enough.
* Bulk writes: use the provider's bulk endpoint, within its documented batch size, and return one result per input record in input order. The Acme CRM sample returns each provider result with an `Outcome` object (`IsSuccess`, `Message`, `Request`) and describes it in its templates. If the first record cannot be sent or is rejected, throw while the Method is awaited. After that, report a failed record as a result item and keep going. Failures that affect every record, such as a failed request, still throw.

### Connections

* A public class marked `[FgConnection(name, description)]`. Flowgear passes it to any Method Parameter of that type.
* Mark each setting `[FgProperty(PropertyTypes.X, displayName, description)]`:
  * `Masked` for every secret, including tokens.
  * `Large` for big values such as cached metadata. Flowgear saves Large properties only from the `AcquireMetadata` method.
* Connection methods, each driving a button on the Connection screen. Flowgear saves the properties they change.
  * `[FgMethod.Connection.ConnectionTest]` (**Test**): make a cheap authenticated call and throw if it fails.
  * `[FgMethod.Connection.GetOAuthUri]` (**Connect your Account**): `string GetOAuthUri(string callbackUri)` returns the provider's authorization URL.
  * `[FgMethod.Connection.GetOAuthConnectionProperties]`: `Task (string callbackUri, string redirectUri)` exchanges the code in `redirectUri` for tokens and sets them on the Connection.
  * `[FgMethod.Connection.AcquireMetadata]` (**Acquire Metadata**): fetch and cache provider metadata on the Connection.
  * Connection methods may take an optional `CancellationToken`.
* Token refresh: add `[FgDelegate] public LockAndGetConnectionAsync? LockAndGetConnection` and `[FgDelegate] public UnlockAndSetConnectionAsync? UnlockAndSetConnection`. Flowgear fills them in; they are not saved or shown. Refresh under the lock, re-reading the saved tokens first in case another run has refreshed them, and always unlock in a `finally`. Handle the delegates being `null`, as they are in unit tests. Follow `AcmeCrmConnection.RefreshAccessTokenAsync`.

### Templates

* `[FgMethod.GetTemplates(nameof(InvokeMethod))]` on a Method returning `IAsyncEnumerable<Template>`, taking the same Connection Parameter as the Invoke Method plus `string? templateKey`.
* With `templateKey` null, return summaries only: `Key`, `Name`, `Description`. With a key, return that one template with `Parameters` and `Returns` filled in. Throw `ArgumentException` for an unknown key.
* `Parameters` and `Returns` are keyed by the `[FgParameter]` display names and the return value name. Set `Property.Value` to preset a Parameter; `Sample` only illustrates it.
* Describe a streamed collection as `new Property(typeof(IAsyncEnumerable<object>), sample: null, value: null, properties: itemFields)`.
* Build templates from metadata cached on the Connection, not from live API calls.

## Packaging rules

* Keep `Flowgear.Sdk` pinned to `[2.0.0]`, and pin every other package to an exact version.
* Keep `CopyLocalLockFileAssemblies` so the publish folder contains every dependency.
* A package may contain only one assembly that defines Nodes. It may define several Node classes.
* Increase `AssemblyVersion` whenever the published code, dependencies or embedded resources change. It becomes the Node version in Flowgear.

## Code and security

* C# with nullable reference types and implicit usings enabled. Use file-scoped namespaces, one public type per file, and XML documentation that explains purpose, contracts or constraints rather than restating the signature.
* Throw specific exception types with messages a Workflow author can act on: `ArgumentException` for bad Parameter values, `InvalidOperationException` for Connection, setup and provider failures. Never throw `System.Exception`.
* Keep every name, limit and message in the project's one constants file, and use the same constants and message formatters in tests. Parameter display names used as template keys must come from there too.
* Never hard-code, log or return secrets. Do not echo token endpoint responses in errors. Log counts and identifiers, not payloads.
* Share one static `HttpClient` over a `SocketsHttpHandler` with a `PooledConnectionLifetime`, with `Timeout` infinite and a per-request timeout applied through cancellation. Do not create one per request. Dispose requests, responses and other disposables. Do not use other static mutable state.
* Validate URLs, file paths and other untrusted input before using network, file-system or process APIs. A custom Node runs as trusted code inside the Runtime.

## Tests

* MSTest 4 in the matching `.Tests` project. Call Methods directly as ordinary C#: create the Node, build any Connection in code and await the Method.
* Keep test-only members out of production classes. For HTTP, the Connection exposes `protected internal virtual HttpClient GetHttpClient()`, and a test subclass overrides it with a client built on a fake `HttpMessageHandler` (see `OAuthConnector/AcmeCrm.Tests/AcmeCrmTestConnection.cs` and `FakeAcmeCrm.cs`). Tests must not call real services.
* Cover validation, return shapes, exact error messages, streaming (what happens before and after the Method returns), paging limits, input disposal, cancellation and token refresh. Use `Assert.ThrowsExactly` and `Assert.ThrowsExactlyAsync`.
* Retrieve every template in full through the Node's GetTemplates Methods and check the whole property tree: scalars have a `Sample`, collections have child `Properties` and no `Sample` or `Value`.
* Tests cannot reproduce how the Runtime supplies Connections, delegates or logging, so test the published Node in a development Workflow before using it in production.
