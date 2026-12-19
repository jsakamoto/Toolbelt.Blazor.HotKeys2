# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## What this repository is

The source of the `Toolbelt.Blazor.HotKeys2` NuGet package. It gives Blazor apps configuration-centric keyboard shortcuts. The library targets net8.0, net9.0, net10.0, and net11.0. It must keep working on Blazor Server, Blazor WebAssembly, and .NET 8+ render modes that switch between them.

## Commands

```shell
# Build the library (Release also packs a .nupkg into ./_dist)
dotnet build HotKeys2/Toolbelt.Blazor.HotKeys2.csproj
dotnet build HotKeys2/Toolbelt.Blazor.HotKeys2.csproj -c Release

# Unit tests (NUnit on Microsoft.Testing.Platform, all four TFMs)
dotnet test --project HotKeys2.Test/Toolbelt.Blazor.HotKeys2.Test.csproj

# A single unit test on one TFM
dotnet test --project HotKeys2.Test/Toolbelt.Blazor.HotKeys2.Test.csproj -f net10.0 --filter "FullyQualifiedName~HotKeysContextTest.GetHotKey_NotFound_Test"
```

`global.json` sets the test runner to Microsoft.Testing.Platform, so `dotnet test` takes MTP arguments directly (no `--` separator). The E2E project still uses VSTest on purpose (with MTP, some `ExcludeCustomElements_Test` cases did not run). Because of that, `dotnet test` refuses to run `HotKeys2.E2ETest` and reports "All projects must use that test runner". Run the E2E tests from Visual Studio Test Explorer with one of the files in `HotKeys2.E2ETest/.settings/*.runsettings` (they pick the browser and headless mode).

CI (`.github/workflows/unit-tests.yml`) runs only the unit tests.

## How the E2E tests get the library

The E2E tests do not use a project reference to the library.

1. `SampleSite.StartAsync` copies `SampleSites/` into a temporary folder under the test's bin folder (so the root `nuget.config` still applies).
2. It replaces `index.html` (Client) or `App.razor` (Server) with the `index.<tfm>.html` / `App.<tfm>.razor` variant, then runs `dotnet publish -c Release` and serves the result (`dotnet exec` for Server, the `dotnet-serve` local tool for WebAssembly). On net11.0 the Client project uses `Microsoft.AspNetCore.Components.Gateway` instead of the DevServer, but that only matters for `dotnet run`.
3. `SampleSites/Components/SampleSite.Components.csproj` references the `Toolbelt.Blazor.HotKeys2` package by version, because `Directory.Build.props` sets `BuildMode` to `no-test`. The root `nuget.config` adds `./_dist` as a package source.

So to test a library change end to end, pack it into `_dist` with a Release build, and make the package version in `SampleSite.Components.csproj` match. NuGet's global packages folder caches a version once it is restored, so a repacked nupkg with an unchanged version number may not be picked up.

## Architecture

### .NET side

- `HotKeys` is the scoped DI service (`AddHotKeys2()` in `HotKeysExtensions.cs`). `CreateContext()` returns a `HotKeysContext`. Its `KeyDown` event attaches a separate global keydown listener in JS only while someone subscribes.
- `HotKeysContext` holds the `HotKeyEntry` list. It creates its JS context once in the constructor (`_JSContextTask`). `Add()` is synchronous and returns `this` for chaining. The JS `register` call runs later as fire-and-forget (`async void RegisterAsync`), serialized by a `SemaphoreSlim`. Keep this ordering in mind when you change `Add`, `Remove`, or `DisposeAsync`.
- `HotKeyEntry` has two subclasses, `HotKeyEntryByKey` (matches `KeyboardEvent.key`, the produced character, Shift ignored) and `HotKeyEntryByCode` (matches `KeyboardEvent.code`, the physical key). Their modifier types are `ModKey` and `ModCode`. Changing `Disabled` or `PreventDefault` on an entry calls JS `update` through `HotKeyEntryState._NotifyStateChanged`.
- When JS calls `InvokeAction`, the entry runs the callback and then calls `IHandleEvent.HandleEventAsync` on the component that owns the callback (`action.Target`). This is what re-renders the component after a hotkey.
- `Extensions/JS.cs` imports the JS module and wraps every interop call in `InvokeSafeAsync`. That method and `SemaphoreSlimExtensions.InvokeAsync` silently swallow `JSDisconnectedException` and `OperationCanceledException`, assuming a Blazor Server circuit disconnect is the only source of cancellation. If you add a public API that takes a user `CancellationToken`, this assumption breaks.

### JavaScript side

- `HotKeys2/script.ts` is the source. TypeScript compiles it to `script.js`, and BuildBundlerMinifier (`bundleconfig.json`) minifies it to `wwwroot/script.min.js`. All three files are committed. Edit only `script.ts`, build, and commit the regenerated files too.
- Matching of key, modifiers, and exclusion (`Exclude` flags, `ExcludeSelector`, shadow DOM `composedPath()`) happens in JS. The `Exclude` and modifier enums in `script.ts` must stay in sync with the C# enums.
- `HotKeys.OnKeyDown` is called synchronously (`invokeMethod`) on WebAssembly so that its return value can decide `preventDefault`. On Server it is called asynchronously and cannot prevent the default.

### JS file loading and cache busting

`JS.ImportScriptAsync` imports `./_content/Toolbelt.Blazor.HotKeys2/script.min.js` and appends `?v=<version>` when the browser is online. The version comes from `VersionInfo.cs`, which `VersionInfo.targets` regenerates from `<Version>` in the csproj on every build. On net8/net9 it reads `navigator.onLine` through the `Toolbelt.Blazor.GetProperty.Script` package. On net10 and later it uses `IJSRuntime.GetValueAsync`.

Two runtime switches can turn behavior off.

- The `TOOLBELT_BLAZOR_HOTKEYS_JSCACHEBUSTING=0` environment variable disables the version query.
- For WebAssembly builds, `PackageSrc/Build/*.targets` (shipped in the package) emits `RuntimeHostConfigurationOption` feature switches. `ILLink.Substitutions.xml` then stubs `JS.ShowDeveloperGuide()` and `JS.CacheBustingEnabled()` at trim time. If you rename or change the signature of these methods, update the substitutions file too.

Members called only from JS (`OnKeyDown`, `InvokeAction`, the properties of `HotKeyEntryState`) are protected from trimming with `[DynamicDependency]`. Keep those attributes when you touch them, because the library is `IsTrimmable`.

### Generated code

`Key.List.cs` and `Code.List.cs` are generated by the T4 templates `Key.List.tt` and `Code.List.tt` from `HotKeys2/KeyList.csv`. To add a key or code, edit the CSV and rerun the templates. Do not edit the generated `.cs` files by hand.

## Conventions

- `<Version>` in `HotKeys2/Toolbelt.Blazor.HotKeys2.csproj` is the single source of the package version. At pack time, the package release notes are taken from the top section of `RELEASE-NOTES.txt`, so add a new `v.x.y.z` section there for each release.
- Public API overloads of `HotKeysContext.Add`, `Remove`, and `GetHotKey` come in a full matrix (Key/Code, with or without modifiers, each callback shape, `HotKeyOptions` or `description`/`exclude`). A new overload usually needs all its siblings.
- `work/` is an untracked local scratch folder (excluded in `.git/info/exclude`). It contains old copies of this repository, so ignore it when you search the code.
