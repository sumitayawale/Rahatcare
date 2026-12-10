namespace ElderCare.Tests;

/// <summary>Hand-written test clock (CR-005/006): time only moves when a test says so.</summary>
public sealed class FakeClock(DateTimeOffset start) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = start;
    public override DateTimeOffset GetUtcNow() => Now;
    public void Advance(TimeSpan by) => Now += by;
}
