namespace GameProject.Server.Protocol;

internal sealed class MatchReplicationSequence
{
    private ulong _value;

    public ulong Next()
    {
        _value = checked(_value + 1);
        return _value;
    }
}