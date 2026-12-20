# Blazor HotKeys2

[![NuGet Package](https://img.shields.io/nuget/v/Toolbelt.Blazor.HotKeys2.svg)](https://www.nuget.org/packages/Toolbelt.Blazor.HotKeys2/) [![unit tests](https://github.com/jsakamoto/Toolbelt.Blazor.HotKeys2/actions/workflows/unit-tests.yml/badge.svg)](https://github.com/jsakamoto/Toolbelt.Blazor.HotKeys2/actions/workflows/unit-tests.yml) [![Discord](https://img.shields.io/discord/798312431893348414?style=flat&logo=discord&logoColor=white&label=Blazor%20Community&labelColor=5865f2&color=gray)](https://discord.com/channels/798312431893348414/1202165955900473375)

## Summary

This is a class library that provides configuration-centric keyboard shortcuts for your Blazor apps.  
**(This library is a successor of [the "Blazor HotKeys" library](https://github.com/jsakamoto/Toolbelt.Blazor.HotKeys).)**

![movie](https://raw.githubusercontent.com/jsakamoto/Toolbelt.Blazor.HotKeys2/master/.assets/movie-001.gif)

- [Live demo](https://jsakamoto.github.io/Toolbelt.Blazor.HotKeys2/)

You declare pairs of a key combination and a callback method, like this.

```csharp
// The "OnSelectAll" method will be invoked when the user types "Ctrl + A".
_hotKeysContext = this.HotKeys.CreateContext()
  .Add(ModCode.Ctrl, Code.A, OnSelectAll)
  .Add(...)
  ...;
```

The hotkeys work in the whole page by default. You can also make them work only in a specific element, such as "Ctrl + Enter" in a chat input box. (See [Hotkeys that work only in a specific element](#hotkeys-that-work-only-in-a-specific-element).)

## Supported Blazor versions

This library supports Blazor on .NET 8.0, 9.0, 10.0, 11.0, or later. It works on Blazor Server, Blazor WebAssembly, and Blazor Web Apps with any interactive render mode.

## Getting started

### 1. Install the package

```shell
> dotnet add package Toolbelt.Blazor.HotKeys2
```

### 2. Register the service

Register the `HotKeys` service in the DI container.

```csharp
// Program.cs
using Toolbelt.Blazor.Extensions.DependencyInjection; // 👈 1. Add this line
...
builder.Services.AddHotKeys2(); // 👈 2. Add this line
...
```

If your Blazor Web App uses the WebAssembly or Auto render mode, add these lines to the `Program.cs` of the client project too.

### 3. Use hotkeys in your component

The following is a complete component that uses a hotkey.

```razor
@page "/"
@implements IAsyncDisposable
@using Toolbelt.Blazor.HotKeys2
@inject HotKeys HotKeys

@code {

  private HotKeysContext? _hotKeysContext;

  protected override void OnAfterRender(bool firstRender)
  {
    if (firstRender)
    {
      _hotKeysContext = this.HotKeys.CreateContext()
        .Add(ModCode.Ctrl | ModCode.Shift, Code.A, FooBar, new() { Description = "do foo bar." });
    }
  }

  private void FooBar() // 👈 This will be invoked when the user types "Ctrl + Shift + A".
  {
    // Do something here.
  }

  public async ValueTask DisposeAsync()
  {
    if (_hotKeysContext != null)
    {
      await _hotKeysContext.DisposeAsync();
    }
  }
}
```

The code does the following things.

1. **Inject the `HotKeys` service.** You can also put `@using Toolbelt.Blazor.HotKeys2` in your `_Imports.razor` file instead of each component.
2. **Create a hotkeys context in the `OnAfterRender()` method.** The `CreateContext()` method returns a `HotKeysContext` object, and you add hotkeys to it with the `Add()` method. The `Add()` method returns the same context, so you can chain the calls. Call `CreateContext()` in the `OnAfterRender()` or `OnAfterRenderAsync()` method when `firstRender` is true. This library uses JavaScript to watch the keyboard, and JavaScript is not available during prerendering.
3. **Dispose of the context when the component is disposed.** Keep the `HotKeysContext` object in a field, and call its `DisposeAsync()` method in the `DisposeAsync()` method of the component. If you forget this, the hotkeys keep working after the user leaves the page.

When the callback method belongs to the component, the component re-renders automatically after the method runs, like after a Blazor event handler.

> [!NOTE]  
> The callback method can be an async method, such as `async Task FooBarAsync()` or `async ValueTask FooBarAsync()`.

> [!NOTE]  
> The callback method can take the hotkey entry as an argument. It is a `HotKeyEntryByCode` object for a hotkey added with `Code`, and a `HotKeyEntryByKey` object for a hotkey added with `Key`.

## Defining hotkeys

### `Code` or `Key`

There are two ways to specify the key of a hotkey. One is the `Code` class with the `ModCode` modifier flags, and the other is the `Key` class with the `ModKey` modifier flags.

#### `Code` (the physical key)

A hotkey added with the `Code` class is based on **the physical location of the key**.

For example, a hotkey added by `Add(ModCode.Shift, Code.A, callback)` is invoked when the user presses the "Shift" key and the key printed "A" on its key top. It doesn't matter whether Caps Lock is on or off, and it doesn't matter which character is typed, "a" or "A".

I recommend the `Code` class in the following cases.

- The hotkeys use letter or number keys.
- The hotkeys need to tell the left and right Shift, Control, Alt, or Meta keys apart.
- The hotkeys use the Shift key.

#### `Key` (the typed character)

A hotkey added with the `Key` class is based on **the character** that the key press types.

For example, a hotkey added by `Add(Key.Question, callback)` is invoked when the user presses any key combination that types the `?` character. This doesn't depend on the keyboard layout. On a US keyboard, the user types `?` with "Shift + /". But on a Czech keyboard, the user types it with "Shift + ,". So you should not add a hotkey for `?` with the `Code` class, like `Add(ModCode.Shift, Code.Slash, ...)`.

Because of this, the `Key` class ignores the Shift key, and the `ModKey` flags have no `Shift` flag. The Shift key often changes the typed character itself, so including it would make the hotkeys depend on the keyboard layout again.

I recommend the `Key` class in the following cases.

- The hotkeys use symbols, such as `?`, `@`, and `#`.
- The hotkeys don't care whether the Shift key is pressed or not.

### Options of a hotkey

The `Add()` method takes a `HotKeyOptions` object as the last argument. It has the following properties.

| Property | Default value | Description |
| --- | --- | --- |
| `Description` | `""` | The description of the hotkey. You can use it to show a list of the hotkeys to the user. (See [Showing a list of the hotkeys](#showing-a-list-of-the-hotkeys).) |
| `Exclude` | `Exclude.Default` | The kinds of elements in which the hotkey doesn't work. (See [Disabling hotkeys depending on the focused element](#disabling-hotkeys-depending-on-the-focused-element).) |
| `ExcludeSelector` | `""` | A CSS selector of the elements in which the hotkey doesn't work. |
| `PreventDefault` | `true` | Prevents the default action of the browser for the key when the hotkey is invoked. |
| `Disabled` | `false` | Disables the hotkey. |
| `StopPropagation` | `false` | Stops the propagation of the keyboard event when the hotkey is invoked. (See [Hotkeys that work only in a specific element](#hotkeys-that-work-only-in-a-specific-element).) |

```csharp
_hotKeysContext = this.HotKeys.CreateContext()
  .Add(ModCode.Ctrl, Code.A, OnCtrlA, new() { Description = "Select all.", PreventDefault = false })
  .Add(ModCode.Ctrl, Code.S, OnCtrlS, new() { Disabled = true });
```

In the above code, the `OnCtrlA` method is invoked when the user types "Ctrl + A", but the browser also does its default action for "Ctrl + A". On the other hand, the `OnCtrlS` method is not invoked when the user types "Ctrl + S", because the hotkey is disabled at first. You can change `PreventDefault`, `Disabled`, and `StopPropagation` later. (See [Changing the state of a hotkey later](#changing-the-state-of-a-hotkey-later).)

The `Add()` method also has a shorter form that takes the description and the exclude flags as optional arguments.

```csharp
_hotKeysContext = this.HotKeys.CreateContext()
  .Add(ModCode.Ctrl, Code.A, OnCtrlA, "Select all.", Exclude.InputNonText | Exclude.TextArea);
```

### Disabling hotkeys depending on the focused element

The `Exclude` property is a combination of the following flags. The hotkey doesn't work while an element of the specified kinds has focus.

| Flag | Elements |
| --- | --- |
| `Exclude.InputText` | `<input>` elements for text, such as `type="text"`, `type="password"`, and `type="email"` |
| `Exclude.InputNonText` | `<input>` elements not for text, such as `type="button"`, `type="checkbox"`, and `type="radio"` |
| `Exclude.TextArea` | `<textarea>` elements |
| `Exclude.ContentEditable` | Elements with the `contenteditable` attribute |
| `Exclude.None` | None |

The default value is `Exclude.Default`, which is the same as the following combination.

```csharp
Exclude.InputText | Exclude.InputNonText | Exclude.TextArea
```

This means that hotkeys don't work in `<input>` (of any type) and `<textarea>` elements by default. This prevents hotkeys from stealing the keys that the user types into a form.

If you want a hotkey to work even in `<input type="text">` elements, remove the `Exclude.InputText` flag like this.

```csharp
_hotKeysContext = this.HotKeys.CreateContext()
  .Add(Code.A, OnKeyDownA, new() {
    // 👇 Specify the "Exclude" property of the options.
    Exclude = Exclude.InputNonText | Exclude.TextArea })
  ...
```

You can also specify the elements in which the hotkey doesn't work with a CSS selector, by the `ExcludeSelector` property. The selector is matched against the focused element itself, so add ` *` to match the elements inside an area.

```csharp
_hotKeysContext = this.HotKeys.CreateContext()
  .Add(Code.A, OnKeyDownA, new() {
    // 👇 Specify the CSS selector to the "ExcludeSelector" property of the options.
    ExcludeSelector = ".disabled-hotkeys-area *" })
  ...
```

### Hotkeys that work only in a specific element

If you pass an `ElementReference` to the `CreateContext()` method, the hotkeys of that context work only when the keyboard event happens in that element or its descendant elements. This is useful for keyboard shortcuts of a specific element, such as sending a message with "Ctrl + Enter" in a chat input box.

```razor
<textarea @ref="_messageInput" @bind="_message"></textarea>

@code {
  private ElementReference _messageInput;

  private HotKeysContext? _hotKeysContext;

  protected override void OnAfterRender(bool firstRender)
  {
    if (firstRender)
    {
      // 👇 Pass the ElementReference to the CreateContext() method.
      _hotKeysContext = this.HotKeys.CreateContext(_messageInput)
        .Add(ModCode.Ctrl, Code.Enter, SendMessage);
    }
  }
  ...
}
```

Please keep the following points in mind.

- An `ElementReference` is available only after the element has been rendered. This is one more reason to call the `CreateContext()` method in the `OnAfterRender()` method. If you pass an `ElementReference` that is not captured yet, the method throws an `ArgumentException`.
- The `Exclude` flags are not applied to the element you passed. That is why the code above works in the `<textarea>` element, even though the default `Exclude` flags include `Exclude.TextArea`. The `Exclude` flags are still applied to its descendant elements. The `ExcludeSelector` is applied to all elements, including the element you passed. If the element you passed is a shadow host, the `Exclude` flags are not applied to the elements inside its shadow tree either. This is because the browser reports the shadow host as the target of the event.
- If Blazor re-creates the element, for example because of an `@if` block or the `@key` directive, the context keeps watching the old element. In that case, dispose of the context and create a new one.
- After the hotkey is invoked, the keyboard event still bubbles up to the document. So the hotkeys of the other contexts, which are created by `CreateContext()` without arguments, may also be invoked. To prevent this, set the `StopPropagation` property of the options to `true`.

```csharp
_hotKeysContext = this.HotKeys.CreateContext(_messageInput)
  // 👇 Stop the propagation of the keyboard event when this hotkey is invoked.
  .Add(ModCode.Ctrl, Code.Enter, SendMessage, new() { StopPropagation = true });
```

The `StopPropagation` property stops the propagation of the keyboard event only when the hotkey is invoked. Note that it also stops the `@onkeydown` event handlers of Blazor for that key, because Blazor receives those events on the document.

### Hotkeys during IME composition

While the user is composing text with an IME (Input Method Editor), for example to type Japanese or Chinese, no hotkey is invoked. So pressing the Enter key to confirm an IME conversion does not invoke the hotkey of the Enter key.

## Working with the added hotkeys

### Finding a hotkey

The `GetHotKey()` method of the `HotKeysContext` object returns the hotkey entry that you added.

```csharp
var hotKeyCtrlA = _hotKeysContext.GetHotKey(ModCode.Ctrl, Code.A);
```

The `GetHotKey()` method and the `Remove()` method (described later) find a hotkey entry with the following rules.

1. They look for the entries whose key (or code) and modifiers match.
2. If no entry matches, they throw a `KeyNotFoundException`.
3. If two or more entries match, they narrow them down by the `exclude` and `excludeSelector` arguments, and then by the `description` argument. If you omit these arguments, their default values are used for this.
4. If they still can't find a single entry, they throw an `ArgumentException`.

So you don't need to pass the same options that you used in the `Add()` method, as long as the key and modifiers find a single entry.

```csharp
_hotKeysContext = this.HotKeys.CreateContext()
  .Add(Code.A, OnKeyDownAForTextArea, exclude: Exclude.InputNonText | Exclude.InputText)
  .Add(Code.A, OnKeyDownAForInputText, exclude: Exclude.InputNonText | Exclude.TextArea)
  .Add(Code.B, OnKeyDownB, exclude: Exclude.None);

// This finds the "B" hotkey, even though the "exclude" argument is different.
var hotKeyB = _hotKeysContext.GetHotKey(Code.B);

// This throws an ArgumentException, because two entries match "A".
var hotKeyA = _hotKeysContext.GetHotKey(Code.A);

// This finds the second "A" hotkey.
var hotKeyA2 = _hotKeysContext.GetHotKey(Code.A, exclude: Exclude.InputNonText | Exclude.TextArea);
```

### Changing the state of a hotkey later

The `State` property of a hotkey entry has the `PreventDefault`, `Disabled`, and `StopPropagation` properties. When you change them, the change takes effect immediately.

```csharp
var hotKeyCtrlA = _hotKeysContext.GetHotKey(ModCode.Ctrl, Code.A);
var hotKeyCtrlS = _hotKeysContext.GetHotKey(ModCode.Ctrl, Code.S);

// Prevent the default action of the browser for "Ctrl + A" from now on.
hotKeyCtrlA.State.PreventDefault = true;

// Enable the "Ctrl + S" hotkey.
hotKeyCtrlS.State.Disabled = false;
```

If you pass the same `HotKeyOptions` object to more than one `Add()` call, those hotkeys share one state. The `State` properties of those entries are the same object. When you change `Disabled`, `PreventDefault`, or `StopPropagation` on the options object or on the `State` of one entry, all of those hotkeys change.

```csharp
var options = new HotKeyOptions();
_hotKeysContext = this.HotKeys.CreateContext()
  .Add(Code.A, OnKeyDownA, options)
  .Add(Code.B, OnKeyDownB, options);

// This disables both the "A" hotkey and the "B" hotkey.
options.Disabled = true;
```

The other properties, such as `Description` and `Exclude`, are copied when you call `Add()`. Changing them later has no effect.

### Removing hotkeys

The `Remove()` method of the `HotKeysContext` object removes a hotkey entry. It finds the entry with the same rules as the `GetHotKey()` method. (See [Finding a hotkey](#finding-a-hotkey).)

```csharp
_hotKeysContext.Remove(ModCode.Ctrl, Code.A);
```

The `Remove()` method also has an overload that takes a filter function. It removes all the hotkey entries that the filter function returns.

```csharp
// This removes all the hotkey entries for "Code.A",
// regardless of the modifiers, the exclude options, and so on.
_hotKeysContext.Remove(entries =>
{
  return entries.Where(e => e is HotKeyEntryByCode codeEntry && codeEntry.Code == Code.A);
});
```

### Showing a list of the hotkeys

This library doesn't provide a "cheat sheet" UI, unlike ["angular-hotkeys"](https://github.com/chieffancypants/angular-hotkeys). Instead, the `HotKeyEntries` property of the `HotKeysContext` object gives you all the hotkey entries, so you can build your own UI.

The `ToString()` method of a hotkey entry returns its key combination and description.

```razor
<ul>
    @foreach (var entry in _hotKeysContext.HotKeyEntries)
    {
        <li>@entry</li>
    }
</ul>
```

The rendering result is like this.

```
- Shift + Ctrl + A: do foo bar.
- ...
```

You can also use `entry.ToString("{0}")` to get only the key combination, and `entry.ToString("{1}")` to get only the description.

## Handling all key presses with the `KeyDown` event

If you want to handle every key press instead of specific hotkeys, subscribe to the `KeyDown` event of the `HotKeys` service. It is raised for every key press in the page, except during IME composition.

```csharp
protected override void OnAfterRender(bool firstRender)
{
  if (firstRender) this.HotKeys.KeyDown += this.HotKeys_KeyDown;
}

private void HotKeys_KeyDown(object? sender, HotKeyDownEventArgs e)
{
  // "e.Code" and "e.Key" are the "code" and "key" properties of the keyboard event.
  if (e.Modifiers == ModCode.Ctrl && e.Code == "KeyS")
  {
    // Do something here.
  }
}

public async ValueTask DisposeAsync()
{
  // 👇 Don't forget to unsubscribe.
  this.HotKeys.KeyDown -= this.HotKeys_KeyDown;
}
```

The component doesn't re-render automatically after the event handler. Call `StateHasChanged()` if you change the UI.

You can set `e.PreventDefault` to `true` to prevent the default action of the browser, but only on Blazor WebAssembly. On Blazor Server, it throws an `InvalidOperationException`, because the event reaches the server after the browser has finished handling the key. (The `PreventDefault` option of a hotkey works on both, because it is decided in the browser.)

## JavaScript file cache busting

This library loads a JavaScript file to handle keyboard events. When you update this library to a newer version, the browser may still use the old JavaScript file in its cache, and this can cause unexpected behavior. To prevent this, the library appends a version query string to the URL of the JavaScript file.

### .NET 8 and 9

The version query string is always appended, regardless of the hosting model.

### .NET 10 or later

The version query string is appended by default. To stop it, set the `TOOLBELT_BLAZOR_HOTKEYS_JSCACHEBUSTING` environment variable to `0`.

```csharp
// Program.cs
...
using Toolbelt.Blazor.Extensions.DependencyInjection;

// 👇 Add this line to stop appending the version query string to the HotKeys2 JavaScript file URL.
Environment.SetEnvironmentVariable("TOOLBELT_BLAZOR_HOTKEYS_JSCACHEBUSTING", "0");

var builder = WebApplication.CreateBuilder(args);
...
```

**However,** in a published Blazor WebAssembly app, the version query string is always appended, regardless of this environment variable. To stop it there, set the `ToolbeltBlazorHotKeys2JavaScriptCacheBusting` MSBuild property to `false` in the project file of the Blazor WebAssembly app.

```xml
<PropertyGroup>
  <ToolbeltBlazorHotKeys2JavaScriptCacheBusting>false</ToolbeltBlazorHotKeys2JavaScriptCacheBusting>
</PropertyGroup>
```

### Why is the version query string appended by default?

.NET 9 or later can import JavaScript files with a fingerprint in their file names through import maps. So in .NET 10 or later Blazor apps, you may think that the version query string is not needed.

However, I recommend keeping the default behavior. Published Blazor WebAssembly standalone apps don't include import map entries for JavaScript files from NuGet packages. So without the version query string, the behavior would be different between development and production, and between hosting models. This can cause problems that are hard to find, especially in apps that use the Auto render mode.

## Release notes

[Release notes](https://github.com/jsakamoto/Toolbelt.Blazor.HotKeys2/blob/master/RELEASE-NOTES.txt)

## License

[Mozilla Public License Version 2.0](https://github.com/jsakamoto/Toolbelt.Blazor.HotKeys2/blob/master/LICENSE)
