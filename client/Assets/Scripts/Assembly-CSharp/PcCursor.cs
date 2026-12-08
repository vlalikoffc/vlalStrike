using UnityEngine;
using UnityEngine.SceneManagement;

public class PcCursor : MonoBehaviour
{
	public static bool IsLocked
	{
		get
		{
			return PcControls.Enabled && Cursor.lockState == CursorLockMode.Locked;
		}
	}

	public static string SceneName { get; private set; }

	private static PcCursor instance;

	private static bool debug;

	private bool manualFree;

	private bool focused = true;

	private bool appliedLocked;

	private bool actualLocked;

	private float hudRetryTime;

	private Transform uiRoot;

	private Transform display;

	private Transform notificationPanel;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Bootstrap()
	{
		if (instance != null)
		{
			return;
		}
		GameObject gameObject = new GameObject("PcCursor");
		Object.DontDestroyOnLoad(gameObject);
		instance = gameObject.AddComponent<PcCursor>();
	}

	public static void ToggleManual()
	{
		if (instance == null)
		{
			return;
		}
		instance.manualFree = !instance.manualFree;
		if (debug)
		{
			Debug.Log("[PC] cursor manualFree=" + instance.manualFree);
		}
	}

	private void Awake()
	{
		debug = PlayerPrefs.GetInt("PcDebug", 0) == 1;
		SceneName = SceneManager.GetActiveScene().name;
	}

	private void Start()
	{
		SceneManager.sceneLoaded += OnSceneLoaded;
		RefreshScene();
	}

	private void OnDestroy()
	{
		SceneManager.sceneLoaded -= OnSceneLoaded;
		ForceFree();
	}

	private void OnDisable()
	{
		ForceFree();
	}

	private void OnApplicationQuit()
	{
		ForceFree();
	}

	private void OnApplicationFocus(bool focus)
	{
		focused = focus;
		if (!PcControls.Enabled)
		{
			return;
		}
		if (!focus)
		{
			ForceFree();
		}
	}

	private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
	{
		RefreshScene();
	}

	private void Update()
	{
		if (!PcControls.Enabled)
		{
			return;
		}
		if (display == null && PcControls.IsGameScene && Time.unscaledTime >= hudRetryTime)
		{
			hudRetryTime = Time.unscaledTime + 0.5f;
			RefreshHud();
		}
		if (Input.GetKeyDown(KeyCode.LeftAlt))
		{
			ToggleManual();
		}
		bool game = PcControls.IsGameScene;
		bool hud = display != null && display.gameObject.activeInHierarchy;
		bool chat = UICamera.inputHasFocus;
		bool notify = notificationPanel != null && notificationPanel.gameObject.activeSelf;
		bool externalRelease = actualLocked && Cursor.lockState != CursorLockMode.Locked && Input.GetKeyDown(KeyCode.Escape);
		bool wantLock = game && hud && !chat && !notify && !manualFree && focused;
		if (externalRelease)
		{
			wantLock = false;
		}
		bool changed = appliedLocked != wantLock;
		Apply(wantLock);
		if (debug && changed)
		{
			Debug.Log("[PC] cursor lock=" + wantLock + " scene=" + SceneName + " hud=" + hud + " chat=" + chat + " notify=" + notify + " manual=" + manualFree);
		}
	}

	private void LateUpdate()
	{
		if (!PcControls.Enabled || !appliedLocked)
		{
			return;
		}
		bool game = PcControls.IsGameScene;
		bool hud = display != null && display.gameObject.activeInHierarchy;
		bool chat = UICamera.inputHasFocus;
		bool notify = notificationPanel != null && notificationPanel.gameObject.activeSelf;
		if (!game || !hud || chat || notify)
		{
			ForceFree();
		}
	}

	private void Apply(bool lockCursor)
	{
		if (lockCursor)
		{
			if (Cursor.lockState != CursorLockMode.Locked)
			{
				Cursor.lockState = CursorLockMode.Locked;
			}
			if (Cursor.visible)
			{
				Cursor.visible = false;
			}
		}
		else
		{
			if (!Cursor.visible)
			{
				Cursor.visible = true;
			}
			if (Cursor.lockState != CursorLockMode.None)
			{
				Cursor.lockState = CursorLockMode.None;
			}
		}
		appliedLocked = lockCursor;
		actualLocked = Cursor.lockState == CursorLockMode.Locked;
	}

	private void ForceFree()
	{
		if (!PcControls.Enabled)
		{
			return;
		}
		if (!Cursor.visible)
		{
			Cursor.visible = true;
		}
		if (Cursor.lockState != CursorLockMode.None)
		{
			Cursor.lockState = CursorLockMode.None;
		}
		appliedLocked = false;
		actualLocked = false;
	}

	private void RefreshScene()
	{
		SceneName = SceneManager.GetActiveScene().name;
		manualFree = false;
		uiRoot = null;
		display = null;
		notificationPanel = null;
		RefreshHud();
		ForceFree();
		if (debug)
		{
			Debug.Log("[PC] cursor scene=" + SceneName + " game=" + PcControls.IsGameScene);
		}
	}

	private void RefreshHud()
	{
		if (!PcControls.Enabled)
		{
			return;
		}
		if (uiRoot == null)
		{
			GameObject root = GameObject.Find("UI Root");
			if (root == null)
			{
				return;
			}
			uiRoot = root.transform;
		}
		Transform cameraRoot = uiRoot.Find("Camera");
		if (cameraRoot == null)
		{
			return;
		}
		display = cameraRoot.Find("Display");
		notificationPanel = cameraRoot.Find("Display/Notification/Panel");
	}
}
