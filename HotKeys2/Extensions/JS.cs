using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

namespace Toolbelt.Blazor.HotKeys2.Extensions;

[SuppressMessage("Usage", "CA2254:Template should be a static expression")]
internal static class JS
{
    private static bool ShowDeveloperGuide() => true;

    private static bool CacheBustingEnabled() => Environment.GetEnvironmentVariable("TOOLBELT_BLAZOR_HOTKEYS_JSCACHEBUSTING") != "0";

#if NET10_0_OR_GREATER
    public static Task<IJSObjectReference> ImportScriptAsync(this IJSRuntime jsRuntime, ILogger logger)
    {
        var cacheBustingQueryAsync = CacheBustingEnabled() ?
            jsRuntime.GetValueAsync<bool>("navigator.onLine").AsTask().ContinueWith(static task => task.GetAwaiter().GetResult() ? "?v=" + VersionInfo.VersionText : "") :
            Task.FromResult("");

        return cacheBustingQueryAsync
            .ContinueWith(task => jsRuntime.InvokeAsync<IJSObjectReference>("import", "./_content/Toolbelt.Blazor.HotKeys2/script.min.js" + task.GetAwaiter().GetResult()).AsTask())
            .Unwrap();
    }
#else
    public static async ValueTask<IJSObjectReference> ImportScriptAsync(this IJSRuntime jsRuntime, ILogger logger)
    {
        var scriptPath = "./_content/Toolbelt.Blazor.HotKeys2/script.min.js";
        try
        {
            var isOnLine = await jsRuntime.InvokeAsync<bool>("Toolbelt.Blazor.getProperty", "navigator.onLine");
            if (isOnLine) scriptPath += "?v=" + VersionInfo.VersionText;
        }
        catch (JSException e)
        {
            if (ShowDeveloperGuide())
            {
                if (e.Message.StartsWith("Could not find 'Toolbelt.Blazor.getProperty'"))
                {
                    logger.LogWarning(e.Message);
                    logger.LogWarning("Please see also: https://github.com/jsakamoto/Toolbelt.Blazor.HotKeys2/issues/17#issuecomment-2195830001");
                }
                else logger.LogError(e, e.Message);
            }
            else logger.LogError(e, e.Message);
        }

        return await jsRuntime.InvokeAsync<IJSObjectReference>("import", scriptPath);
    }
#endif

    public static async ValueTask InvokeSafeAsync(Func<ValueTask> action, ILogger logger)
    {
        try { await action(); }
        catch (JSDisconnectedException) { }
        // NOTE: The following catches assume cancellations only originate from Blazor circuit disconnect.
        // If a public API that accepts a user-supplied CancellationToken is ever added,
        // these catches will also silently swallow user-driven cancellations - redesign required.
        catch (OperationCanceledException) { }
        catch (AggregateException ex) when (ex.Flatten().InnerExceptions.All(e => e is OperationCanceledException)) { }
        catch (Exception ex) { logger.LogError(ex, ex.Message); }
    }
}
