namespace TSQR.ToolLibrary.IntegrationTests.Support;

public sealed class ConcurrentWriteHook
{
    private int _armed;

    public void Arm() => Interlocked.Exchange(ref _armed, 1);

    public void Disarm() => Interlocked.Exchange(ref _armed, 0);

    public bool TryConsume() => Interlocked.Exchange(ref _armed, 0) == 1;
}
