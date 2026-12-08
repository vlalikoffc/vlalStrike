using System.Collections.Generic;
using UnityEngine;

public class DebugOverlay : MonoBehaviour
{
	private class Entry
	{
		public string text;
		public LogType type;
		public int count;
	}

	private static DebugOverlay instance;
	private static readonly List<Entry> entries = new List<Entry>();
	private const int MaxEntries = 250;
	private bool visible = true;
	private Vector2 scroll;
	private string lastScene = "";
	private float fps;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Bootstrap()
	{
		if (instance != null)
		{
			return;
		}
		GameObject go = new GameObject("DebugOverlay");
		Object.DontDestroyOnLoad(go);
		instance = go.AddComponent<DebugOverlay>();
		Application.logMessageReceivedThreaded += instance.OnLog;
		Debug.Log("[Overlay] package=" + Application.identifier + " version=" + Application.version);
		Debug.Log("[Overlay] dataPath=" + Application.dataPath + " persistent=" + Application.persistentDataPath);
		Debug.Log("[Overlay] device=" + SystemInfo.deviceModel + " os=" + SystemInfo.operatingSystem + " gfx=" + SystemInfo.graphicsDeviceType);
	}

	private void OnLog(string message, string stack, LogType type)
	{
		if (message != null && message.Contains("is a part of a static batch"))
		{
			return;
		}
		lock (entries)
		{
			for (int i = entries.Count - 1; i >= 0 && i >= entries.Count - 8; i--)
			{
				if (entries[i].text == message && entries[i].type == type)
				{
					entries[i].count++;
					return;
				}
			}
			Entry e = new Entry();
			e.text = message;
			e.type = type;
			e.count = 1;
			entries.Add(e);
			if (entries.Count > MaxEntries)
			{
				entries.RemoveAt(0);
			}
		}
	}

	private void Update()
	{
		bool toggle = PcControls.Enabled ? Input.GetKeyDown(KeyCode.F3) : Input.GetKeyDown(KeyCode.Escape);
		if (toggle)
		{
			visible = !visible;
		}
		if (Application.loadedLevelName != lastScene)
		{
			lastScene = Application.loadedLevelName;
			Debug.Log("[Overlay] scene=" + lastScene);
		}
		fps = Mathf.Lerp(fps, 1f / Mathf.Max(0.0001f, Time.unscaledDeltaTime), 0.05f);
	}

	private void OnGUI()
	{
		float scale = Mathf.Max(1f, Screen.height / 1000f);
		GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
		float w = Screen.width / scale;
		float h = Screen.height / scale;
		if (GUI.Button(new Rect(6f, 6f, 96f, 50f), "LOG"))
		{
			visible = !visible;
		}
		GUI.Label(new Rect(110f, 10f, 300f, 30f), "FPS " + Mathf.RoundToInt(fps));
		if (!visible)
		{
			return;
		}
		GUI.Box(new Rect(0f, 60f, w, h - 60f), "");
		GUIStyle style = new GUIStyle(GUI.skin.label);
		style.fontSize = 18;
		style.wordWrap = true;
		style.richText = false;
		float width = w - 60f;
		float y = h - 12f;
		int shown = 0;
		int total = 0;
		lock (entries)
		{
			total = entries.Count;
			for (int i = entries.Count - 1; i >= 0 && y > 64f; i--)
			{
				Entry e = entries[i];
				string suffix = (e.count > 1) ? (" x" + e.count) : "";
				GUIContent content = new GUIContent(e.text + suffix);
				float height = Mathf.Max(18f, style.CalcHeight(content, width));
				y -= height + 4f;
				if (y < 62f)
				{
					break;
				}
				style.normal.textColor = Color.white;
				if (e.type == LogType.Error || e.type == LogType.Exception)
				{
					style.normal.textColor = Color.red;
				}
				else if (e.type == LogType.Warning)
				{
					style.normal.textColor = Color.yellow;
				}
				GUI.Label(new Rect(10f, y, width, height), content, style);
				shown++;
			}
		}
		style.normal.textColor = Color.white;
		GUI.Label(new Rect(110f, 38f, 400f, 24f), "log " + shown + "/" + total, style);
	}
}
