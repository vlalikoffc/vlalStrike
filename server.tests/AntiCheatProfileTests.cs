using VlalStrike.Server;

namespace VlalStrike.Tests;

internal static class AntiCheatProfileTests
{
    public static void Register()
    {
        Program.AddTest(("anticheat: client/device warnings never reduce server trust", ClientWarningsAreAdvisory));
        Program.AddTest(("anticheat: wall-shot suspicion is recorded but never lowers trust alone", WallShotEvidenceIsAdvisory));
        Program.AddTest(("anticheat: independent strong server evidence is required for permanent-action eligibility", ZeroTrustIsPermanentActionEligible));
        Program.AddTest(("anticheat: invalid evidence values are rejected", InvalidEvidenceRejected));
        Program.AddTest(("anticheat: evidence history is bounded", EvidenceHistoryBounded));
        Program.AddTest(("anticheat: duplicate and out-of-order evidence is rejected", DuplicateAndOutOfOrderEvidenceRejected));
        Program.AddTest(("anticheat: reset clears all session evidence and trust state", ResetClearsSessionState));
        Program.AddTest(("anticheat: deduplication index remains bounded", DeduplicationIndexBounded));
        Program.AddTest(("anticheat: evidence has ordered ids, detector version and match context", EvidenceCarriesStableProvenance));
    }

    private static void ClientWarningsAreAdvisory()
    {
        AntiCheatProfile profile = new();
        if (!profile.Record(AntiCheatSignalKind.ClientIntegrityAdvisory, 0, 1f, 1f))
            throw new Exception("client advisory should be recorded");
        if (!profile.Record(AntiCheatSignalKind.DeviceEnvironmentAdvisory, 0, 2f, 1f))
            throw new Exception("device advisory should be recorded");
        if (!profile.Record(AntiCheatSignalKind.InvalidInputAdvisory, 0, 3f, 1f))
            throw new Exception("input advisory should be recorded");
        if (profile.TrustScore != AntiCheatProfile.InitialTrust)
            throw new Exception("untrusted client/device/network signals must not lower trust");
    }

    private static void WallShotEvidenceIsAdvisory()
    {
        AntiCheatProfile profile = new();
        if (!profile.Record(AntiCheatSignalKind.RepeatedOccludedShot, 17, 1f, 0.65f))
            throw new Exception("wall-shot suspicion should be retained in the dossier");
        if (!profile.Record(AntiCheatSignalKind.RepeatedOccludedShot, 17, 3f, 0.65f))
            throw new Exception("later wall-shot suspicion should be retained");
        if (profile.TrustScore != AntiCheatProfile.InitialTrust || profile.StrongEvidenceCount != 0)
            throw new Exception("occluded shots alone must not reduce trust without corroboration");
        if (profile.Evidence.Count != 2)
            throw new Exception("wall-shot evidence was not retained");
    }

    private static void ZeroTrustIsPermanentActionEligible()
    {
        AntiCheatProfile singleDetector = new();
        for (int i = 0; i < 5; i++)
            singleDetector.Record(AntiCheatSignalKind.ServerMovementViolation, i + 1, i * 2f + 1f, 1f);
        if (singleDetector.TrustScore != 0 || singleDetector.PermanentActionEligible)
            throw new Exception("one repeated heuristic alone must not qualify a permanent action");

        AntiCheatProfile corroborated = new();
        for (int i = 0; i < 3; i++)
            corroborated.Record(AntiCheatSignalKind.ServerMovementViolation, i + 1, i * 2f + 1f, 1f);
        for (int i = 0; i < 2; i++)
            corroborated.Record(AntiCheatSignalKind.ServerProtocolViolation, i + 20, i * 2f + 7f, 1f);

        if (corroborated.TrustScore != 0 || !corroborated.PermanentActionEligible)
            throw new Exception("zero trust plus five strong signals from two independent server detector categories should qualify");
        // This profile deliberately exposes eligibility only. It never kicks,
        // bans, writes a database row, or creates a temporary ban itself.
    }

    private static void InvalidEvidenceRejected()
    {
        AntiCheatProfile profile = new();
        if (profile.Record(AntiCheatSignalKind.RepeatedOccludedShot, 1, float.NaN, 1f))
            throw new Exception("NaN timestamp must be rejected");
        if (profile.Record(AntiCheatSignalKind.RepeatedOccludedShot, 1, 1f, float.PositiveInfinity))
            throw new Exception("infinite confidence must be rejected");
        if (profile.Record(AntiCheatSignalKind.RepeatedOccludedShot, 1, 1f, 1.1f))
            throw new Exception("confidence above one must be rejected");
        if (profile.Record(AntiCheatSignalKind.RepeatedOccludedShot, 1, 2f, 0.5f, matchId: -1))
            throw new Exception("negative match id must be rejected");
        if (profile.TotalEvidenceCount != 0 || profile.TrustScore != AntiCheatProfile.InitialTrust)
            throw new Exception("invalid evidence changed profile state");
    }

