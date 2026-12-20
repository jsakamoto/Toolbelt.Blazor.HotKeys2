using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

namespace Toolbelt.Blazor.HotKeys2.Test;

/// <summary>One recorded JS interop call.</summary>
public record JSCall(string Target, string Identifier, object?[] Args);

/// <summary>Records the JS interop calls and lets a test inject exceptions into chosen calls.</summary>
public class FakeJSLog
{
    private readonly List<JSCall> _Calls = [];

    private readonly Dictionary<(string Target, string Identifier), Func<Exception>> _Failures = [];

    private int _NextId = 0;

    public const string Runtime = "runtime";

    public const string Module = "module";

    public const string Context = "context";

    public JSCall[] Calls { get { lock (this._Calls) return [.. this._Calls]; } }

    public JSCall[] CallsOf(string target, string identifier)
        => this.Calls.Where(c => c.Target == target && c.Identifier == identifier).ToArray();

    public JSCall[] ContextCalls => this.Calls.Where(c => c.Target == Context).ToArray();

    public void FailOn(string target, string identifier, Func<Exception> exceptionFactory)
    {
        lock (this._Calls) this._Failures[(target, identifier)] = exceptionFactory;
    }

    internal int NextId() => Interlocked.Increment(ref this._NextId);

    internal void Record(string target, string identifier, object?[]? args)
    {
        Func<Exception>? failure;
        lock (this._Calls)
        {
            this._Calls.Add(new JSCall(target, identifier, args ?? []));
            this._Failures.TryGetValue((target, identifier), out failure);
        }
        if (failure != null) throw failure();
    }

    /// <summary>Polls until the condition becomes true, or fails the test after the timeout.</summary>
    public static async Task WaitUntilAsync(Func<bool> condition, string description, int timeoutMilliseconds = 5000)
    {
        var limit = DateTime.UtcNow.AddMilliseconds(timeoutMilliseconds);
        while (!condition())
        {
            if (DateTime.UtcNow > limit) Assert.Fail("Timed out while waiting for: " + description);
            await Task.Delay(5);
        }
    }
}

public class FakeJSRuntime : IJSRuntime
{
    public FakeJSLog Log { get; } = new();

    public FakeJSObjectReference Module { get; }

    public FakeJSObjectReference Context { get; }

    public FakeJSRuntime()
    {
        this.Module = new FakeJSObjectReference(this.Log, FakeJSLog.Module, null!);
        this.Context = new FakeJSObjectReference(this.Log, FakeJSLog.Context, null!);
        this.Module.Next = this.Context;
    }

    public async ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
    {
        await Task.Yield();
        this.Log.Record(FakeJSLog.Runtime, identifier, args);
        return identifier switch
        {
            "import" => (TValue)(object)this.Module,
            "Toolbelt.Blazor.getProperty" => (TValue)(object)true,
            _ => default!,
        };
    }

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
        => this.InvokeAsync<TValue>(identifier, args);

#if NET10_0_OR_GREATER
    public ValueTask<TValue> GetValueAsync<TValue>(string identifier) => this.GetValueAsync<TValue>(identifier, CancellationToken.None);

    public async ValueTask<TValue> GetValueAsync<TValue>(string identifier, CancellationToken cancellationToken)
    {
        await Task.Yield();
        this.Log.Record(FakeJSLog.Runtime, "getValue:" + identifier, null);
        return (TValue)(object)true;
    }
#endif
}

public class FakeJSObjectReference(FakeJSLog log, string target, FakeJSObjectReference next) : IJSObjectReference
{
    /// <summary>The object that "createContext" returns.</summary>
    public FakeJSObjectReference Next { get; set; } = next;

    public int DisposeCount { get; private set; }

    public async ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
    {
        await Task.Yield();
        log.Record(target, identifier, args);
        return identifier switch
        {
            "createContext" => (TValue)(object)this.Next,
            "register" => (TValue)(object)log.NextId(),
            _ => default!,
        };
    }

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
        => this.InvokeAsync<TValue>(identifier, args);

    public ValueTask DisposeAsync()
    {
        this.DisposeCount++;
        return ValueTask.CompletedTask;
    }
}

public record LogEntry(LogLevel Level, Exception? Exception, string Message);

public class RecordingLogger : ILogger
{
    private readonly List<LogEntry> _Entries = [];

    public LogEntry[] Entries { get { lock (this._Entries) return [.. this._Entries]; } }

    public LogEntry[] Errors => this.Entries.Where(e => e.Level >= LogLevel.Error).ToArray();

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        lock (this._Entries) this._Entries.Add(new LogEntry(logLevel, exception, formatter(state, exception)));
    }
}
