namespace VlalStrike.Server;

/// <summary>
/// Aggregates malformed or unknown packet observations before they can become
/// strong evidence. Isolated protocol mistakes never affect player trust.
/// </summary>
public sealed class ProtocolAnomalyTracker
{
    public const int Threshold = 5;
    public const float WindowSeconds = 10f;
    public const float EmissionCooldownSeconds = 10f;

    private float _windowStart = -1f;
    private float _lastObserved = -1f;
    private float _lastEmitted = -1f;
    private int _count;

    public int PendingCount => _count;

    public bool TryRecord(float now)
    {
        if (!float.IsFinite(now) || now < 0f || (_lastObserved >= 0f && now < _lastObserved))
            return false;

        _lastObserved = now;
        if (_windowStart < 0f || now - _windowStart > WindowSeconds)
        {
            _windowStart = now;
            _count = 0;
        }

        _count++;
        if (_count < Threshold)
            return false;
        if (_lastEmitted >= 0f && now - _lastEmitted < EmissionCooldownSeconds)
            return false;

        _lastEmitted = now;
        _windowStart = now;
        _count = 0;
        return true;
    }

    public void Reset()
    {
        _windowStart = -1f;
        _lastObserved = -1f;
        _lastEmitted = -1f;
        _count = 0;
    }
}
