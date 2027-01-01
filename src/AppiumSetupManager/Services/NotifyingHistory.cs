using AppiumSetupManager.Core.Infrastructure;
using AppiumSetupManager.Core.Models;

namespace AppiumSetupManager.Services;

/// <summary>
/// Passes everything to the real history store and announces each new entry. Every install, update,
/// repair and environment change is recorded there, so this is the one place that sees them all.
/// </summary>
public sealed class NotifyingHistory(IHistoryService inner) : IHistoryService
{
    /// <summary>Type, title and summary of the new entry. Raised on whichever thread recorded it.</summary>
    public event Action<HistoryEntryType, string, string?>? Recorded;

    public async Task RecordAsync(HistoryEntryType type, string title, string? summary = null, string? rollbackTargetId = null, CancellationToken ct = default)
    {
        try { await inner.RecordAsync(type, title, summary, rollbackTargetId, ct).ConfigureAwait(false); }
        finally { Recorded?.Invoke(type, title, summary); }
    }

    public Task<IReadOnlyList<HistoryEntry>> ListAsync(CancellationToken ct = default) => inner.ListAsync(ct);
}
