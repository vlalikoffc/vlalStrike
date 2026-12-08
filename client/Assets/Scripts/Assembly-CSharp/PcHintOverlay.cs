using UnityEngine;

public class PcHintOverlay : MonoBehaviour
{
	private const string Label = "LEFT ALT";

	private const float DesignHeight = 1080f;

	private const float Margin = 24f;

	private const float BottomOffset = 140f;

	private const float IconSize = 24f;

	private const float Padding = 10f;

	private const float Gap = 8f;

	private static readonly Vector2[] ArrowPoints = new Vector2[7]
	{
		new Vector2(2f, 22f),
		new Vector2(2f, 6f),
		new Vector2(7f, 11f),
		new Vector2(10f, 3f),
		new Vector2(13f, 5f),
		new Vector2(10f, 12f),
		new Vector2(17f, 12f)
	};

	private static PcHintOverlay instance;

	private Texture2D icon;

	private GUIStyle style;

	private GUIContent content;

	private float contentWidth;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Bootstrap()
	{
		if (instance != null)
		{
			return;
		}
		GameObject gameObject = new GameObject("PcHintOverlay");
		Object.DontDestroyOnLoad(gameObject);
		instance = gameObject.AddComponent<PcHintOverlay>();
	}

	private void Awake()
	{
		icon = BuildCursorIcon();
		content = new GUIContent(Label);
	}

	private void OnDestroy()
	{
		if (icon != null)
		{
			Object.Destroy(icon);
			icon = null;
		}
	}

	private void OnGUI()
	{
		GUI.depth = -1000;
		if (!PcControls.Enabled)
		{
			return;
		}
		string scene = PcCursor.SceneName;
		if (string.IsNullOrEmpty(scene))
		{
			scene = PcControls.SceneName;
		}
		if (string.IsNullOrEmpty(scene))
		{
			return;
		}
		if (scene == "AwakeScene" || scene == "Logo")
		{
			return;
		}
		if (style == null)
		{
			style = new GUIStyle(GUI.skin.label);
			style.fontSize = 20;
			style.alignment = TextAnchor.MiddleLeft;
			style.wordWrap = false;
			style.normal.textColor = Color.white;
		}
		if (contentWidth <= 0f)
		{
			contentWidth = style.CalcSize(content).x + 2f;
		}
		float scale = Mathf.Max(0.5f, Screen.height / DesignHeight);
		Matrix4x4 previousMatrix = GUI.matrix;
		Color previousColor = GUI.color;
		GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
		float height = Screen.height / scale;
		float alpha = PcCursor.IsLocked ? 1f : 0.5f;
		float boxHeight = IconSize + Padding * 2f;
		float boxWidth = Padding * 2f + IconSize + Gap + contentWidth;
		Rect box = new Rect(Margin, height - BottomOffset - boxHeight, boxWidth, boxHeight);
		GUI.color = new Color(0f, 0f, 0f, 0.55f * alpha);
		GUI.DrawTexture(new Rect(box.x - 2f, box.y - 2f, box.width + 4f, box.height + 4f), Texture2D.whiteTexture);
		GUI.color = new Color(1f, 1f, 1f, alpha);
		GUI.DrawTexture(new Rect(box.x + Padding, box.y + Padding, IconSize, IconSize), icon);
		GUI.Label(new Rect(box.x + Padding + IconSize + Gap, box.y, contentWidth, boxHeight), content, style);
		GUI.color = previousColor;
		GUI.matrix = previousMatrix;
	}

	private static Texture2D BuildCursorIcon()
	{
		const int size = 24;
		Texture2D texture = new Texture2D(size, size, TextureFormat.ARGB32, false);
		texture.filterMode = FilterMode.Point;
		texture.wrapMode = TextureWrapMode.Clamp;
		Color32 clear = new Color32(0, 0, 0, 0);
		Color32 white = new Color32(255, 255, 255, 255);
		Color32 outline = new Color32(0, 0, 0, 255);
		Color32[] pixels = new Color32[size * size];
		for (int i = 0; i < pixels.Length; i++)
		{
			pixels[i] = clear;
		}
		for (int y = 0; y < size; y++)
		{
			for (int x = 0; x < size; x++)
			{
				if (InsidePolygon(x + 0.5f, y + 0.5f))
				{
					pixels[y * size + x] = white;
				}
			}
		}
		Color32[] filled = (Color32[])pixels.Clone();
		for (int y = 0; y < size; y++)
		{
			for (int x = 0; x < size; x++)
			{
				if (filled[y * size + x].a != 0)
				{
					continue;
				}
				bool near = false;
				for (int dy = -1; dy <= 1 && !near; dy++)
				{
					for (int dx = -1; dx <= 1; dx++)
					{
						int nx = x + dx;
						int ny = y + dy;
						if (nx >= 0 && nx < size && ny >= 0 && ny < size && filled[ny * size + nx].a != 0)
						{
							near = true;
							break;
						}
					}
				}
				if (near)
				{
					pixels[y * size + x] = outline;
				}
			}
		}
		texture.SetPixels32(pixels);
		texture.Apply(false, true);
		return texture;
	}

	private static bool InsidePolygon(float x, float y)
	{
		bool inside = false;
		int count = ArrowPoints.Length;
		for (int i = 0, j = count - 1; i < count; j = i++)
		{
			Vector2 pi = ArrowPoints[i];
			Vector2 pj = ArrowPoints[j];
			if (((pi.y > y) != (pj.y > y)) && (x < (pj.x - pi.x) * (y - pi.y) / (pj.y - pi.y) + pi.x))
			{
				inside = !inside;
			}
		}
		return inside;
	}
}
