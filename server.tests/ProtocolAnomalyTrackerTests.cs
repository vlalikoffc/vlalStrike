using VlalStrike.Server;

namespace VlalStrike.Tests;

internal static class ProtocolAnomalyTrackerTests
{
    public static void Register()
    {
        Program.AddTest(("protocol anomalies: isolated and sub-threshold packets are advisory", IsolatedAnomaliesAreAdvisory));
        Program.AddTest(("protocol anomalies: threshold emits one strong event", ThresholdEmitsOnce));
        Program.AddTest(("protocol anomalies: cooldown and rolling window bound emissions", CooldownAndWindowAreBounded));
        Program.AddTest(("protocol anomalies: invalid and out-of-order timestamps are rejected", InvalidTimesRejected));
        Program.AddTest(("protocol anomalies: reset clears session window", ResetClearsWindow));
    }

    private static void IsolatedAnomaliesAreAdvisory()
    {
        ProtocolAnomalyTracker tracker = new();
        for (int i = 0; i < ProtocolAnomalyTracker.Threshold - 1; i++)
        {
            if (tracker.TryRecord(i + 1f))
                throw new Exception("fewer than five anomalies must not emit strong evidence");
        }
        if (tracker.PendingCount != ProtocolAnomalyTracker.Threshold - 1)
            throw new Exception("pending anomaly count was not retained");
    }

    private static void ThresholdEmitsOnce()
    {
        ProtocolAnomalyTracker tracker = new();
        for (int i = 0; i < ProtocolAnomalyTracker.Threshold - 1; i++)
            if (tracker.TryRecord(i + 1f))
                throw new Exception("threshold emitted too early");

        if (!tracker.TryRecord(5f))
            throw new Exception("fifth anomaly inside the ten-second window should emit evidence");
        if (tracker.PendingCount != 0)
            throw new Exception("emitted window should reset its pending count");
    }

    private static void CooldownAndWindowAreBounded()
    {
        ProtocolAnomalyTracker tracker = new();
        for (int i = 1; i <= 5; i++)
        {
            bool emitted = tracker.TryRecord(i);
            if (i < 5 && emitted)
                throw new Exception("first evidence must not emit before the threshold");
            if (i == 5 && !emitted)
                throw new Exception("first five-event window should emit");
        }
        for (int i = 6; i <= 10; i++)
        {
            if (tracker.TryRecord(i))
                throw new Exception("ten-second cooldown must prevent a second emission");
        }
        if (!tracker.TryRecord(15f))
            throw new Exception("a new event after the cooldown should emit accumulated corroboration");

        ProtocolAnomalyTracker fresh = new();
        for (int i = 0; i < 4; i++)
            fresh.TryRecord(i + 1f);
        if (fresh.TryRecord(12f))
            throw new Exception("events outside the rolling window must not combine");
    }

    private static void InvalidTimesRejected()
    {
        ProtocolAnomalyTracker tracker = new();
        if (tracker.TryRecord(float.NaN) || tracker.TryRecord(float.PositiveInfinity) ||
            tracker.TryRecord(-1f))
            throw new Exception("invalid timestamps must be rejected");
        if (tracker.TryRecord(2f) || tracker.TryRecord(1f) || tracker.PendingCount != 1)
            throw new Exception("out-of-order timestamps must be rejected without changing the count");
    }

    private static void ResetClearsWindow()
    {
        ProtocolAnomalyTracker tracker = new();
        for (int i = 1; i <= 4; i++)
            tracker.TryRecord(i);
        tracker.Reset();
        if (tracker.PendingCount != 0)
            throw new Exception("reset must clear pending anomalies");
        if (tracker.TryRecord(5f) || tracker.PendingCount != 1)
            throw new Exception("reset must begin a fresh observation window");
    }
}
