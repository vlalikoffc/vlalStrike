using System;
using UnityEngine;

public class PcControls : MonoBehaviour
{
	public static event Action<int> OnWeaponSlotChanged;

	public static bool Enabled { get; private set; }

	public static string SceneName { get; private set; } = string.Empty;

	public static bool IsGameScene { get; private set; }

	public static bool IsHudActive { get; private set; }

	public static bool IsChatFocused { get; private set; }

	private static PcControls instance;

	private static bool debug;

	private const float ScrollCooldown = 0.2f;

	private const float ScenePollInterval = 0.5f;

	private float scenePollTime;

	private float mouseScale = 1f;

	private float scrollTime;

	private bool gameplayLast;

	private string sceneName = string.Empty;

	private GameObject hudRoot;

	private Transform hudDisplay;

	private Transform hudController;

	private Transform hudScopeFire;

	private Transform hudJoystickZone;

	private Transform hudLookZone;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Bootstrap()
	{
		if (instance != null)
		{
			return;
		}
		Enabled = DetectPc();
		debug = PlayerPrefs.GetInt("PcDebug", 0) == 1;
		GameObject gameObject = new GameObject("PcControls");
		UnityEngine.Object.DontDestroyOnLoad(gameObject);
		instance = gameObject.AddComponent<PcControls>();
		if (debug)
		{
			Debug.Log("[PC] mode=" + (Enabled ? "on" : "off") + " platform=" + Application.platform);
		}
	}

	private static bool DetectPc()
	{
		if (PlayerPrefs.GetInt("ForcePcInput", 0) == 1)
		{
			return true;
		}
		RuntimePlatform platform = Application.platform;
		return platform == RuntimePlatform.WindowsPlayer || platform == RuntimePlatform.WindowsEditor || platform == RuntimePlatform.LinuxPlayer || platform == RuntimePlatform.LinuxEditor || platform == RuntimePlatform.OSXPlayer || platform == RuntimePlatform.OSXEditor;
	}

	private static bool IsMenuScene(string name)
	{
		return name == "AwakeScene" || name == "Logo" || name == "Menu";
	}

	private void Start()
	{
		mouseScale = PlayerPrefs.GetFloat("PcMouseScale", 1f);
		RefreshScene();
	}

	private void OnApplicationFocus(bool focus)
	{
		if (!focus && Enabled)
		{
			ReleaseButtons();
		}
	}

	private void OnDisable()
	{
		if (Enabled)
		{
			ReleaseButtons();
		}
	}

	private void PollScene()
	{
		if (Time.unscaledTime < scenePollTime)
		{
			return;
		}
		scenePollTime = Time.unscaledTime + ScenePollInterval;
		string current = Application.loadedLevelName;
		if (current == sceneName)
		{
			return;
		}
		if (Enabled)
		{
			ReleaseButtons();
		}
		RefreshScene();
	}

	private void Update()
	{
		PollScene();
		if (!Enabled)
		{
			return;
		}
		if (!IsGameScene)
		{
			FeedZeroAxes();
			return;
		}
		IsHudActive = hudDisplay == null || hudDisplay.gameObject.activeSelf;
		IsChatFocused = UICamera.inputHasFocus;
		bool gameplay = IsHudActive && !IsChatFocused;
		if (gameplayLast && !gameplay)
		{
			ReleaseButtons();
		}
		if (debug && gameplay != gameplayLast)
		{
			Debug.Log("[PC] gameplay=" + gameplay);
		}
		gameplayLast = gameplay;
		FeedAxes(gameplay);
		FeedButtons(gameplay);
		if (gameplay)
		{
			FeedWeaponSlots();
		}
	}

	private void LateUpdate()
	{
		if (!Enabled || !IsGameScene)
		{
			return;
		}
		HideTouchHud();
	}

	private void FeedAxes(bool gameplay)
	{
		float horizontal = 0f;
		float vertical = 0f;
		float lookX = 0f;
		float lookY = 0f;
		if (gameplay)
		{
			if (Input.GetKey(KeyCode.D))
			{
				horizontal += 1f;
			}
			if (Input.GetKey(KeyCode.A))
			{
				horizontal -= 1f;
			}
			if (Input.GetKey(KeyCode.W))
			{
				vertical += 1f;
			}
			if (Input.GetKey(KeyCode.S))
			{
				vertical -= 1f;
			}
			if (Cursor.lockState == CursorLockMode.Locked)
			{
				lookX = Input.GetAxisRaw("Mouse X") * mouseScale;
				lookY = Input.GetAxisRaw("Mouse Y") * mouseScale;
			}
		}
		InputManager.SetAxis("Horizontal", horizontal);
		InputManager.SetAxis("Vertical", vertical);
		InputManager.SetAxis("Mouse X", lookX);
		InputManager.SetAxis("Mouse Y", lookY);
	}

	private void FeedZeroAxes()
	{
		InputManager.SetAxis("Horizontal", 0f);
		InputManager.SetAxis("Vertical", 0f);
		InputManager.SetAxis("Mouse X", 0f);
		InputManager.SetAxis("Mouse Y", 0f);
	}

