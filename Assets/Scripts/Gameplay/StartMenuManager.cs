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
    private readonly System.Collections.Generic.List<EmberParticle> _embers = new System.Collections.Generic.List<EmberParticle>();
    private RectTransform _sunGlowRect;
    private AudioSource _bgmSource;
    private AudioSource _sfxSource;
    private AudioClip _clickClip;

    private struct EmberParticle
    {
        public RectTransform Rect;
        public Image Img;
        public float SpeedY;
        public float SwayFreq;
        public float SwayAmp;
        public float BaseX;
        public float Phase;
    }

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
        SetupAudio();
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

        float t = Time.unscaledTime;

        if (_sunGlowRect != null)
        {
            float pulse = 1f + Mathf.Sin(t * 1.1f) * 0.04f;
            _sunGlowRect.localScale = new Vector3(pulse, pulse, 1f);
        }

        for (int i = 0; i < _embers.Count; i++)
        {
            var e = _embers[i];
            if (e.Rect == null) continue;
            Vector2 pos = e.Rect.anchoredPosition;
            pos.y += e.SpeedY * Time.unscaledDeltaTime;
            pos.x = e.BaseX + Mathf.Sin(t * e.SwayFreq + e.Phase) * e.SwayAmp;
            if (pos.y > 580f)
            {
                pos.y = -580f;
            }
            e.Rect.anchoredPosition = pos;
        }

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
            BuildProceduralSunsetBackground(root);
        }

        // Decorative outer gold border
        var outerFrame = CreatePanel("OuterFrame", root, Color.clear);
        StretchFull(outerFrame, 36f);
        AddOutline(outerFrame.gameObject, GoldTrim, 2f);

        // Main Left-Aligned Card (fits inside the widescreen screenshot banner)
        _mainPanel = CreatePanel("MainMenuPanel", root, PanelObsidian);
        _mainPanel.anchorMin = new Vector2(0f, 0.5f);
        _mainPanel.anchorMax = new Vector2(0f, 0.5f);
        _mainPanel.pivot = new Vector2(0.5f, 0.5f);
        _mainPanel.anchoredPosition = new Vector2(330f, 0f);
        _mainPanel.sizeDelta = new Vector2(520f, 440f);
        AddOutline(_mainPanel.gameObject, GoldTrim, 2.5f);

        // Subtitle
        var subTxt = CreateText("Subtitle", _mainPanel, gameSubtitle, 16, GoldTrim, TextAnchor.MiddleCenter, FontStyle.Bold);
        SetRect(subTxt.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -42f), new Vector2(480f, 28f));

        // Game Title
        var titleTxt = CreateText("Title", _mainPanel, gameTitle, 34, GoldSoft, TextAnchor.MiddleCenter, FontStyle.Bold);
        SetRect(titleTxt.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -92f), new Vector2(490f, 58f));

        // Divider line
        var divider = CreatePanel("Divider", _mainPanel, GoldTrim);
        SetRect(divider, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -138f), new Vector2(380f, 2f));

        // Buttons
        CreateMenuButton("BtnPlay", _mainPanel, "MULAI GAME", new Vector2(0f, -200f), OnPlayClicked);
        CreateMenuButton("BtnSettings", _mainPanel, "PENGATURAN", new Vector2(0f, -278f), OnSettingsClicked);
        CreateMenuButton("BtnQuit", _mainPanel, "KELUAR", new Vector2(0f, -356f), OnQuitClicked);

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
        PlayClickSound();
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
        PlayClickSound();
        _mainPanel.gameObject.SetActive(false);
        _settingsPanel.gameObject.SetActive(true);
    }

    private void OnBackFromSettings()
    {
        PlayClickSound();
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

        go.AddComponent<MenuButtonAnimator>();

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

    private void BuildProceduralSunsetBackground(RectTransform root)
    {
        // Always draw the procedural sunset sky gradient as the base so there are no empty black bars
        var skyGo = new GameObject("SunsetSky", typeof(RectTransform), typeof(RawImage));
        skyGo.transform.SetParent(root, false);
        StretchFull(skyGo.GetComponent<RectTransform>());
        var skyImg = skyGo.GetComponent<RawImage>();
        skyImg.texture = CreateSunsetGradientTexture();
        skyImg.raycastTarget = false;

        Texture2D bgTex = Resources.Load<Texture2D>("StartMenuBg");
        if (bgTex != null)
        {
            // Ground fill at the bottom so the grass/earth area blends cleanly
            var groundFill = CreatePanel("GroundFill", root, new Color(0.04f, 0.05f, 0.03f, 0.96f));
            groundFill.anchorMin = new Vector2(0f, 0f);
            groundFill.anchorMax = new Vector2(1f, 0.35f);
            groundFill.offsetMin = Vector2.zero;
            groundFill.offsetMax = Vector2.zero;
            groundFill.GetComponent<Image>().raycastTarget = false;

            var bgGo = new GameObject("StartMenuBgImage", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
            bgGo.transform.SetParent(root, false);
            StretchFull(bgGo.GetComponent<RectTransform>());

            var rawImg = bgGo.GetComponent<RawImage>();
            rawImg.texture = bgTex;
            rawImg.raycastTarget = false;
            AddOutline(bgGo, GoldTrim, 2f);

            var fitter = bgGo.GetComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = (float)bgTex.width / Mathf.Max(1, bgTex.height);

            var subtleTint = CreatePanel("SubtleTint", root, new Color(0.03f, 0.03f, 0.05f, 0.18f));
            StretchFull(subtleTint);
            subtleTint.GetComponent<Image>().raycastTarget = false;
        }
        else
        {

            // 2. Glowing Sun & Halo on the right-center horizon
            var glowTex = CreateRadialGlowTexture();
            var sunGlowGo = new GameObject("SunGlow", typeof(RectTransform), typeof(RawImage));
            sunGlowGo.transform.SetParent(root, false);
            _sunGlowRect = sunGlowGo.GetComponent<RectTransform>();
            SetRect(_sunGlowRect, new Vector2(0.68f, 0.34f), new Vector2(0.68f, 0.34f), Vector2.zero, new Vector2(680f, 680f));
            var sunGlowImg = sunGlowGo.GetComponent<RawImage>();
            sunGlowImg.texture = glowTex;
            sunGlowImg.color = new Color(1f, 0.72f, 0.28f, 0.85f);
            sunGlowImg.raycastTarget = false;

            var sunCoreGo = new GameObject("SunCore", typeof(RectTransform), typeof(RawImage));
            sunCoreGo.transform.SetParent(root, false);
            SetRect(sunCoreGo.GetComponent<RectTransform>(), new Vector2(0.68f, 0.34f), new Vector2(0.68f, 0.34f), Vector2.zero, new Vector2(210f, 210f));
            var sunCoreImg = sunCoreGo.GetComponent<RawImage>();
            sunCoreImg.texture = glowTex;
            sunCoreImg.color = new Color(1f, 0.95f, 0.78f, 0.98f);
            sunCoreImg.raycastTarget = false;

            // 3. Layered dark mountain silhouettes
            var farHill = CreatePanel("FarHorizon", root, new Color(0.11f, 0.08f, 0.14f, 0.85f));
            farHill.anchorMin = new Vector2(0f, 0f);
            farHill.anchorMax = new Vector2(1f, 0.28f);
            farHill.offsetMin = Vector2.zero;
            farHill.offsetMax = Vector2.zero;
            farHill.GetComponent<Image>().raycastTarget = false;

            var nearHill = CreatePanel("NearHorizon", root, new Color(0.05f, 0.04f, 0.07f, 0.96f));
            nearHill.anchorMin = new Vector2(0f, 0f);
            nearHill.anchorMax = new Vector2(1f, 0.16f);
            nearHill.offsetMin = Vector2.zero;
            nearHill.offsetMax = Vector2.zero;
            nearHill.GetComponent<Image>().raycastTarget = false;
        }

        // 4. Drifting golden embers
        for (int i = 0; i < 28; i++)
        {
            var emberGo = new GameObject($"Ember_{i}", typeof(RectTransform), typeof(Image));
            emberGo.transform.SetParent(root, false);
            var rect = emberGo.GetComponent<RectTransform>();
            float size = Random.Range(3f, 8f);
            float baseX = Random.Range(-920f, 920f);
            float startY = Random.Range(-540f, 540f);
            SetRect(rect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(baseX, startY), new Vector2(size, size));

            var img = emberGo.GetComponent<Image>();
            img.color = new Color(1f, Random.Range(0.65f, 0.88f), 0.25f, Random.Range(0.35f, 0.85f));
            img.raycastTarget = false;

            _embers.Add(new EmberParticle
            {
                Rect = rect,
                Img = img,
                SpeedY = Random.Range(18f, 48f),
                SwayFreq = Random.Range(0.6f, 1.8f),
                SwayAmp = Random.Range(10f, 35f),
                BaseX = baseX,
                Phase = Random.Range(0f, Mathf.PI * 2f)
            });
        }
    }

    private static Texture2D CreateSunsetGradientTexture()
    {
        var tex = new Texture2D(1, 256, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;

        Color top = new Color(0.06f, 0.06f, 0.14f, 1f);
        Color midHigh = new Color(0.22f, 0.12f, 0.26f, 1f);
        Color midLow = new Color(0.58f, 0.24f, 0.18f, 1f);
        Color horizon = new Color(0.92f, 0.56f, 0.22f, 1f);

        for (int y = 0; y < 256; y++)
        {
            float t = y / 255f;
            Color c;
            if (t < 0.30f)
                c = Color.Lerp(horizon, midLow, t / 0.30f);
            else if (t < 0.62f)
                c = Color.Lerp(midLow, midHigh, (t - 0.30f) / 0.32f);
            else
                c = Color.Lerp(midHigh, top, (t - 0.62f) / 0.38f);

            tex.SetPixel(0, y, c);
        }
        tex.Apply();
        return tex;
    }

    private static Texture2D CreateRadialGlowTexture()
    {
        const int size = 128;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        float half = size * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - half) / half;
                float dy = (y - half) / half;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.Clamp01(1f - dist);
                alpha = alpha * alpha;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }
        tex.Apply();
        return tex;
    }

    private void SetupAudio()
    {
        if (FindFirstObjectByType<AudioListener>() == null)
            gameObject.AddComponent<AudioListener>();

        _bgmSource = gameObject.AddComponent<AudioSource>();
        _bgmSource.clip = CreateAmbientPadClip();
        _bgmSource.loop = true;
        _bgmSource.volume = 0.28f;
        _bgmSource.Play();

        _sfxSource = gameObject.AddComponent<AudioSource>();
        _sfxSource.playOnAwake = false;
        _sfxSource.volume = 0.65f;
        _clickClip = CreateClickClip();
    }

    private void PlayClickSound()
    {
        if (_sfxSource != null && _clickClip != null)
            _sfxSource.PlayOneShot(_clickClip);
    }

    private static AudioClip CreateAmbientPadClip()
    {
        const int sampleRate = 22050;
        const float duration = 6.0f;
        int samples = Mathf.RoundToInt(sampleRate * duration);
        float[] data = new float[samples];

        // Warm D-minor / suspended dark fantasy pad (D3, A3, F4, C4)
        float[] freqs = { 146.83f, 220.00f, 261.63f, 349.23f };
        for (int i = 0; i < samples; i++)
        {
            float t = (float)i / sampleRate;
            float env = Mathf.Sin(Mathf.PI * (t / duration));
            float sum = 0f;
            for (int f = 0; f < freqs.Length; f++)
            {
                float detune = 1f + Mathf.Sin(t * (0.4f + f * 0.15f)) * 0.003f;
                sum += Mathf.Sin(2f * Mathf.PI * freqs[f] * detune * t);
            }
            data[i] = (sum / freqs.Length) * 0.35f * (0.45f + 0.55f * env);
        }

        var clip = AudioClip.Create("StartMenuAmbientPad", samples, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static AudioClip CreateClickClip()
    {
        const int sampleRate = 22050;
        const float duration = 0.08f;
        int samples = Mathf.RoundToInt(sampleRate * duration);
        float[] data = new float[samples];

        for (int i = 0; i < samples; i++)
        {
            float t = (float)i / sampleRate;
            float env = Mathf.Exp(-t * 48f);
            float tone = Mathf.Sin(2f * Mathf.PI * 660f * t) * 0.6f + Mathf.Sin(2f * Mathf.PI * 990f * t) * 0.4f;
            data[i] = tone * env * 0.5f;
        }

        var clip = AudioClip.Create("StartMenuClick", samples, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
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

    private class MenuButtonAnimator : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        private Vector3 _targetScale = Vector3.one;
        private bool _isHovered;

        private void Update()
        {
            transform.localScale = Vector3.Lerp(transform.localScale, _targetScale, Time.unscaledDeltaTime * 14f);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _isHovered = true;
            _targetScale = Vector3.one * 1.07f;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _isHovered = false;
            _targetScale = Vector3.one;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            _targetScale = Vector3.one * 0.95f;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            _targetScale = _isHovered ? Vector3.one * 1.07f : Vector3.one;
        }
    }
}
