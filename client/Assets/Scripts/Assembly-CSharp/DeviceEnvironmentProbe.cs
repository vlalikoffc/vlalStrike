using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Best-effort Android environment indicators. This is not root attestation:
/// results are advisory because rooted custom ROMs and genuine dev devices
/// can share the same fingerprints as emulators or modified environments.
/// </summary>
public static class DeviceEnvironmentProbe
{
    public static string CollectIndicators()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        List<string> indicators = new List<string>();
        try
        {
            using (AndroidJavaClass build = new AndroidJavaClass("android.os.Build"))
            {
                string tags = SafeLower(build.GetStatic<string>("TAGS"));
                string fingerprint = SafeLower(build.GetStatic<string>("FINGERPRINT"));
                string model = SafeLower(build.GetStatic<string>("MODEL"));
                string product = SafeLower(build.GetStatic<string>("PRODUCT"));
                string hardware = SafeLower(build.GetStatic<string>("HARDWARE"));
                string device = SafeLower(build.GetStatic<string>("DEVICE"));

                if (tags.Contains("test-keys"))
                    indicators.Add("build-test-keys");
                if (ContainsAny(fingerprint, "generic", "emulator", "sdk_gphone", "vbox"))
                    indicators.Add("emulator-fingerprint");
                if (ContainsAny(model, "google_sdk", "emulator", "android sdk built for"))
                    indicators.Add("emulator-model");
                if (ContainsAny(product, "sdk", "emulator", "vbox"))
                    indicators.Add("emulator-product");
                if (ContainsAny(hardware, "goldfish", "ranchu", "vbox86"))
                    indicators.Add("emulator-hardware");
                if (ContainsAny(device, "generic", "emulator", "vbox"))
                    indicators.Add("emulator-device");
            }
        }
        catch (Exception)
        {
            indicators.Add("build-properties-unavailable");
        }

        string[] rootPaths = {
            "/system/bin/su",
            "/system/xbin/su",
            "/sbin/su",
            "/system/app/Superuser.apk"
        };
        foreach (string path in rootPaths)
        {
            try
            {
                if (File.Exists(path))
                {
                    indicators.Add("root-path-present");
                    break;
                }
            }
            catch (Exception)
            {
                // A denied filesystem probe is not evidence of root.
            }
        }

        return string.Join(",", indicators.ToArray());
#else
        return string.Empty;
#endif
    }

    private static string SafeLower(string value)
    {
        return (value ?? string.Empty).ToLowerInvariant();
    }

    private static bool ContainsAny(string value, params string[] fragments)
    {
        foreach (string fragment in fragments)
        {
            if (value.Contains(fragment))
                return true;
        }
        return false;
    }
}
