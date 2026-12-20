using Shipment.Domain.Common;

namespace Shipment.Web.Presentation;

/// <summary>
/// Calls a handler for a page and answers with the message to show, or null when it went well. A refusal is shown as it
/// is; an exception (the database is gone, a bug) is logged and becomes a general message, so the page or the dialog
/// stays open with what was typed and the button works again.
/// </summary>
public sealed partial class Attempt(ILogger<Attempt> logger)
{
    private const string NotSaved = "This could not be saved. Try again in a moment.";
    private const string NotRefreshed = "The page could not be refreshed. Reload it.";

    public async Task<string?> SaveAsync<TResult>(Func<Task<TResult>> save)
        where TResult : Result
    {
        try
        {
            return (await save()).Error?.Message;
        }
        catch (Exception exception)
        {
            LogFailure(exception, "save");
            return NotSaved;
        }
    }

    /// <summary>
    /// A save from a page, not a dialog: the page is read again also after a refusal, because a stale row is why most of
    /// them happen.
    /// </summary>
    public async Task<string?> SaveAsync<TResult>(Func<Task<TResult>> save, Func<Task> reload)
        where TResult : Result
    {
        var refused = await SaveAsync(save);
        var notRefreshed = await LoadAsync(reload, NotRefreshed);
        return refused ?? notRefreshed;
    }

    /// <summary>A read that fails alone: a card, a step of the wizard, a timer's refresh (ADR 0010).</summary>
    public async Task<string?> LoadAsync(Func<Task> load, string message)
    {
        try
        {
            await load();
            return null;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogFailure(exception, "load");
            return message;
        }
    }

    [LoggerMessage(LogLevel.Error, "A page could not {Action} its data")]
    private partial void LogFailure(Exception exception, string action);
}
