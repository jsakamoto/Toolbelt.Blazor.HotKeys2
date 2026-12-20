using Microsoft.JSInterop;

namespace Toolbelt.Blazor.HotKeys2.Test;

public class HotKeysContextJSInteropTest
{
    private static async Task WaitForRegistrationsAsync(FakeJSRuntime js, int count)
        => await FakeJSLog.WaitUntilAsync(() => js.Log.CallsOf(FakeJSLog.Context, "register").Length >= count, $"{count} register call(s)");

    private static async Task WaitForUpdatesAsync(FakeJSRuntime js, int count)
        => await FakeJSLog.WaitUntilAsync(() => js.Log.CallsOf(FakeJSLog.Context, "update").Length >= count, $"{count} update call(s)");

    // Lets any unexpected extra background call show up before the test asserts that none happened.
    private static async Task SettleAsync() => await Task.Delay(100);

    [Test]
    public async Task Add_RegistersEachEntryOnce_Test()
    {
        // Given
        var js = new FakeJSRuntime();
        await using var context = new HotKeysContext(js, new RecordingLogger());

        // When
        context.Add(ModKey.Ctrl, Key.F1, () => { }).Add(Code.A, () => { });
        await WaitForRegistrationsAsync(js, 2);
        await SettleAsync();

        // Then
        var registers = js.Log.CallsOf(FakeJSLog.Context, "register");
        registers.Length.Is(2);

        var byKey = context.GetHotKey(ModKey.Ctrl, Key.F1);
        var byCode = context.GetHotKey(Code.A);
        var first = registers.Single(r => (string)r.Args[3]! == "F1");
        first.Args[1].Is(byKey.Mode);
        first.Args[2].Is((int)ModKey.Ctrl);
        first.Args[3].Is("F1");
        var second = registers.Single(r => (string)r.Args[3]! == byCode._KeyEntry);
        second.Args[1].Is(byCode.Mode);
        second.Args[2].Is(0);
        byKey.Mode.Is(HotKeyMode.ByKey);
        byCode.Mode.Is(HotKeyMode.ByCode);
        byKey.Id.IsNot(byCode.Id);
        byKey.Id.Is(1);
    }

    [Test]
    public async Task StateChange_CallsUpdateWithNewState_Test()
    {
        // Given
        var js = new FakeJSRuntime();
        await using var context = new HotKeysContext(js, new RecordingLogger());
        context.Add(Key.F1, () => { });
        await WaitForRegistrationsAsync(js, 1);
        var entry = context.GetHotKey(Key.F1);

        // When/Then
        entry.State.Disabled = true;
        await WaitForUpdatesAsync(js, 1);
        var updates = js.Log.CallsOf(FakeJSLog.Context, "update");
        updates[0].Args[0].Is(entry.Id);
        updates[0].Args[1].IsSameReferenceAs(entry.State);
        entry.State.Disabled.IsTrue();

        entry.State.PreventDefault = false;
        await WaitForUpdatesAsync(js, 2);
        js.Log.CallsOf(FakeJSLog.Context, "update")[1].Args[0].Is(entry.Id);
        entry.State.PreventDefault.IsFalse();

        entry.State.StopPropagation = true;
        await WaitForUpdatesAsync(js, 3);
        js.Log.CallsOf(FakeJSLog.Context, "update")[2].Args[0].Is(entry.Id);
        entry.State.StopPropagation.IsTrue();
    }

    [Test]
    public async Task StateChange_WithSameValue_DoesNotCallUpdate_Test()
    {
        // Given
        var js = new FakeJSRuntime();
        await using var context = new HotKeysContext(js, new RecordingLogger());
        context.Add(Key.F1, () => { });
        await WaitForRegistrationsAsync(js, 1);
        var entry = context.GetHotKey(Key.F1);
        entry.State.Disabled = true;
        await WaitForUpdatesAsync(js, 1);

        // When
        entry.State.Disabled = true;
        entry.State.PreventDefault = true; // It is already true by default.
        entry.State.StopPropagation = false; // It is already false by default.
        await SettleAsync();

        // Then
        js.Log.CallsOf(FakeJSLog.Context, "update").Length.Is(1);
    }

