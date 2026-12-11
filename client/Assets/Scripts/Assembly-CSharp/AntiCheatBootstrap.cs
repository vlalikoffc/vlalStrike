using System;
using System.Collections.Generic;
using CodeStage.AntiCheat.Detectors;
using UnityEngine;

/// <summary>
/// Starts the available ACTk runtime probes. Client-side results are advisory:
/// they are logged/sent as diagnostics but never force-close the game or ban.
/// The server remains authoritative for all gameplay decisions.
/// </summary>
public sealed class AntiCheatBootstrap : MonoBehaviour
{
    private static AntiCheatBootstrap instance;
    private static readonly HashSet<string> reportedDetectors = new HashSet<string>();
    private static readonly Queue<string> pendingReports = new Queue<string>();
    private static float nextReportAt;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Install()
    {
        if (instance != null)
            return;
        GameObject root = new GameObject("Vlal AntiCheat Runtime");
        DontDestroyOnLoad(root);
        root.AddComponent<AntiCheatBootstrap>();
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        DontDestroyOnLoad(gameObject);
        ReportDeviceEnvironment();
        StartDetectors();
    }

    private void Update()
    {
        if (pendingReports.Count == 0 || Time.unscaledTime < nextReportAt)
            return;
        NetClient client = NetClient.Instance;
        if (client == null || !client.IsReady)
            return;
        client.Diag(pendingReports.Dequeue());
        nextReportAt = Time.unscaledTime + 1.1f;
    }

    private static void QueueReport(string message)
    {
        if (pendingReports.Count >= 8)
            pendingReports.Dequeue();
        pendingReports.Enqueue(message);
    }

    private static void StartDetectors()
    {
        try
        {
            SpeedHackDetector.StartDetection(OnSpeedHackDetected, 1f, 3, 30);
            if (SpeedHackDetector.Instance != null)
                DontDestroyOnLoad(SpeedHackDetector.Instance.transform.root.gameObject);
            Debug.Log("[AntiCheat] speed monitor started");
        }
        catch (Exception exception)
        {
            Debug.LogWarning("[AntiCheat] speed monitor unavailable: " + exception.GetType().Name);
        }

        try
        {
            ObscuredCheatingDetector.StartDetection(OnObscuredValueTampered);
            if (ObscuredCheatingDetector.Instance != null)
                DontDestroyOnLoad(ObscuredCheatingDetector.Instance.transform.root.gameObject);
            Debug.Log("[AntiCheat] protected-value monitor started");
        }
        catch (Exception exception)
        {
            Debug.LogWarning("[AntiCheat] protected-value monitor unavailable: " + exception.GetType().Name);
        }

        // ACTk's WallHackDetector creates persistent test geometry (including
        // a service collider) in the live scene. That is not a real visibility
        // test against this game's map and can pollute gameplay physics.
        // Wall/occlusion decisions must use the authoritative server map/BVH
        // path instead; do not spawn fake walls or colliders in player scenes.
        Debug.Log("[AntiCheat] ACTk WallHackDetector disabled; server map raycasts remain authoritative.");


        if (Resources.Load<TextAsset>("fndid") == null)
        {
            Debug.LogWarning("[AntiCheat] assembly-signature monitor not started: Resources/fndid allow-list is absent");
        }
        else
        {
            try
            {
                InjectionDetector.StartDetection(OnInjectionDetected);
                if (InjectionDetector.Instance != null)
                    DontDestroyOnLoad(InjectionDetector.Instance.transform.root.gameObject);
                Debug.Log("[AntiCheat] assembly-signature monitor started");
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[AntiCheat] assembly-signature monitor unavailable: " + exception.GetType().Name);
            }
        }
    }

    private static void ReportDeviceEnvironment()
    {
        string indicators = DeviceEnvironmentProbe.CollectIndicators();
        if (string.IsNullOrEmpty(indicators))
        {
            Debug.Log("[AntiCheat] no known root/emulator indicators reported by the local probe");
            return;
        }

        // Heuristic-only telemetry: custom ROMs, dev builds and some genuine
        // devices can match these indicators. Never use it as ban evidence.
        Debug.LogWarning("[AntiCheat] advisory device indicators: " + indicators);
        QueueReport("ac:device:" + indicators);
    }

    private static void OnSpeedHackDetected() => ReportDetection("speed-clock mismatch");
    private static void OnObscuredValueTampered() => ReportDetection("ACTk protected-value mismatch");
    private static void OnInjectionDetected() => ReportDetection("unexpected managed assembly");

    private static void ReportDetection(string reason)
    {
        // Deduplicate per detector category, not globally: one detector must
        // never suppress an independent signal from another detector.
        if (string.IsNullOrEmpty(reason) || !reportedDetectors.Add(reason))
            return;

        Debug.LogWarning("[AntiCheat] advisory detector event: " + reason);
        // CDiag is intentionally advisory and must never affect server trust.
        QueueReport("ac:detector:" + reason);
    }
}
