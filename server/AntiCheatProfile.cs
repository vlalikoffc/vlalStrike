namespace VlalStrike.Server;

/// <summary>Server-observed anti-cheat evidence categories.</summary>
public enum AntiCheatSignalKind : byte
{
    RepeatedOccludedShot = 1,
    ServerMovementViolation = 2,
    ClientIntegrityAdvisory = 3,
    DeviceEnvironmentAdvisory = 4,
    InvalidInputAdvisory = 5,
    ServerAimViolation = 6,
    ServerProtocolViolation = 7
}

/// <summary>A bounded, session-local evidence record. It is not a permanent account record.</summary>
public readonly record struct AntiCheatEvidence(
    long EventId,
    string DetectorVersion,
    AntiCheatSignalKind Kind,
    int SubjectId,
    int MatchId,
    float Timestamp,
    float Confidence,
    int TrustPenalty,
    int TrustAfter);

/// <summary>
/// Aggregates evidence without trusting client-reported device state and
/// without treating network/input noise as proof of cheating.
/// Persistence and any permanent account action remain owner-managed.
/// </summary>
public sealed class AntiCheatProfile
{
    public const int InitialTrust = 100;
    public const int EvidenceCapacity = 64;
    public const int DeduplicationCapacity = 256;
    public const float DuplicateWindowSeconds = 1.5f;
    public const float StrongEvidenceConfidence = 0.85f;
    public const string CurrentDetectorVersion = "1.0.0";

    private readonly Queue<AntiCheatEvidence> _evidence = new();
    private readonly Dictionary<(AntiCheatSignalKind Kind, int SubjectId), float> _lastRecorded = new();
    private readonly Queue<(AntiCheatSignalKind Kind, int SubjectId)> _deduplicationOrder = new();
    private readonly HashSet<AntiCheatSignalKind> _strongSignalKinds = new();
    private long _nextEventId;

    public int TrustScore { get; private set; } = InitialTrust;
    public int TotalEvidenceCount { get; private set; }
    public int StrongEvidenceCount { get; private set; }
    public int DeduplicationEntryCount => _lastRecorded.Count;
    public long LastEventId => _nextEventId;
    // Require corroboration from at least two independent server-side detector
    // categories. Repeating one heuristic alone can never qualify an account.
    public bool PermanentActionEligible => TrustScore == 0 && StrongEvidenceCount >= 5 && _strongSignalKinds.Count >= 2;

    public IReadOnlyCollection<AntiCheatEvidence> Evidence => _evidence.ToArray();

    /// <summary>
    /// Records a signal. High-confidence server movement and repeated server-protocol
    /// violations may reduce trust; permanent-action eligibility still requires multiple
    /// detector categories. Occluded shots remain advisory because blind fire
    /// cannot be distinguished from wallhack use by this signal alone.
    /// </summary>
    public bool Record(AntiCheatSignalKind kind, int subjectId, float now, float confidence, int matchId = 0)
    {
        if (!Enum.IsDefined(kind) || subjectId < 0 || matchId < 0 ||
            !float.IsFinite(now) || now < 0f ||
            !float.IsFinite(confidence) || confidence < 0f || confidence > 1f)
            return false;

        var key = (kind, subjectId);
        if (_lastRecorded.TryGetValue(key, out float previous))
        {
            if (now < previous || now - previous < DuplicateWindowSeconds)
                return false;
        }

        // Keep the duplicate-suppression index bounded independently from the
        // evidence ring. A changing subject id must not grow session memory forever.
        if (!_lastRecorded.ContainsKey(key))
        {
            if (_deduplicationOrder.Count >= DeduplicationCapacity)
            {
                var expired = _deduplicationOrder.Dequeue();
                _lastRecorded.Remove(expired);
            }
            _deduplicationOrder.Enqueue(key);
        }
        _lastRecorded[key] = now;
        int penalty = 0;
        if (confidence >= StrongEvidenceConfidence)
        {
            penalty = kind switch
            {
                // A blocked shot can be legitimate blind fire; keep it in the
                // dossier until a separate visibility/knowledge signal corroborates it.
                AntiCheatSignalKind.RepeatedOccludedShot => 0,
                AntiCheatSignalKind.ServerMovementViolation => 20,
                AntiCheatSignalKind.ServerAimViolation => 20,
                AntiCheatSignalKind.ServerProtocolViolation => 20,
                _ => 0
            };
        }

        if (penalty > 0)
        {
            StrongEvidenceCount++;
            _strongSignalKinds.Add(kind);
            TrustScore = Math.Max(0, TrustScore - penalty);
        }

        var item = new AntiCheatEvidence(++_nextEventId, CurrentDetectorVersion, kind, subjectId, matchId, now, confidence, penalty, TrustScore);
        if (_evidence.Count == EvidenceCapacity)
            _evidence.Dequeue();
        _evidence.Enqueue(item);
        TotalEvidenceCount++;
        return true;
    }

    /// <summary>Starts a fresh profile for a new player session.</summary>
    public void Reset()
    {
        _evidence.Clear();
        _lastRecorded.Clear();
        _deduplicationOrder.Clear();
        _strongSignalKinds.Clear();
        _nextEventId = 0;
        TrustScore = InitialTrust;
        TotalEvidenceCount = 0;
        StrongEvidenceCount = 0;
    }
}
