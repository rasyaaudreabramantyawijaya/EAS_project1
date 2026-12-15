using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

/// <summary>
/// Start Menu mandiri bergaya Dark Fantasy Ornate RPG (senada dengan GameUIManager).
/// Membuat Canvas, panel judul, tombol Mulai Game, Pengaturan Audio, dan Keluar secara prosedural.
/// </summary>
[DisallowMultipleComponent]
public class StartMenuManager : MonoBehaviour
{
    [Header("Scene Settings")]
    [Tooltip("Jika aktif, Start Menu berjalan langsung di atas scene gameplay (3D live background) tanpa reload scene.")]
    [SerializeField] private bool overlayOnCurrentScene = false;
    [SerializeField] private string gameplaySceneName = "PolytopeGameEnvironment";
    [SerializeField] private float skyRotationSpeed = 1.8f;

    [Header("Title Settings")]
    [SerializeField] private string gameTitle = "CHRONICLES OF RIVERSIDE";
    [SerializeField] private string gameSubtitle = "DARK FANTASY ACTION RPG";

    private const string VolumePrefKey = "MasterVolume";

    private static readonly Color BgDark = new Color(0.05f, 0.05f, 0.07f, 1f);
    private static readonly Color BgOverlayTint = new Color(0.04f, 0.04f, 0.06f, 0.50f);
    private static readonly Color PanelObsidian = new Color(0.08f, 0.08f, 0.11f, 0.86f);
    private static readonly Color GoldTrim = new Color(0.82f, 0.66f, 0.32f, 1f);
    private static readonly Color GoldSoft = new Color(0.95f, 0.85f, 0.58f, 1f);
    private static readonly Color BtnNormal = new Color(0.14f, 0.13f, 0.18f, 0.96f);
    private static readonly Color BtnHover = new Color(0.24f, 0.20f, 0.14f, 1f);
    private static readonly Color BtnPressed = new Color(0.32f, 0.25f, 0.12f, 1f);
    private static readonly Color TextLight = new Color(0.94f, 0.92f, 0.86f, 1f);
    private static readonly Color TextMuted = new Color(0.68f, 0.65f, 0.58f, 1f);

    private Canvas _menuCanvas;
    private RectTransform _mainPanel;
    private RectTransform _settingsPanel;
    private Slider _volumeSlider;
    private Text _volumeValueTxt;
    private Font _defaultFont;
    private bool _isMenuActive = true;
    private readonly System.Collections.Generic.List<Behaviour> _pausedBehaviours = new System.Collections.Generic.List<Behaviour>();

    private void Awake()
    {
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        float savedVol = PlayerPrefs.GetFloat(VolumePrefKey, 1f);
        AudioListener.volume = savedVol;

        _defaultFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (_defaultFont == null)
            _defaultFont = Resources.GetBuiltinResource<Font>("Arial.ttf");

        EnsureEventSystem();
        BuildUI(savedVol);
    }

