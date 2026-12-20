namespace Shipment.Tests.Support;

/// <summary>
/// The cases of a theory by name. The theory takes the name (it is what the report shows, one line per case) and looks
/// its case up.
/// </summary>
public sealed class Cases<T> : Dictionary<string, T>
{
    public TheoryData<string> Names => [.. Keys];
}