    [Test]
    public async Task SharedOptions_ShareStateAndUpdateBothEntries_Test()
    {
        // Given
        var js = new FakeJSRuntime();
        await using var context = new HotKeysContext(js, new RecordingLogger());
        var options = new HotKeyOptions();
        context.Add(Key.F1, () => { }, options).Add(Key.F2, () => { }, options);
        await WaitForRegistrationsAsync(js, 2);
        var entry1 = context.GetHotKey(Key.F1);
        var entry2 = context.GetHotKey(Key.F2);
        entry1.State.IsSameReferenceAs(entry2.State);

        // When
        options.Disabled = true;
        await WaitForUpdatesAsync(js, 2);

        // Then
        var updates = js.Log.CallsOf(FakeJSLog.Context, "update");
        updates.Select(u => (int)u.Args[0]!).OrderBy(id => id).ToArray().Is(new[] { entry1.Id, entry2.Id }.OrderBy(id => id).ToArray());

        // When the change comes from the state that GetHotKey returns
        entry1.State.Disabled = false;
        await WaitForUpdatesAsync(js, 4);

        // Then
        js.Log.CallsOf(FakeJSLog.Context, "update").Skip(2).Select(u => (int)u.Args[0]!).OrderBy(id => id).ToArray()
            .Is(new[] { entry1.Id, entry2.Id }.OrderBy(id => id).ToArray());
    }

    [Test]
    public async Task SharedOptions_AfterRemove_UpdatesOnlyRemainingEntry_Test()
    {
        // Given
        var js = new FakeJSRuntime();
        await using var context = new HotKeysContext(js, new RecordingLogger());
        var options = new HotKeyOptions();
        context.Add(Key.F1, () => { }, options).Add(Key.F2, () => { }, options);
        await WaitForRegistrationsAsync(js, 2);
        var removedId = context.GetHotKey(Key.F1).Id;
        var remainingId = context.GetHotKey(Key.F2).Id;
        context.Remove(Key.F1);
        await FakeJSLog.WaitUntilAsync(() => js.Log.CallsOf(FakeJSLog.Context, "unregister").Length == 1, "unregister call");

        // When
        options.Disabled = true;
        await WaitForUpdatesAsync(js, 1);
        await SettleAsync();

        // Then
        var updates = js.Log.CallsOf(FakeJSLog.Context, "update");
        updates.Length.Is(1);
        updates[0].Args[0].Is(remainingId);
        updates[0].Args[0].IsNot(removedId);
    }

    [Test]
    public async Task Remove_CallsUnregisterWithEntryId_Test()
    {
        // Given
        var js = new FakeJSRuntime();
        await using var context = new HotKeysContext(js, new RecordingLogger());
        context.Add(Key.F1, () => { }).Add(Key.F2, () => { });
        await WaitForRegistrationsAsync(js, 2);
        var removedId = context.GetHotKey(Key.F2).Id;

        // When
        context.Remove(Key.F2);
        await FakeJSLog.WaitUntilAsync(() => js.Log.CallsOf(FakeJSLog.Context, "unregister").Length == 1, "unregister call");

        // Then
        js.Log.CallsOf(FakeJSLog.Context, "unregister").Single().Args.Is(new object?[] { removedId });
        Assert.Throws<KeyNotFoundException>(() => context.GetHotKey(Key.F2));
        context.GetHotKey(Key.F1).Id.IsNot(removedId);
    }

    [Test]
    public async Task DisposeAsync_UnregistersEveryEntryThenDisposesContext_Test()
    {
        // Given
        var js = new FakeJSRuntime();
        var context = new HotKeysContext(js, new RecordingLogger());
        context.Add(Key.F1, () => { }).Add(Key.F2, () => { }).Add(Code.A, () => { });
        await WaitForRegistrationsAsync(js, 3);
        var ids = context.HotKeyEntries.Select(e => e.Id).OrderBy(id => id).ToArray();

        // When
        await context.DisposeAsync();

        // Then
        var calls = js.Log.ContextCalls.Select(c => c.Identifier).ToArray();
        calls.Skip(3).Take(3).Is("unregister", "unregister", "unregister");
        calls.Last().Is("dispose");
        calls.Length.Is(7);
        js.Log.CallsOf(FakeJSLog.Context, "unregister").Select(c => (int)c.Args[0]!).OrderBy(id => id).ToArray().Is(ids);
        js.Context.DisposeCount.Is(1);
        context.HotKeyEntries.Any().IsFalse();
    }