    private void Start()
    {
        if (!overlayOnCurrentScene) return;

        // Tahan kontrol player & HUD selama Start Menu aktif, sementara langit 3D tetap bergerak
        var playerCtrl = FindFirstObjectByType<ThirdPersonPlayerController>();
        if (playerCtrl != null && playerCtrl.enabled)
        {
            playerCtrl.enabled = false;
            _pausedBehaviours.Add(playerCtrl);
        }

        if (GameUIManager.Instance != null && GameUIManager.Instance.enabled)
        {
            GameUIManager.Instance.enabled = false;
            _pausedBehaviours.Add(GameUIManager.Instance);
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void Update()
    {
        if (!_isMenuActive) return;

        if (RenderSettings.skybox != null && RenderSettings.skybox.HasProperty("_Rotation"))
        {
            float rot = RenderSettings.skybox.GetFloat("_Rotation");
            RenderSettings.skybox.SetFloat("_Rotation", (rot + skyRotationSpeed * Time.unscaledDeltaTime) % 360f);
        }
    }

    private void EnsureEventSystem()
    {
        if (FindFirstObjectByType<EventSystem>() != null) return;

        var esGo = new GameObject("EventSystem");
        esGo.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
        esGo.AddComponent<InputSystemUIInputModule>();
#else
        esGo.AddComponent<StandaloneInputModule>();
#endif
    }

    private void BuildUI(float initialVolume)
    {
        var canvasGo = new GameObject("StartMenuCanvas");
        _menuCanvas = canvasGo.AddComponent<Canvas>();
        _menuCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _menuCanvas.sortingOrder = 100;

        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasGo.AddComponent<GraphicRaycaster>();

        RectTransform root = _menuCanvas.GetComponent<RectTransform>();

        if (!overlayOnCurrentScene)
        {
            // Fullscreen dark backdrop + optional gameplay screenshot background
            var bg = CreatePanel("Backdrop", root, BgDark);
            StretchFull(bg);

            Texture2D bgTex = Resources.Load<Texture2D>("StartMenuBg");
            if (bgTex != null)
            {
                var bgImgGo = new GameObject("BackgroundImage", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
                bgImgGo.transform.SetParent(root, false);
                var bgRect = bgImgGo.GetComponent<RectTransform>();
                StretchFull(bgRect);

                var rawImg = bgImgGo.GetComponent<RawImage>();
                rawImg.texture = bgTex;
                rawImg.raycastTarget = false;

                var fitter = bgImgGo.GetComponent<AspectRatioFitter>();
                fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                fitter.aspectRatio = (float)bgTex.width / Mathf.Max(1, bgTex.height);

                var darkOverlay = CreatePanel("DarkOverlay", root, BgOverlayTint);
                StretchFull(darkOverlay);
                darkOverlay.GetComponent<Image>().raycastTarget = false;
            }
        }

        // Decorative outer gold border
        var outerFrame = CreatePanel("OuterFrame", root, Color.clear);
        StretchFull(outerFrame, 36f);
        AddOutline(outerFrame.gameObject, GoldTrim, 2f);

        // Main Left-Aligned Card (keeps center character, horse, and sunset visible)
        _mainPanel = CreatePanel("MainMenuPanel", root, PanelObsidian);
        _mainPanel.anchorMin = new Vector2(0f, 0.5f);
        _mainPanel.anchorMax = new Vector2(0f, 0.5f);
        _mainPanel.pivot = new Vector2(0.5f, 0.5f);
        _mainPanel.anchoredPosition = new Vector2(360f, 0f);
        _mainPanel.sizeDelta = new Vector2(560f, 520f);
        AddOutline(_mainPanel.gameObject, GoldTrim, 2.5f);

        // Subtitle
        var subTxt = CreateText("Subtitle", _mainPanel, gameSubtitle, 18, GoldTrim, TextAnchor.MiddleCenter, FontStyle.Bold);
        SetRect(subTxt.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -55f), new Vector2(560f, 32f));

        // Game Title
        var titleTxt = CreateText("Title", _mainPanel, gameTitle, 40, GoldSoft, TextAnchor.MiddleCenter, FontStyle.Bold);
        SetRect(titleTxt.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -115f), new Vector2(580f, 70f));

        // Divider line
        var divider = CreatePanel("Divider", _mainPanel, GoldTrim);
        SetRect(divider, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -168f), new Vector2(420f, 2f));

        // Buttons
        CreateMenuButton("BtnPlay", _mainPanel, "MULAI GAME", new Vector2(0f, -240f), OnPlayClicked);
        CreateMenuButton("BtnSettings", _mainPanel, "PENGATURAN", new Vector2(0f, -330f), OnSettingsClicked);
        CreateMenuButton("BtnQuit", _mainPanel, "KELUAR", new Vector2(0f, -420f), OnQuitClicked);

        // Footer hint
        var footer = CreateText("Footer", root, "Tekan MULAI GAME untuk masuk ke dunia petualangan", 16, TextMuted, TextAnchor.MiddleCenter, FontStyle.Italic);
        SetRect(footer.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 64f), new Vector2(700f, 30f));