	private void FeedButtons(bool gameplay)
	{
		bool locked = Cursor.lockState == CursorLockMode.Locked;
		if (gameplay)
		{
			if (locked && Input.GetMouseButtonDown(0))
			{
				InputManager.SetButtonDown("Fire");
			}
			if (locked && Input.GetMouseButtonDown(1))
			{
				InputManager.SetButtonDown("Aim");
			}
			if (Input.GetKeyDown(KeyCode.R))
			{
				InputManager.SetButtonDown("Reload");
			}
			if (Input.GetKeyDown(KeyCode.Space))
			{
				InputManager.SetButtonDown("Jump");
			}
			if (Input.GetKeyDown(KeyCode.Tab))
			{
				ToggleStatistics();
			}
			if (Input.GetKeyDown(KeyCode.T))
			{
				InputManager.SetButtonDown("Chat");
			}
			float wheel = Input.GetAxisRaw("Mouse ScrollWheel");
			if (Mathf.Abs(wheel) > 0.01f && Time.unscaledTime - scrollTime >= ScrollCooldown)
			{
				scrollTime = Time.unscaledTime;
				InputManager.SetButtonDown("SelectWeapon");
			}
		}
		if (Input.GetMouseButtonUp(0))
		{
			InputManager.SetButtonUp("Fire");
		}
		if (Input.GetKeyUp(KeyCode.Space))
		{
			InputManager.SetButtonUp("Jump");
		}
		if (!IsChatFocused && Input.GetKeyDown(KeyCode.Escape))
		{
			InputManager.SetButtonDown("Pause");
		}
	}

	private void FeedWeaponSlots()
	{
		if (Input.GetKeyDown(KeyCode.Alpha1))
		{
			SetSlot(WeaponTypeList.Rifle);
		}
		else if (Input.GetKeyDown(KeyCode.Alpha2))
		{
			SetSlot(WeaponTypeList.Pistol);
		}
		else if (Input.GetKeyDown(KeyCode.Alpha3))
		{
			SetSlot(WeaponTypeList.Knife);
		}
	}

	private void SetSlot(WeaponTypeList weapon)
	{
		PlayerInput player = PlayerInput.instance;
		if (player == null || (bool)player.Dead)
		{
			return;
		}
		PlayerWeapons weapons = player.PlayerWeapon;
		if (weapons == null || !weapons.isActiveAndEnabled)
		{
			return;
		}
		PlayerWeapons.WeaponData data = weapons.GetWeaponData(weapon);
		if (data == null || !data.Enabled)
		{
			return;
		}
		weapons.SetWeapon(weapon);
		if (debug)
		{
			Debug.Log("[PC] slot=" + weapon);
		}
		if (OnWeaponSlotChanged != null)
		{
			OnWeaponSlotChanged((int)weapon);
		}
	}

	private void ToggleStatistics()
	{
		UIPanelManager panelManager = (hudRoot != null) ? hudRoot.GetComponent<UIPanelManager>() : null;
		if (panelManager != null)
		{
			for (int i = 0; i < panelManager.PanelList.Count; i++)
			{
				GameObject panel = panelManager.PanelList[i];
				if (panel != null && panel.name == "Statistics" && panel.activeSelf)
				{
					UIPanelManager.ShowPanel("Display");
					return;
				}
			}
		}
		InputManager.SetButtonDown("Statistics");
	}

	private void ReleaseButtons()
	{
		InputManager.SetButtonUp("Fire");
		InputManager.SetButtonUp("Jump");
		InputManager.SetButtonUp("Aim");
		InputManager.SetButtonUp("Reload");
	}

	private void RefreshScene()
	{
		sceneName = Application.loadedLevelName;
		SceneName = sceneName;
		IsGameScene = !IsMenuScene(sceneName);
		IsHudActive = false;
		IsChatFocused = false;
		gameplayLast = false;
		RefreshHud();
		if (debug)
		{
			Debug.Log("[PC] scene=" + sceneName + " game=" + IsGameScene + " hud=" + (hudDisplay != null));
		}
	}

	private void RefreshHud()
	{
		hudRoot = null;
		hudDisplay = null;
		hudController = null;
		hudScopeFire = null;
		hudJoystickZone = null;
		hudLookZone = null;
		if (!Enabled || !IsGameScene)
		{
			return;
		}
		hudRoot = GameObject.Find("UI Root");
		if (hudRoot == null)
		{
			return;
		}
		Transform cameraRoot = hudRoot.transform.Find("Camera");
		if (cameraRoot == null)
		{
			return;
		}
		hudDisplay = cameraRoot.Find("Display");
		hudController = cameraRoot.Find("Display/Controller");
		hudScopeFire = cameraRoot.Find("Display/Scope/Fire");
		hudJoystickZone = cameraRoot.Find("JoystickZone");
		hudLookZone = cameraRoot.Find("LookZone");
		HideTouchHud();
	}

	private void HideTouchHud()
	{
		if (hudController != null && hudController.gameObject.activeSelf)
		{
			hudController.gameObject.SetActive(false);
		}
		if (hudScopeFire != null && hudScopeFire.gameObject.activeSelf)
		{
			hudScopeFire.gameObject.SetActive(false);
		}
		if (hudJoystickZone != null && hudJoystickZone.gameObject.activeSelf)
		{
			hudJoystickZone.gameObject.SetActive(false);
		}
		if (hudLookZone != null && hudLookZone.gameObject.activeSelf)
		{
			hudLookZone.gameObject.SetActive(false);
		}
	}
}
