namespace Shipment.Application.Common;

internal static class Ages
{
    /// <summary>Whole minutes since an instant; null when there is none.</summary>
    public static int? Minutes(DateTimeOffset now, DateTimeOffset? since) =>
        since is { } at ? (int)Math.Round((now - at).TotalMinutes) : null;
}