        BuildSettingsPanel(root, initialVolume);
    }

    private void BuildSettingsPanel(RectTransform root, float initialVolume)
    {
        _settingsPanel = CreatePanel("SettingsPanel", root, PanelObsidian);
        _settingsPanel.anchorMin = new Vector2(0.5f, 0.5f);
        _settingsPanel.anchorMax = new Vector2(0.5f, 0.5f);
        _settingsPanel.pivot = new Vector2(0.5f, 0.5f);
        _settingsPanel.sizeDelta = new Vector2(560f, 360f);
        AddOutline(_settingsPanel.gameObject, GoldTrim, 2.5f);

        var title = CreateText("SettingsTitle", _settingsPanel, "PENGATURAN", 30, GoldSoft, TextAnchor.MiddleCenter, FontStyle.Bold);
        SetRect(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -52f), new Vector2(480f, 45f));

        var volLabel = CreateText("VolumeLabel", _settingsPanel, "Master Volume", 20, TextLight, TextAnchor.MiddleLeft, FontStyle.Normal);
        SetRect(volLabel.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-80f, -135f), new Vector2(260f, 32f));

        _volumeValueTxt = CreateText("VolumeValue", _settingsPanel, $"{Mathf.RoundToInt(initialVolume * 100f)}%", 20, GoldSoft, TextAnchor.MiddleRight, FontStyle.Bold);
        SetRect(_volumeValueTxt.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(140f, -135f), new Vector2(120f, 32f));

        _volumeSlider = CreateSlider("VolumeSlider", _settingsPanel, new Vector2(0f, -185f), initialVolume);
        _volumeSlider.onValueChanged.AddListener(OnVolumeChanged);

        CreateMenuButton("BtnBack", _settingsPanel, "KEMBALI", new Vector2(0f, -285f), OnBackFromSettings);
        _settingsPanel.gameObject.SetActive(false);
    }

    private void OnPlayClicked()
    {
        if (overlayOnCurrentScene)
        {
            _isMenuActive = false;
            if (_menuCanvas != null)
                _menuCanvas.gameObject.SetActive(false);

            foreach (var b in _pausedBehaviours)
            {
                if (b != null) b.enabled = true;
            }
            _pausedBehaviours.Clear();

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            return;
        }

        SceneManager.LoadScene(gameplaySceneName);
    }

    private void OnSettingsClicked()
    {
        _mainPanel.gameObject.SetActive(false);
        _settingsPanel.gameObject.SetActive(true);
    }

    private void OnBackFromSettings()
    {
        _settingsPanel.gameObject.SetActive(false);
        _mainPanel.gameObject.SetActive(true);
    }

    private void OnVolumeChanged(float value)
    {
        AudioListener.volume = value;
        PlayerPrefs.SetFloat(VolumePrefKey, value);
        PlayerPrefs.Save();
        if (_volumeValueTxt != null)
            _volumeValueTxt.text = $"{Mathf.RoundToInt(value * 100f)}%";
    }

    private void OnQuitClicked()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private RectTransform CreatePanel(string name, Transform parent, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.color = color;
        return go.GetComponent<RectTransform>();
    }

    private Text CreateText(string name, Transform parent, string content, int fontSize, Color color, TextAnchor align, FontStyle style)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var txt = go.GetComponent<Text>();
        txt.font = _defaultFont;
        txt.text = content;
        txt.fontSize = fontSize;
        txt.color = color;
        txt.alignment = align;
        txt.fontStyle = style;
        return txt;
    }

    private Button CreateMenuButton(string name, Transform parent, string label, Vector2 anchoredPos, UnityEngine.Events.UnityAction onClick)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);

        var rect = go.GetComponent<RectTransform>();
        SetRect(rect, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), anchoredPos, new Vector2(360f, 62f));

        var img = go.GetComponent<Image>();
        img.color = BtnNormal;
        AddOutline(go, GoldTrim, 1.5f);

        var btn = go.GetComponent<Button>();
        var colors = btn.colors;
        colors.normalColor = BtnNormal;
        colors.highlightedColor = BtnHover;
        colors.pressedColor = BtnPressed;
        colors.selectedColor = BtnHover;
        btn.colors = colors;
        btn.onClick.AddListener(onClick);

        var txt = CreateText("Label", go.transform, label, 22, TextLight, TextAnchor.MiddleCenter, FontStyle.Bold);
        StretchFull(txt.rectTransform);

        return btn;
    }

    private Slider CreateSlider(string name, Transform parent, Vector2 anchoredPos, float value)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Slider));
        go.transform.SetParent(parent, false);
        var rect = go.GetComponent<RectTransform>();
        SetRect(rect, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), anchoredPos, new Vector2(400f, 24f));

        var bg = CreatePanel("Background", go.transform, new Color(0.16f, 0.16f, 0.20f, 1f));
        StretchFull(bg);
        AddOutline(bg.gameObject, GoldTrim, 1f);

        var fillArea = new GameObject("Fill Area", typeof(RectTransform));
        fillArea.transform.SetParent(go.transform, false);
        StretchFull(fillArea.GetComponent<RectTransform>(), 4f);

        var fill = CreatePanel("Fill", fillArea.transform, GoldTrim);
        StretchFull(fill);

        var handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
        handleArea.transform.SetParent(go.transform, false);
        StretchFull(handleArea.GetComponent<RectTransform>(), 0f);

        var handle = CreatePanel("Handle", handleArea.transform, GoldSoft);
        handle.sizeDelta = new Vector2(22f, 32f);

        var slider = go.GetComponent<Slider>();
        slider.fillRect = fill;
        slider.handleRect = handle;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.value = value;
        return slider;
    }

    private static void AddOutline(GameObject go, Color color, float distance)
    {
        var outline = go.AddComponent<Outline>();
        outline.effectColor = color;
        outline.effectDistance = new Vector2(distance, -distance);
    }

    private static void StretchFull(RectTransform rect, float padding = 0f)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(padding, padding);
        rect.offsetMax = new Vector2(-padding, -padding);
    }

    private static void SetRect(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size)
    {
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = pos;
        rect.sizeDelta = size;
    }
}
