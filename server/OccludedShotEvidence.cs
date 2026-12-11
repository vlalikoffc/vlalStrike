namespace VlalStrike.Server;

/// <summary>
/// Session-local evidence window for shots whose aim ray intersects an enemy
/// behind the first server-side world obstruction. A single blocked shot is
/// not actionable; repeated shots at the same target are surfaced as evidence.
/// </summary>
public struct OccludedShotEvidence
{
    public const int RequiredShots = 4;
    public const float WindowSeconds = 12f;

    private int _targetId;
    private int _count;
    private float _startedAt;

    public void Reset()
    {
        _targetId = 0;
        _count = 0;
        _startedAt = 0f;
    }

    public bool Register(int targetId, float now)
    {
        if (targetId <= 0 || !float.IsFinite(now) || now < 0f) return false;

        if (_targetId != targetId || _count == 0 || now < _startedAt ||
            now - _startedAt > WindowSeconds)
        {
            _targetId = targetId;
            _count = 0;
            _startedAt = now;
        }

        _count++;
        if (_count < RequiredShots) return false;

        _count = 0;
        _startedAt = now;
        return true;
    }
}