    [Test]
    public async Task DisposeAsync_CalledTwice_IsHarmless_Test()
    {
        // Given
        var js = new FakeJSRuntime();
        var logger = new RecordingLogger();
        var context = new HotKeysContext(js, logger);
        context.Add(Key.F1, () => { });
        await WaitForRegistrationsAsync(js, 1);
        await context.DisposeAsync();
        var callCount = js.Log.Calls.Length;

        // When
        await context.DisposeAsync();

        // Then
        js.Log.Calls.Length.Is(callCount);
        js.Log.CallsOf(FakeJSLog.Context, "dispose").Length.Is(1);
        js.Context.DisposeCount.Is(1);
        logger.Errors.Length.Is(0);
    }

    [Test]
    public async Task Disconnected_OnImport_LogsNothingAndDisposeCompletes_Test()
    {
        // Given
        var js = new FakeJSRuntime();
        js.Log.FailOn(FakeJSLog.Runtime, "import", () => new JSDisconnectedException("disconnected"));
        var logger = new RecordingLogger();
        var context = new HotKeysContext(js, logger);
        context.Add(Key.F1, () => { });
        await FakeJSLog.WaitUntilAsync(() => js.Log.CallsOf(FakeJSLog.Runtime, "import").Length == 1, "import call");

        // When
        await context.DisposeAsync();

        // Then
        logger.Errors.Length.Is(0);
        js.Log.ContextCalls.Length.Is(0);
        Assert.Throws<KeyNotFoundException>(() => context.GetHotKey(Key.F1));
    }

    [Test]
    public async Task Disconnected_OnCreateContext_LogsNothingAndDisposeCompletes_Test()
    {
        // Given
        var js = new FakeJSRuntime();
        js.Log.FailOn(FakeJSLog.Module, "createContext", () => new JSDisconnectedException("disconnected"));
        var logger = new RecordingLogger();
        var context = new HotKeysContext(js, logger);
        context.Add(Key.F1, () => { });
        await FakeJSLog.WaitUntilAsync(() => js.Log.CallsOf(FakeJSLog.Module, "createContext").Length == 1, "createContext call");

        // When
        await context.DisposeAsync();

        // Then
        logger.Errors.Length.Is(0);
        js.Log.ContextCalls.Length.Is(0);
        Assert.Throws<KeyNotFoundException>(() => context.GetHotKey(Key.F1));
    }

    [Test]
    public async Task InvalidOperation_OnImport_LogsErrorAndDisposeCompletes_Test()
    {
        // Given
        var js = new FakeJSRuntime();
        js.Log.FailOn(FakeJSLog.Runtime, "import", () => new InvalidOperationException("import failed"));
        var logger = new RecordingLogger();
        var context = new HotKeysContext(js, logger);
        context.Add(Key.F1, () => { });
        await FakeJSLog.WaitUntilAsync(() => logger.Errors.Length >= 1, "an error log");

        // When
        await context.DisposeAsync();

        // Then
        logger.Errors.Length.IsNot(0);
        logger.Errors.All(e => e.Exception is InvalidOperationException).IsTrue();
        logger.Errors.First().Message.Is("import failed");
        js.Log.ContextCalls.Length.Is(0);
        Assert.Throws<KeyNotFoundException>(() => context.GetHotKey(Key.F1));
    }

    [Test]
    public async Task InvalidOperation_OnCreateContext_LogsErrorAndDisposeCompletes_Test()
    {
        // Given
        var js = new FakeJSRuntime();
        js.Log.FailOn(FakeJSLog.Module, "createContext", () => new InvalidOperationException("createContext failed"));
        var logger = new RecordingLogger();
        var context = new HotKeysContext(js, logger);
        context.Add(Key.F1, () => { });
        await FakeJSLog.WaitUntilAsync(() => logger.Errors.Length >= 1, "an error log");

        // When
        await context.DisposeAsync();

        // Then
        logger.Errors.Length.IsNot(0);
        logger.Errors.All(e => e.Exception is InvalidOperationException).IsTrue();
        logger.Errors.First().Message.Is("createContext failed");
        js.Log.ContextCalls.Length.Is(0);
        Assert.Throws<KeyNotFoundException>(() => context.GetHotKey(Key.F1));
    }
}