    private static void EvidenceHistoryBounded()
    {
        AntiCheatProfile profile = new();
        for (int i = 0; i < AntiCheatProfile.EvidenceCapacity + 10; i++)
            profile.Record(AntiCheatSignalKind.ClientIntegrityAdvisory, i, i + 1f, 1f);
        if (profile.Evidence.Count != AntiCheatProfile.EvidenceCapacity)
            throw new Exception("evidence queue exceeded its configured bound");
        if (profile.TotalEvidenceCount != AntiCheatProfile.EvidenceCapacity + 10)
            throw new Exception("total evidence counter lost events");
        if (profile.LastEventId != AntiCheatProfile.EvidenceCapacity + 10)
            throw new Exception("event ids must remain monotonic when the evidence ring wraps");
    }

    private static void DuplicateAndOutOfOrderEvidenceRejected()
    {
        AntiCheatProfile profile = new();
        if (!profile.Record(AntiCheatSignalKind.ServerMovementViolation, 42, 10f, 1f))
            throw new Exception("first strong signal should be recorded");
        if (profile.Record(AntiCheatSignalKind.ServerMovementViolation, 42, 11f, 1f))
            throw new Exception("duplicate signal inside the deduplication window should be rejected");
        if (profile.Record(AntiCheatSignalKind.ServerMovementViolation, 42, 9f, 1f))
            throw new Exception("out-of-order signal should be rejected");
        if (profile.TrustScore != 80 || profile.StrongEvidenceCount != 1 || profile.TotalEvidenceCount != 1)
            throw new Exception("duplicate or out-of-order signal changed trust/evidence counters");
    }

    private static void DeduplicationIndexBounded()
    {
        AntiCheatProfile profile = new();
        for (int i = 0; i < AntiCheatProfile.DeduplicationCapacity + 100; i++)
        {
            if (!profile.Record(AntiCheatSignalKind.ClientIntegrityAdvisory, i + 1, i + 1f, 0.5f))
                throw new Exception("unique advisory evidence should be recorded");
        }

        if (profile.DeduplicationEntryCount > AntiCheatProfile.DeduplicationCapacity)
            throw new Exception("deduplication index exceeded its configured bound");
        if (profile.Evidence.Count != AntiCheatProfile.EvidenceCapacity)
            throw new Exception("evidence ring did not retain its configured capacity");
    }

    private static void EvidenceCarriesStableProvenance()
    {
        AntiCheatProfile profile = new();
        if (!profile.Record(AntiCheatSignalKind.ClientIntegrityAdvisory, 0, 1f, 0.5f, matchId: 42))
            throw new Exception("first evidence event should be recorded");
        if (!profile.Record(AntiCheatSignalKind.ServerMovementViolation, 0, 3f, 1f, matchId: 42))
            throw new Exception("second evidence event should be recorded");

        AntiCheatEvidence first = default;
        AntiCheatEvidence second = default;
        int count = 0;
        foreach (AntiCheatEvidence item in profile.Evidence)
        {
            if (count == 0) first = item;
            else if (count == 1) second = item;
            count++;
        }

        if (count != 2 || first.EventId != 1 || second.EventId != 2)
            throw new Exception("evidence event ids must be unique and strictly increasing within a session");
        if (first.DetectorVersion != AntiCheatProfile.CurrentDetectorVersion ||
            second.DetectorVersion != AntiCheatProfile.CurrentDetectorVersion)
            throw new Exception("evidence must identify the detector policy version");
        if (first.MatchId != 42 || second.MatchId != 42 || profile.LastEventId != 2)
            throw new Exception("evidence must retain match context and last event id");
    }

    private static void ResetClearsSessionState()
    {
        AntiCheatProfile profile = new();
        profile.Record(AntiCheatSignalKind.ServerMovementViolation, 7, 1f, 1f);
        profile.Record(AntiCheatSignalKind.ServerProtocolViolation, 8, 3f, 1f);
        profile.Reset();

        if (profile.TrustScore != AntiCheatProfile.InitialTrust ||
            profile.StrongEvidenceCount != 0 ||
            profile.TotalEvidenceCount != 0 ||
            profile.LastEventId != 0 ||
            profile.Evidence.Count != 0 ||
            profile.PermanentActionEligible)
            throw new Exception("reset did not clear the complete session profile");

        if (!profile.Record(AntiCheatSignalKind.ServerMovementViolation, 7, 1f, 1f))
            throw new Exception("reset must clear deduplication timestamps for a new session");
    }
}
