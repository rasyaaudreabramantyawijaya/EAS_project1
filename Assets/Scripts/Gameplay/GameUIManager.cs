using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif

/// <summary>
/// Antarmuka Dark Fantasy Ornate RPG uGUI (terinspirasi Baldur's Gate 3):
/// - Top-Left: Medali Potret Elemen + Kartu Status Hero (HP/Stamina/Energy berbingkai emas antik, Mount Ribbon, Party Swap [1]/[2]) & Squad Sekutu
/// - Top-Center: Pita Waktu Siang/Malam ber-keycap [T] + Bingkai Target Musuh bermedali crest & HP Bar delayed trail
/// - Top-Right: Jurnal Village Conquest (diamond pips) & Panel EAS Live Telemetry [F2]
/// - Bottom-Center: Banner Prompt Konteks, Resource Pips ala BG3, Hotbar 6-Slot ber-ikon RPG (LMB..ESC) dengan keycap badge & Hover Tooltip Card
/// - Center Modals: Grimoire Pause & Audio Settings (ESC), Knocked-Out Banner, dan Victory Overlay.
/// </summary>
[DisallowMultipleComponent]
public class GameUIManager : MonoBehaviour
{
    public static GameUIManager Instance { get; private set; }
    public static bool IsPaused { get; private set; }

    private Canvas _canvas;
    private RectTransform _canvasRoot;

    // Top-Left: Hero Medallion & Status
    private Image _heroCrestIcon;
    private Text _heroNameTxt;
    private Image _elementBadgeBg;
    private Text _elementBadgeTxt;
    private UIBar _playerHpBar;
    private UIBar _playerStaminaBar;
    private UIBar _playerEnergyBar;
    private Image _mountBadgeBg;
    private Text _mountBadgeTxt;
    private Image _partyCardPyroBg;
    private Image _partyCardHydroBg;
    private Text _partyCardPyroTxt;
    private Text _partyCardHydroTxt;

    // Top-Left below Player: Ally Companions
    private RectTransform _companionsPanel;
    private Text _companionsHeaderTxt;
    private readonly List<CompanionRow> _companionRows = new List<CompanionRow>();

    // Top-Center: Ornate Clock Ribbon & Target Enemy Crest Frame
    private Text _clockTxt;
    private RectTransform _targetEnemyPanel;
    private Text _targetEnemyTitleTxt;
    private Text _targetEnemyStateTxt;
    private Image _targetEnemyStateBg;
    private UIBar _targetEnemyHpBar;
    private EnemyAIController _trackedEnemy;

    // Top-Right: Conquest & Telemetry
    private RectTransform _conquestPanel;
    private Text _conquestHeaderTxt;
    private readonly List<Text> _conquestRowTxts = new List<Text>();
    private RectTransform _telemetryPanel;
    private Text _telemetryBodyTxt;

    // Bottom-Center: Context Prompt Banner, BG3 Resource Pips, 6-Slot Icon Hotbar & Hover Tooltip
    private RectTransform _promptPanel;
    private Text _promptKeyTxt;
    private Text _promptTxt;
    private RectTransform _mountedReticle;
    private Image _pipAction;
    private Image _pipBurst;
    private Image _pipDash;
    private Image _pipMount;
    private readonly HotbarSlot[] _hotbarSlots = new HotbarSlot[6];

    // Interactive BG3-style Hover Tooltip Card
    private RectTransform _tooltipCard;
    private Text _tooltipTitleTxt;
    private Text _tooltipCategoryTxt;
    private Text _tooltipDescTxt;
    private Text _tooltipFooterTxt;
    private Image _tooltipWatermarkIcon;
    private int _hoveredSlotIndex = -1;

    // Center Overlays: Knocked Out, Victory, Pause
    private RectTransform _knockedOutBanner;
    private RectTransform _victoryModal;
    private Text _victoryStatsTxt;
    private RectTransform _pauseModal;
    private Slider _volumeSlider;
    private Text _volumeValueTxt;
    private Text _audioStatusTxt;

    private struct CompanionRow
    {
        public RectTransform Root;
        public Text NameAndState;
        public UIBar HpBar;
    }

    private struct HotbarSlot
    {
        public RectTransform Root;
        public Image FrameBg;
        public Image IconImg;
        public Image CooldownFill;
        public Text CooldownBigTxt;
        public Text KeyLabel;
        public Text TitleLabel;
        public Text SubLabel;
    }

    public Canvas RootCanvas => _canvas;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        IsPaused = false;
        Time.timeScale = 1f;

        EnsureEventSystem();
        BuildCanvasHierarchy();
    }

    private void Start()
    {
        if (CharacterAudioController.Instance != null && _volumeSlider != null)
        {
            _volumeSlider.SetValueWithoutNotify(CharacterAudioController.Instance.masterVolume);
            UpdateVolumeLabel(CharacterAudioController.Instance.masterVolume);
        }
        RefreshAll(snapBars: true);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        IsPaused = false;
        Time.timeScale = 1f;
    }

    private void Update()
    {
        bool pauseToggle = false;
#if ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current ?? InputSystem.GetDevice<Keyboard>();
        if (kb != null)
        {
            if (!kb.enabled) InputSystem.EnableDevice(kb);
            pauseToggle |= kb.escapeKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame;
        }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        pauseToggle |= Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P);
#endif

        if (pauseToggle)
        {
            SetPauseMenuOpen(!IsPaused);
            CharacterAudioController.Instance?.PlayUiClick();
        }

        RefreshAll(snapBars: false);
    }

    public void SetPauseMenuOpen(bool open)
    {
        IsPaused = open;
        Time.timeScale = open ? 0f : 1f;
        if (_pauseModal != null) _pauseModal.gameObject.SetActive(open);
        if (open) HideSlotTooltip();

        ThirdPersonCamera cam = Camera.main != null ? Camera.main.GetComponent<ThirdPersonCamera>() : null;
        if (cam != null)
        {
            cam.SetCursorLock(!open);
        }
        else
        {
            Cursor.lockState = open ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = open;
        }

        if (open && CharacterAudioController.Instance != null && _volumeSlider != null)
        {
            _volumeSlider.SetValueWithoutNotify(CharacterAudioController.Instance.masterVolume);
            UpdateVolumeLabel(CharacterAudioController.Instance.masterVolume);
        }
    }

    private static void EnsureEventSystem()
    {
        EventSystem es = FindFirstObjectByType<EventSystem>();
        if (es == null)
        {
            GameObject esGo = new GameObject("EAS_EventSystem");
            es = esGo.AddComponent<EventSystem>();
        }

#if ENABLE_INPUT_SYSTEM
        if (es.GetComponent<InputSystemUIInputModule>() == null)
        {
            StandaloneInputModule legacy = es.GetComponent<StandaloneInputModule>();
            if (legacy != null) Destroy(legacy);
            es.gameObject.AddComponent<InputSystemUIInputModule>();
        }
#else
        if (es.GetComponent<StandaloneInputModule>() == null)
        {
            es.gameObject.AddComponent<StandaloneInputModule>();
        }
#endif
    }

    private void BuildCanvasHierarchy()
    {
        GameObject canvasGo = new GameObject("EAS_RPG_HUD_Canvas", typeof(RectTransform));
        canvasGo.transform.SetParent(transform, false);

        _canvas = canvasGo.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 50;

        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        canvasGo.AddComponent<GraphicRaycaster>();
        _canvasRoot = canvasGo.GetComponent<RectTransform>();

        BuildTopLeftPlayerHud();
        BuildCompanionsHud();
        BuildTopCenterClockAndBossBar();
        BuildTopRightConquestAndTelemetry();
        BuildBottomPromptAndHotbar();
        BuildHotbarTooltipCard();
        BuildMountedReticle();
        BuildCenterOverlays();
    }

    private void BuildMountedReticle()
    {
        _mountedReticle = RuntimeUI.Rect("MountedReticle", _canvasRoot);
        RuntimeUI.Place(_mountedReticle, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30f, 30f));

        Image dot = RuntimeUI.SimpleImg("Dot", _mountedReticle, RuntimeUI.PipDiamondSprite, new Color(RuntimeUI.GoldBright.r, RuntimeUI.GoldBright.g, RuntimeUI.GoldBright.b, 0.92f));
        RuntimeUI.Place(dot.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(6f, 6f));

        Color tickCol = new Color(0.95f, 0.88f, 0.72f, 0.72f);
        Image hL = RuntimeUI.Img("HL", _mountedReticle, tickCol);
        RuntimeUI.Place(hL.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-10f, 0f), new Vector2(6f, 1.6f));
        Image hR = RuntimeUI.Img("HR", _mountedReticle, tickCol);
        RuntimeUI.Place(hR.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(10f, 0f), new Vector2(6f, 1.6f));
        Image vT = RuntimeUI.Img("VT", _mountedReticle, tickCol);
        RuntimeUI.Place(vT.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(1.6f, 6f));
        Image vB = RuntimeUI.Img("VB", _mountedReticle, tickCol);
        RuntimeUI.Place(vB.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(1.6f, 6f));

        _mountedReticle.gameObject.SetActive(false);
    }

    // =========================================================================
    // 1. TOP-LEFT: BG3 Hero Medallion, Vitals Card, Party Tabs & Companions
    // =========================================================================
    private void BuildTopLeftPlayerHud()
    {
        // Ornate obsidian-gold panel shifted right slightly so circular Hero Medallion overlaps the left border (BG3 silhouette)
        RectTransform panel = RuntimeUI.Panel("PlayerStatusPanel", _canvasRoot, new Vector2(0f, 1f), new Vector2(48f, -18f), new Vector2(404f, 214f), accent: true);

        // Circular Hero Portrait Medallion overlapping top-left corner
        Image medal = RuntimeUI.SimpleImg("HeroMedallion", panel, RuntimeUI.MedallionSprite, Color.white);
        RuntimeUI.Place(medal.rectTransform, new Vector2(0f, 1f), new Vector2(-34f, -6f), new Vector2(78f, 78f));

        _heroCrestIcon = RuntimeUI.SimpleImg("HeroCrest", medal.transform, RuntimeUI.GetIcon("pyro_crest"), Color.white);
        RuntimeUI.Place(_heroCrestIcon.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(52f, 52f));

        // Hero Name (Serif) + Gilded Element Pill
        _heroNameTxt = RuntimeUI.Txt("HeroName", panel, "Pyro Ranger", 20, RuntimeUI.TextMain, TextAnchor.MiddleLeft, FontStyle.Bold, shadow: true, serif: true);
        RuntimeUI.Place(_heroNameTxt.rectTransform, new Vector2(0f, 1f), new Vector2(52f, -12f), new Vector2(236f, 26f));

        _elementBadgeBg = RuntimeUI.SlicedImg("ElementBadge", panel, RuntimeUI.SlotFrameSprite, RuntimeUI.Pyro);
        RuntimeUI.Place(_elementBadgeBg.rectTransform, new Vector2(1f, 1f), new Vector2(-16f, -13f), new Vector2(86f, 24f));
        _elementBadgeTxt = RuntimeUI.Txt("ElementTxt", _elementBadgeBg.transform, "PYRO", 11, RuntimeUI.TextMain, TextAnchor.MiddleCenter, FontStyle.Bold, serif: true);
        RuntimeUI.Stretch(_elementBadgeTxt.rectTransform);

        RuntimeUI.Divider("HeaderRule", panel, new Vector2(0.5f, 1f), new Vector2(18f, -41f), 336f, 0.65f);

        // Vitals Bars (Richly shaded antique-bronze bordered bars)
        _playerHpBar = UIBar.Create("PlayerHPBar", panel, new Vector2(0f, 1f), new Vector2(50f, -48f), new Vector2(338f, 22f), RuntimeUI.HpGreen, 12, withTrail: true);
        _playerStaminaBar = UIBar.Create("PlayerStaminaBar", panel, new Vector2(0f, 1f), new Vector2(50f, -74f), new Vector2(338f, 16f), RuntimeUI.StaminaYellow, 11, withTrail: false);
        _playerEnergyBar = UIBar.Create("PlayerEnergyBar", panel, new Vector2(0f, 1f), new Vector2(16f, -95f), new Vector2(372f, 15f), RuntimeUI.EnergyBlue, 10, withTrail: false);

        // Mount Status Strip with recessed [F] keycap
        _mountBadgeBg = RuntimeUI.SlicedImg("MountBadge", panel, RuntimeUI.SubPanelSprite, Color.white);
        RuntimeUI.Place(_mountBadgeBg.rectTransform, new Vector2(0f, 1f), new Vector2(16f, -117f), new Vector2(372f, 28f));

        RuntimeUI.Keycap("MountKey", _mountBadgeBg.transform, "F", new Vector2(0f, 0.5f), new Vector2(7f, 0f), 22f, 20f, 11);
        _mountBadgeTxt = RuntimeUI.Txt("MountBadgeTxt", _mountBadgeBg.transform, "ON FOOT  •  Walk 3.8 / Run 6.2 m/s", 11, RuntimeUI.TextMain, TextAnchor.MiddleLeft, FontStyle.Bold);
        RuntimeUI.Place(_mountBadgeTxt.rectTransform, new Vector2(0f, 0.5f), new Vector2(36f, 0f), new Vector2(330f, 22f));

        // Party Swap Tabs [1] Pyro | [2] Hydro (BG3 weapon-set / companion tab feel)
        _partyCardPyroBg = RuntimeUI.SlicedImg("PartyPyro", panel, RuntimeUI.SlotActiveSprite, Color.white);
        RuntimeUI.Place(_partyCardPyroBg.rectTransform, new Vector2(0f, 1f), new Vector2(16f, -152f), new Vector2(181f, 46f));
        RuntimeUI.Keycap("Key1", _partyCardPyroBg.transform, "1", new Vector2(0f, 0.5f), new Vector2(8f, 0f), 22f, 22f, 11);
        _partyCardPyroTxt = RuntimeUI.Txt("Txt", _partyCardPyroBg.transform, "Pyro Ranger\n<color=#E6C275>ACTIVE • Sword</color>", 11, RuntimeUI.TextMain, TextAnchor.MiddleLeft, FontStyle.Bold);
        RuntimeUI.Place(_partyCardPyroTxt.rectTransform, new Vector2(0f, 0.5f), new Vector2(36f, 0f), new Vector2(138f, 38f));

        _partyCardHydroBg = RuntimeUI.SlicedImg("PartyHydro", panel, RuntimeUI.SlotFrameSprite, Color.white);
        RuntimeUI.Place(_partyCardHydroBg.rectTransform, new Vector2(0f, 1f), new Vector2(207f, -152f), new Vector2(181f, 46f));
        RuntimeUI.Keycap("Key2", _partyCardHydroBg.transform, "2", new Vector2(0f, 0.5f), new Vector2(8f, 0f), 22f, 22f, 11);
        _partyCardHydroTxt = RuntimeUI.Txt("Txt", _partyCardHydroBg.transform, "Hydro Ranger\nStandby", 11, RuntimeUI.TextDim, TextAnchor.MiddleLeft, FontStyle.Normal);
        RuntimeUI.Place(_partyCardHydroTxt.rectTransform, new Vector2(0f, 0.5f), new Vector2(36f, 0f), new Vector2(138f, 38f));
    }

    private void BuildCompanionsHud()
    {
        _companionsPanel = RuntimeUI.Panel("CompanionsPanel", _canvasRoot, new Vector2(0f, 1f), new Vector2(48f, -242f), new Vector2(404f, 190f), accent: false);

        Image crest = RuntimeUI.SimpleImg("AllyIcon", _companionsPanel, RuntimeUI.GetIcon("ally"), Color.white);
        RuntimeUI.Place(crest.rectTransform, new Vector2(0f, 1f), new Vector2(12f, -9f), new Vector2(22f, 22f));

        _companionsHeaderTxt = RuntimeUI.Txt("Header", _companionsPanel, "ALLY COMPANIONS (0)", 13, RuntimeUI.Gold, TextAnchor.MiddleLeft, FontStyle.Bold, serif: true);
        RuntimeUI.Place(_companionsHeaderTxt.rectTransform, new Vector2(0f, 1f), new Vector2(40f, -10f), new Vector2(246f, 20f));

        RuntimeUI.Keycap("RecallKey", _companionsPanel, "R", new Vector2(1f, 1f), new Vector2(-68f, -9f), 22f, 20f, 10);
        Text recallLbl = RuntimeUI.Txt("RecallLbl", _companionsPanel, "Recall", 11, RuntimeUI.TextDim, TextAnchor.MiddleLeft, FontStyle.Normal);
        RuntimeUI.Place(recallLbl.rectTransform, new Vector2(1f, 1f), new Vector2(-14f, -10f), new Vector2(48f, 18f));

        RuntimeUI.Divider("AllyRule", _companionsPanel, new Vector2(0.5f, 1f), new Vector2(0f, -34f), 370f, 0.55f);

        for (int i = 0; i < 5; i++)
        {
            RectTransform row = RuntimeUI.Rect($"AllyRow_{i}", _companionsPanel);
            RuntimeUI.Place(row, new Vector2(0f, 1f), new Vector2(16f, -42f - i * 33f), new Vector2(372f, 28f));

            Text lbl = RuntimeUI.Txt("Lbl", row, "Villager", 11, RuntimeUI.TextMain, TextAnchor.UpperLeft, FontStyle.Bold);
            RuntimeUI.Place(lbl.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(372f, 15f));

            UIBar bar = UIBar.Create("AllyBar", row, new Vector2(0f, 1f), new Vector2(0f, -17f), new Vector2(372f, 9f), RuntimeUI.HpGreen, 0, withTrail: true);

            _companionRows.Add(new CompanionRow
            {
                Root = row,
                NameAndState = lbl,
                HpBar = bar
            });
        }

        _companionsPanel.gameObject.SetActive(false);
    }

    // =========================================================================
    // 2. TOP-CENTER: Medieval Clock Ribbon & BG3 Enemy Crest Target Frame
    // =========================================================================
    private void BuildTopCenterClockAndBossBar()
    {
        // Tapered medieval obsidian-gold clock ribbon
        RectTransform clockBanner = RuntimeUI.Banner("ClockPill", _canvasRoot, new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(310f, 38f));

        Image sunIcon = RuntimeUI.SimpleImg("SunIcon", clockBanner, RuntimeUI.GetIcon("sun"), Color.white);
        RuntimeUI.Place(sunIcon.rectTransform, new Vector2(0f, 0.5f), new Vector2(26f, 0f), new Vector2(22f, 22f));

        _clockTxt = RuntimeUI.Txt("ClockTxt", clockBanner, "12:00 • Siang", 14, RuntimeUI.GoldBright, TextAnchor.MiddleCenter, FontStyle.Bold, serif: true);
        RuntimeUI.Place(_clockTxt.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-14f, 0f), new Vector2(160f, 24f));

        RuntimeUI.Keycap("TimeKey", clockBanner, "T", new Vector2(1f, 0.5f), new Vector2(-74f, 0f), 22f, 20f, 10);
        Text timeHint = RuntimeUI.Txt("TimeHint", clockBanner, "Waktu", 11, RuntimeUI.TextDim, TextAnchor.MiddleLeft, FontStyle.Normal);
        RuntimeUI.Place(timeHint.rectTransform, new Vector2(1f, 0.5f), new Vector2(-24f, 0f), new Vector2(46f, 20f));

        // Target Enemy Frame (BG3 Portrait Medallion Crest crowning the top border)
        _targetEnemyPanel = RuntimeUI.Panel("TargetEnemyPanel", _canvasRoot, new Vector2(0.5f, 1f), new Vector2(0f, -78f), new Vector2(490f, 82f), accent: false);

        // Overlapping Enemy Crest Medallion at Top-Center (nod to BG3 Imp portrait crest!)
        Image enemyMedal = RuntimeUI.SimpleImg("EnemyMedallion", _targetEnemyPanel, RuntimeUI.MedallionSprite, Color.white);
        RuntimeUI.Place(enemyMedal.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, 20f), new Vector2(46f, 46f));
        Image enemyCrest = RuntimeUI.SimpleImg("EnemyCrest", enemyMedal.transform, RuntimeUI.GetIcon("enemy_crest"), Color.white);
        RuntimeUI.Place(enemyCrest.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30f, 30f));

        _targetEnemyTitleTxt = RuntimeUI.Txt("EnemyTitle", _targetEnemyPanel, "Imp Scout", 16, RuntimeUI.TextMain, TextAnchor.MiddleLeft, FontStyle.Bold, serif: true);
        RuntimeUI.Place(_targetEnemyTitleTxt.rectTransform, new Vector2(0f, 1f), new Vector2(18f, -12f), new Vector2(214f, 22f));

        _targetEnemyStateBg = RuntimeUI.SlicedImg("StateBadge", _targetEnemyPanel, RuntimeUI.KeycapSprite, new Color(0.52f, 0.24f, 0.14f, 0.95f));
        RuntimeUI.Place(_targetEnemyStateBg.rectTransform, new Vector2(1f, 1f), new Vector2(-18f, -12f), new Vector2(88f, 22f));
        _targetEnemyStateTxt = RuntimeUI.Txt("EnemyState", _targetEnemyStateBg.transform, "CHASE", 11, RuntimeUI.GoldBright, TextAnchor.MiddleCenter, FontStyle.Bold);
        RuntimeUI.Stretch(_targetEnemyStateTxt.rectTransform);

        RuntimeUI.Divider("EnemyRule", _targetEnemyPanel, new Vector2(0.5f, 1f), new Vector2(0f, -38f), 450f, 0.62f);

        _targetEnemyHpBar = UIBar.Create("TargetEnemyHPBar", _targetEnemyPanel, new Vector2(0.5f, 1f), new Vector2(0f, -45f), new Vector2(452f, 24f), RuntimeUI.HpRed, 13, withTrail: true);

        _targetEnemyPanel.gameObject.SetActive(false);
    }

    // =========================================================================
    // 3. TOP-RIGHT: BG3 Journal Conquest Card & EAS Live Telemetry Codex [F2]
    // =========================================================================
    private void BuildTopRightConquestAndTelemetry()
    {
        _conquestPanel = RuntimeUI.Panel("ConquestPanel", _canvasRoot, new Vector2(1f, 1f), new Vector2(-20f, -18f), new Vector2(382f, 174f), accent: true);

        Image crown = RuntimeUI.SimpleImg("CrownIcon", _conquestPanel, RuntimeUI.GetIcon("crown"), Color.white);
        RuntimeUI.Place(crown.rectTransform, new Vector2(0f, 1f), new Vector2(14f, -10f), new Vector2(22f, 22f));

        _conquestHeaderTxt = RuntimeUI.Txt("Header", _conquestPanel, "VILLAGE CONQUEST (0 / 5)", 14, RuntimeUI.GoldBright, TextAnchor.MiddleLeft, FontStyle.Bold, serif: true);
        RuntimeUI.Place(_conquestHeaderTxt.rectTransform, new Vector2(0f, 1f), new Vector2(42f, -11f), new Vector2(322f, 22f));

        RuntimeUI.Divider("ConquestRule", _conquestPanel, new Vector2(0.5f, 1f), new Vector2(0f, -37f), 348f, 0.65f);

        for (int i = 0; i < 6; i++)
        {
            Text row = RuntimeUI.Txt($"Zone_{i}", _conquestPanel, string.Empty, 12, RuntimeUI.TextMain, TextAnchor.MiddleLeft, FontStyle.Normal);
            RuntimeUI.Place(row.rectTransform, new Vector2(0f, 1f), new Vector2(16f, -45f - i * 21f), new Vector2(350f, 19f));
            _conquestRowTxts.Add(row);
        }

        _telemetryPanel = RuntimeUI.Panel("TelemetryPanel", _canvasRoot, new Vector2(1f, 1f), new Vector2(-20f, -202f), new Vector2(382f, 242f), accent: true);

        Text teleHeader = RuntimeUI.Txt("Header", _telemetryPanel, "EAS LIVE TELEMETRY", 13, RuntimeUI.GoldBright, TextAnchor.MiddleLeft, FontStyle.Bold, serif: true);
        RuntimeUI.Place(teleHeader.rectTransform, new Vector2(0f, 1f), new Vector2(16f, -11f), new Vector2(256f, 20f));

        RuntimeUI.Keycap("TeleKey", _telemetryPanel, "F2", new Vector2(1f, 1f), new Vector2(-14f, -10f), 30f, 20f, 10);

        RuntimeUI.Divider("TeleRule", _telemetryPanel, new Vector2(0.5f, 1f), new Vector2(0f, -36f), 348f, 0.65f);

        _telemetryBodyTxt = RuntimeUI.Txt("Body", _telemetryPanel, string.Empty, 11, RuntimeUI.TextMain, TextAnchor.UpperLeft, FontStyle.Normal);
        RuntimeUI.Place(_telemetryBodyTxt.rectTransform, new Vector2(0f, 1f), new Vector2(16f, -43f), new Vector2(350f, 160f));
        _telemetryBodyTxt.lineSpacing = 1.24f;

        // Plum-tinted BG3 footer bar for demo hotkeys
        Image teleFooter = RuntimeUI.SlicedImg("TeleFooter", _telemetryPanel, RuntimeUI.SubPanelSprite, new Color(1.15f, 0.90f, 1.12f, 0.95f));
        RuntimeUI.Place(teleFooter.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(354f, 24f));
        Text teleHints = RuntimeUI.Txt("TeleHints", teleFooter.transform,
            "<color=#E6C275>F1</color> Labels   •   <color=#E6C275>F3/F4</color> DDA   •   <color=#E6C275>F5</color> PCG   •   <color=#E6C275>F6</color> Reset",
            10, RuntimeUI.TextDim, TextAnchor.MiddleCenter, FontStyle.Bold);
        RuntimeUI.Stretch(teleHints.rectTransform);
    }

    // =========================================================================
    // 4. BOTTOM-CENTER: Tapered Prompt Banner, Resource Pips & BG3 Icon Hotbar
    // =========================================================================
    private void BuildBottomPromptAndHotbar()
    {
        // Ornate Tapered Context Prompt Banner directly above Resource Pips + Hotbar
        _promptPanel = RuntimeUI.Banner("ContextPrompt", _canvasRoot, new Vector2(0.5f, 0f), new Vector2(0f, 134f), new Vector2(564f, 38f));

        RectTransform keyCap = RuntimeUI.Keycap("PromptKey", _promptPanel, "F", new Vector2(0f, 0.5f), new Vector2(28f, 0f), 40f, 22f, 10);
        _promptKeyTxt = keyCap.GetComponentInChildren<Text>();

        _promptTxt = RuntimeUI.Txt("PromptTxt", _promptPanel, "Naik Kuda (Palomino Steed)", 13, RuntimeUI.GoldBright, TextAnchor.MiddleCenter, FontStyle.Bold, serif: true);
        RuntimeUI.Place(_promptTxt.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(24f, 0f), new Vector2(464f, 24f));
        _promptPanel.gameObject.SetActive(false);

        // BG3-style Resource Pips Dock floating cleanly at top center of Hotbar (Action ●, Heavy ▲, Dash/Shot ◆, Mount ★)
        RectTransform pipBar = RuntimeUI.SubPanel("ResourcePipBar", _canvasRoot, new Vector2(0.5f, 0f), new Vector2(0f, 108f), new Vector2(156f, 22f));
        _pipAction = RuntimeUI.SimpleImg("PipAction", pipBar, RuntimeUI.PipCircleSprite, new Color(0.28f, 0.86f, 0.46f, 1f));
        RuntimeUI.Place(_pipAction.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-42f, 0f), new Vector2(14f, 14f));
        _pipBurst = RuntimeUI.SimpleImg("PipBurst", pipBar, RuntimeUI.PipTriangleSprite, new Color(0.98f, 0.54f, 0.18f, 1f));
        RuntimeUI.Place(_pipBurst.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-14f, 0f), new Vector2(15f, 15f));
        _pipDash = RuntimeUI.SimpleImg("PipDash", pipBar, RuntimeUI.PipDiamondSprite, new Color(0.32f, 0.80f, 0.98f, 1f));
        RuntimeUI.Place(_pipDash.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(14f, 0f), new Vector2(14f, 14f));
        _pipMount = RuntimeUI.SimpleImg("PipMount", pipBar, RuntimeUI.PipDiamondSprite, RuntimeUI.GoldBright);
        RuntimeUI.Place(_pipMount.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(42f, 0f), new Vector2(14f, 14f));

        // Main BG3 Dark Fantasy Ornate Hotbar Dock (LMB..ESC)
        RectTransform hotbar = RuntimeUI.Panel("ActionHotbar", _canvasRoot, new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(616f, 102f), accent: false);

        string[] keys = { "LMB", "Q", "RMB", "F", "E", "ESC" };
        string[] titles = { "Sword Combo", "Heavy Slash", "Dodge Dash", "Mount Steed", "Ally Squad", "Menu / SFX" };
        string[] iconKeys = { "sword", "heavy", "dash", "horse", "ally", "menu" };

        float slotW = 88f;
        float slotH = 74f;
        float gap = 10f;
        float totalW = 6 * slotW + 5 * gap;
        float startX = (616f - totalW) * 0.5f;

        for (int i = 0; i < 6; i++)
        {
            int slotIdx = i;
            RectTransform slotRoot = RuntimeUI.Rect($"Slot_{i}", hotbar);
            RuntimeUI.Place(slotRoot, new Vector2(0f, 1f), new Vector2(startX + i * (slotW + gap), -10f), new Vector2(slotW, slotH));

            Image frameBg = RuntimeUI.SlicedImg("Frame", slotRoot, RuntimeUI.SlotFrameSprite, Color.white);
            frameBg.raycastTarget = true;
            RuntimeUI.Stretch(frameBg.rectTransform);

            // Crisp procedural RPG Skill Icon
            Image icon = RuntimeUI.SimpleImg("Icon", slotRoot, RuntimeUI.GetIcon(iconKeys[i]), Color.white);
            RuntimeUI.Place(icon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 5f), new Vector2(46f, 46f));

            // Cooldown Dark Veil
            Image cdFill = RuntimeUI.Img("CooldownFill", slotRoot, new Color(0.03f, 0.025f, 0.02f, 0.76f));
            cdFill.rectTransform.anchorMin = new Vector2(0f, 0f);
            cdFill.rectTransform.anchorMax = new Vector2(1f, 0f);
            cdFill.rectTransform.offsetMin = new Vector2(4f, 4f);
            cdFill.rectTransform.offsetMax = new Vector2(-4f, -4f);

            // Big countdown number centered when cooling down
            Text cdBig = RuntimeUI.Txt("CdBig", slotRoot, string.Empty, 16, RuntimeUI.GoldBright, TextAnchor.MiddleCenter, FontStyle.Bold, serif: true);
            RuntimeUI.Place(cdBig.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 5f), new Vector2(76f, 24f));

            // Recessed dark bar at bottom of icon tile for skill title
            Image titleStrip = RuntimeUI.Img("TitleStrip", slotRoot, new Color(0.04f, 0.032f, 0.028f, 0.88f));
            titleStrip.rectTransform.anchorMin = new Vector2(0f, 0f);
            titleStrip.rectTransform.anchorMax = new Vector2(1f, 0f);
            titleStrip.rectTransform.pivot = new Vector2(0.5f, 0f);
            titleStrip.rectTransform.offsetMin = new Vector2(4f, 4f);
            titleStrip.rectTransform.offsetMax = new Vector2(-4f, 22f);

            Text titleLbl = RuntimeUI.Txt("Title", titleStrip.transform, titles[i], 10, RuntimeUI.TextMain, TextAnchor.MiddleCenter, FontStyle.Bold);
            RuntimeUI.Stretch(titleLbl.rectTransform);

            // Recessed BG3 Keycap Badge tucked neatly at Top-Left of slot
            float capW = keys[i].Length >= 3 ? 34f : 20f;
            RectTransform cap = RuntimeUI.Keycap("KeyCap", slotRoot, keys[i], new Vector2(0f, 1f), new Vector2(4f, -4f), capW, 17f, 9);
            Text keyLbl = cap.GetComponentInChildren<Text>();

            // Small status readout at Top-Right of slot
            Text subLbl = RuntimeUI.Txt("Sub", slotRoot, "Ready", 9, RuntimeUI.TextDim, TextAnchor.UpperRight, FontStyle.Bold);
            RuntimeUI.Place(subLbl.rectTransform, new Vector2(1f, 1f), new Vector2(-5f, -5f), new Vector2(54f, 14f));

            // Hover trigger for interactive BG3 Tooltip Card
            HotbarSlotHoverTrigger trigger = frameBg.gameObject.AddComponent<HotbarSlotHoverTrigger>();
            trigger.Init(this, slotIdx);

            _hotbarSlots[i] = new HotbarSlot
            {
                Root = slotRoot,
                FrameBg = frameBg,
                IconImg = icon,
                CooldownFill = cdFill,
                CooldownBigTxt = cdBig,
                KeyLabel = keyLbl,
                TitleLabel = titleLbl,
                SubLabel = subLbl
            };
        }

        // Bottom decorative category strip (mirrors BG3 Common | Druid | Items | Passives tabs)
        Text tabRibbon = RuntimeUI.Txt("CategoryStrip", hotbar,
            "<color=#D9B86C>COMBAT</color>    •    <color=#A8967E>CAVALRY</color>    •    <color=#A8967E>SQUAD</color>    •    <color=#A8967E>GRIMOIRE</color>",
            9, RuntimeUI.TextDim, TextAnchor.MiddleCenter, FontStyle.Bold, shadow: false, serif: true);
        RuntimeUI.Place(tabRibbon.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(560f, 14f));
    }

    // =========================================================================
    // 4b. INTERACTIVE BG3-STYLE HOVER TOOLTIP CARD (Mirrors Jump / Piercing Shot)
    // =========================================================================
    private void BuildHotbarTooltipCard()
    {
        _tooltipCard = RuntimeUI.Panel("BG3HoverTooltip", _canvasRoot, new Vector2(0.5f, 0f), new Vector2(0f, 182f), new Vector2(360f, 166f), accent: false);

        // [T] Inspect-style header tag pill protruding top-left
        RectTransform tag = RuntimeUI.SubPanel("InspectTag", _tooltipCard, new Vector2(0f, 1f), new Vector2(10f, 18f), new Vector2(104f, 22f));
        RuntimeUI.Keycap("TagKey", tag, "i", new Vector2(0f, 0.5f), new Vector2(5f, 0f), 16f, 15f, 9);
        Text tagLbl = RuntimeUI.Txt("TagTxt", tag, "Skill Info", 10, RuntimeUI.TextDim, TextAnchor.MiddleLeft, FontStyle.Normal);
        RuntimeUI.Place(tagLbl.rectTransform, new Vector2(0f, 0.5f), new Vector2(26f, 0f), new Vector2(72f, 16f));

        // Large glowing watermark icon on top-right (just like BG3 Jump/Piercing Shot!)
        _tooltipWatermarkIcon = RuntimeUI.SimpleImg("Watermark", _tooltipCard, RuntimeUI.GetIcon("sword"), new Color(1f, 1f, 1f, 0.85f));
        RuntimeUI.Place(_tooltipWatermarkIcon.rectTransform, new Vector2(1f, 1f), new Vector2(-12f, -10f), new Vector2(64f, 64f));

        _tooltipTitleTxt = RuntimeUI.Txt("Title", _tooltipCard, "Sword Combo", 19, RuntimeUI.TextMain, TextAnchor.UpperLeft, FontStyle.Bold, serif: true);
        RuntimeUI.Place(_tooltipTitleTxt.rectTransform, new Vector2(0f, 1f), new Vector2(16f, -14f), new Vector2(256f, 26f));

        _tooltipCategoryTxt = RuntimeUI.Txt("Category", _tooltipCard, "Weapon Actions", 12, RuntimeUI.TextDim, TextAnchor.UpperLeft, FontStyle.Normal, serif: true);
        RuntimeUI.Place(_tooltipCategoryTxt.rectTransform, new Vector2(0f, 1f), new Vector2(16f, -40f), new Vector2(256f, 18f));

        _tooltipDescTxt = RuntimeUI.Txt("Desc", _tooltipCard, "Unleash a 4-hit elemental blade combo.", 12, new Color(0.86f, 0.81f, 0.72f, 1f), TextAnchor.UpperLeft, FontStyle.Normal);
        _tooltipDescTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
        RuntimeUI.Place(_tooltipDescTxt.rectTransform, new Vector2(0f, 1f), new Vector2(16f, -64f), new Vector2(326f, 52f));
        _tooltipDescTxt.lineSpacing = 1.2f;

        RuntimeUI.Divider("TipRule", _tooltipCard, new Vector2(0.5f, 0f), new Vector2(0f, 38f), 328f, 0.55f);

        // Deep plum footer strip with resource summary (BG3 signature)
        Image footer = RuntimeUI.Img("TipFooter", _tooltipCard, RuntimeUI.FooterPlum);
        footer.rectTransform.anchorMin = new Vector2(0f, 0f);
        footer.rectTransform.anchorMax = new Vector2(1f, 0f);
        footer.rectTransform.pivot = new Vector2(0.5f, 0f);
        footer.rectTransform.offsetMin = new Vector2(5f, 5f);
        footer.rectTransform.offsetMax = new Vector2(-5f, 35f);

        _tooltipFooterTxt = RuntimeUI.Txt("FooterTxt", footer.transform, "<color=#5CE678>● Action</color>   <color=#E6C275>◆ Melee 3.2m</color>", 11, RuntimeUI.TextMain, TextAnchor.MiddleLeft, FontStyle.Bold);
        RuntimeUI.Place(_tooltipFooterTxt.rectTransform, new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(326f, 22f));

        _tooltipCard.gameObject.SetActive(false);
    }

    public void ShowSlotTooltip(int slotIdx)
    {
        if (_tooltipCard == null || IsPaused) return;
        _hoveredSlotIndex = slotIdx;
        RefreshTooltipContent();
        _tooltipCard.gameObject.SetActive(true);
    }

    public void HideSlotTooltip(int slotIdx = -1)
    {
        if (slotIdx >= 0 && _hoveredSlotIndex != slotIdx) return;
        _hoveredSlotIndex = -1;
        if (_tooltipCard != null) _tooltipCard.gameObject.SetActive(false);
    }

    private void RefreshTooltipContent()
    {
        if (_hoveredSlotIndex < 0 || _hoveredSlotIndex >= 6 || _tooltipCard == null) return;
        ThirdPersonPlayerController p = ThirdPersonPlayerController.Instance;
        bool mounted = p != null && p.IsMounted;

        string title = string.Empty;
        string cat = string.Empty;
        string desc = string.Empty;
        string foot = string.Empty;
        string icon = "sword";

        switch (_hoveredSlotIndex)
        {
            case 0:
                title = mounted ? "Cavalry Slash" : "Sword Combo";
                cat = mounted ? "Mounted Weapon Action" : "Weapon Actions";
                desc = mounted
                    ? "Sweep your elemental blade from horseback without breaking stride or dismounting."
                    : "Chain up to 4 rhythmic sword slashes imbued with your active Pyro or Hydro aura.";
                foot = "<color=#5CE678>● Action</color>   <color=#E6C275>◆ Range 3.2m</color>   •   [LMB]";
                icon = mounted ? "cavalry" : "sword";
                break;
            case 1:
                title = mounted ? "Mounted Charge" : "Heavy Slash";
                cat = mounted ? "Cavalry Class Action" : "Class Actions";
                desc = mounted
                    ? "Drive your steed forward in an elemental shockwave cleave that knocks enemies back."
                    : "Unleash a heavy elemental shockwave cleave with high stagger and area impact.";
                foot = "<color=#FA8A30>▲ Bonus Burst</color>   <color=#E6C275>◆ AoE Shockwave</color>   •   [Q]";
                icon = mounted ? "charge" : "heavy";
                break;
            case 2:
                title = mounted ? "Elemental Shot" : "Dodge Dash";
                cat = mounted ? "Mounted Ranged Action" : "Mobility Action";
                desc = mounted
                    ? "Aim through the center reticle and loose a blazing elemental bolt from horseback."
                    : "Burst forward in an evasive dash to reposition or dodge incoming heavy blows.";
                foot = mounted
                    ? "<color=#52CCFA>◆ Ranged Bolt</color>   <color=#E6C275>◆ Reticle Aim</color>   •   [RMB]"
                    : "<color=#52CCFA>◆ Stamina</color>   <color=#E6C275>◆ Quick Evade</color>   •   [RMB]";
                icon = mounted ? "shot" : "dash";
                break;
            case 3:
                title = "Mount Steed";
                cat = "Exploration & Cavalry";
                desc = "Mount a nearby village steed, whistle to summon your horse, or dismount cleanly.";
                foot = "<color=#E6C275>◆ Gallop 14.5 m/s</color>   •   [F]";
                icon = "horse";
                break;
            case 4:
                title = "Ally Squad";
                cat = "Companion Command";
                desc = "Recruit nearby village guards to fight at your side or send them back to the plaza.";
                foot = "<color=#5CE678>● Companion</color>   <color=#E6C275>◆ [R] Recall</color>   •   [E]";
                icon = "ally";
                break;
            case 5:
                title = "Grimoire & Audio";
                cat = "System Menu";
                desc = "Open the pause menu, adjust master SFX volume, inspect controls, or toggle telemetry.";
                foot = "<color=#C7B299>◆ Pause / Settings</color>   •   [ESC]";
                icon = "menu";
                break;
        }

        _tooltipTitleTxt.text = title;
        _tooltipCategoryTxt.text = cat;
        _tooltipDescTxt.text = desc;
        _tooltipFooterTxt.text = foot;
        _tooltipWatermarkIcon.sprite = RuntimeUI.GetIcon(icon);

        // Position cleanly above the hovered slot
        float xOffset = (_hoveredSlotIndex - 2.5f) * 78f;
        _tooltipCard.anchoredPosition = new Vector2(Mathf.Clamp(xOffset, -240f, 240f), 178f);
    }

    // =========================================================================
    // 5. CENTER MODALS: Knocked-Out, Victory, and BG3 Grimoire Pause Modal
    // =========================================================================
    private void BuildCenterOverlays()
    {
        // Knocked-Out Respawn Banner
        _knockedOutBanner = RuntimeUI.Panel("KnockedOutBanner", _canvasRoot, new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(470f, 98f));
        Text koTitle = RuntimeUI.Txt("Title", _knockedOutBanner, "KNOCKED OUT!", 24, RuntimeUI.HpRed, TextAnchor.UpperCenter, FontStyle.Bold, serif: true);
        RuntimeUI.Place(koTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(430f, 30f));
        RuntimeUI.Divider("KoRule", _knockedOutBanner, new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), 380f, 0.55f);
        Text koSub = RuntimeUI.Txt("Sub", _knockedOutBanner, "Respawning at Home Village Plaza...", 14, RuntimeUI.TextMain, TextAnchor.LowerCenter, FontStyle.Normal, serif: true);
        RuntimeUI.Place(koSub.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(430f, 22f));
        _knockedOutBanner.gameObject.SetActive(false);

        // Victory Modal
        _victoryModal = RuntimeUI.Panel("VictoryModal", _canvasRoot, new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(536f, 204f));
        Text vicTitle = RuntimeUI.Txt("Title", _victoryModal, "ALL VILLAGES CONQUERED!", 25, RuntimeUI.GoldBright, TextAnchor.UpperCenter, FontStyle.Bold, serif: true);
        RuntimeUI.Place(vicTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(490f, 34f));
        RuntimeUI.Divider("VicRule", _victoryModal, new Vector2(0.5f, 1f), new Vector2(0f, -60f), 430f, 0.70f);
        _victoryStatsTxt = RuntimeUI.Txt("Stats", _victoryModal, "Clear Time: 0.0s", 15, RuntimeUI.TextMain, TextAnchor.MiddleCenter, FontStyle.Normal, serif: true);
        RuntimeUI.Place(_victoryStatsTxt.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 6f), new Vector2(480f, 26f));
        CreateButton("RestartVictoryBtn", _victoryModal, new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(226f, 42f),
            "PLAY AGAIN  (F6)", new Color(0.22f, 0.44f, 0.28f, 1f), () =>
            {
                CharacterAudioController.Instance?.PlayUiClick();
                if (GameLoopManager.Instance != null) GameLoopManager.Instance.RestartMatch();
            });
        _victoryModal.gameObject.SetActive(false);

        // BG3 Grimoire Pause & Audio / Controls Modal
        Image backdrop = RuntimeUI.Img("PauseModal", _canvasRoot, new Color(0.02f, 0.015f, 0.012f, 0.68f));
        backdrop.raycastTarget = true;
        RuntimeUI.Stretch(backdrop.rectTransform);
        _pauseModal = backdrop.rectTransform;

        RectTransform card = RuntimeUI.Panel("PauseCard", _pauseModal, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(704f, 476f), accent: true);

        // Medallion crest crowning the Pause Grimoire
        Image pauseMedal = RuntimeUI.SimpleImg("PauseMedallion", card, RuntimeUI.MedallionSprite, Color.white);
        RuntimeUI.Place(pauseMedal.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, 24f), new Vector2(54f, 54f));
        Image pauseIcon = RuntimeUI.SimpleImg("PauseIcon", pauseMedal.transform, RuntimeUI.GetIcon("menu"), Color.white);
        RuntimeUI.Place(pauseIcon.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(32f, 32f));

        Text pauseTitle = RuntimeUI.Txt("PauseTitle", card, "GAME MENU & SETTINGS", 24, RuntimeUI.GoldBright, TextAnchor.UpperCenter, FontStyle.Bold, serif: true);
        RuntimeUI.Place(pauseTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -26f), new Vector2(620f, 30f));

        _audioStatusTxt = RuntimeUI.Txt("AudioStatus", card, "Character, Sword & Horse SFX Engine Active", 12, RuntimeUI.TextDim, TextAnchor.UpperCenter, FontStyle.Normal);
        RuntimeUI.Place(_audioStatusTxt.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -56f), new Vector2(620f, 18f));

        RuntimeUI.Divider("PauseRule1", card, new Vector2(0.5f, 1f), new Vector2(0f, -80f), 620f, 0.68f);

        // SFX Master Volume Slider row
        Text volLabel = RuntimeUI.Txt("VolLabel", card, "SFX Master Volume", 15, RuntimeUI.TextMain, TextAnchor.MiddleLeft, FontStyle.Bold, serif: true);
        RuntimeUI.Place(volLabel.rectTransform, new Vector2(0f, 1f), new Vector2(44f, -96f), new Vector2(196f, 24f));

        _volumeValueTxt = RuntimeUI.Txt("VolVal", card, "85%", 15, RuntimeUI.GoldBright, TextAnchor.MiddleRight, FontStyle.Bold, serif: true);
        RuntimeUI.Place(_volumeValueTxt.rectTransform, new Vector2(1f, 1f), new Vector2(-44f, -96f), new Vector2(72f, 24f));

        _volumeSlider = CreateSlider("VolumeSlider", card, new Vector2(0.5f, 1f), new Vector2(46f, -98f), new Vector2(320f, 20f), 0.85f, val =>
        {
            if (CharacterAudioController.Instance != null) CharacterAudioController.Instance.SetVolume(val);
            UpdateVolumeLabel(val);
        });

        // Two-Column Recessed Parchment Controls Guide
        RectTransform guideBox = RuntimeUI.SubPanel("ControlsBox", card, new Vector2(0.5f, 1f), new Vector2(0f, -138f), new Vector2(624f, 242f));

        Text leftCol = RuntimeUI.Txt("LeftCol", guideBox,
            "<color=#E6C275><b>MOVEMENT & HORSE MOUNT</b></color>\n" +
            "• <b>WASD</b> : Jalan (3.8 m/s — natural)\n" +
            "• <b>Shift</b> : Lari (6.2 m/s) / Gallop (14.5 m/s)\n" +
            "• <b>[F]</b> : Naik / Turun / Panggil Kuda\n" +
            "• <b>Space</b> : Lompat (Karakter / Kuda)\n" +
            "• <b>[1] / [2]</b> : Ganti Pyro / Hydro Ranger\n" +
            "• <b>[T]</b> : Siklus Waktu (Pagi–Malam)",
            12, RuntimeUI.TextMain, TextAnchor.UpperLeft, FontStyle.Normal);
        RuntimeUI.Place(leftCol.rectTransform, new Vector2(0f, 1f), new Vector2(20f, -16f), new Vector2(286f, 206f));
        leftCol.lineSpacing = 1.32f;

        Text rightCol = RuntimeUI.Txt("RightCol", guideBox,
            "<color=#E6C275><b>COMBAT & EAS SYSTEMS</b></color>\n" +
            "• <b>Klik Kiri</b> : 4-Hit Combo / Tebas Berkuda\n" +
            "• <b>[Q]</b> : Heavy Slash / Serbuan Kuda\n" +
            "• <b>Klik Kanan</b> : Dodge Dash / Elem Shot (Kuda)\n" +
            "• <b>[C] / [E] / [R]</b> : Elem Bolt / Rekrut / Recall\n" +
            "• <b>[F1] / [F2]</b> : AI State Label / Telemetry\n" +
            "• <b>[F3–F5]</b> : Demo DDA & Regen PCG",
            12, RuntimeUI.TextMain, TextAnchor.UpperLeft, FontStyle.Normal);
        RuntimeUI.Place(rightCol.rectTransform, new Vector2(1f, 1f), new Vector2(-20f, -16f), new Vector2(286f, 206f));
        rightCol.lineSpacing = 1.32f;

        // Bottom Ornate Action Buttons
        CreateButton("ResumeBtn", card, new Vector2(0f, 0f), new Vector2(40f, 26f), new Vector2(182f, 44f),
            "RESUME  (Esc)", new Color(0.20f, 0.42f, 0.26f, 1f), () =>
            {
                CharacterAudioController.Instance?.PlayUiClick();
                SetPauseMenuOpen(false);
            });

        CreateButton("TelemetryBtn", card, new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(188f, 44f),
            "TELEMETRY  (F2)", new Color(0.24f, 0.30f, 0.46f, 1f), () =>
            {
                CharacterAudioController.Instance?.PlayUiClick();
                if (DDAManager.Instance != null) DDAManager.Instance.showDdaHud = !DDAManager.Instance.showDdaHud;
            });

        CreateButton("RestartBtn", card, new Vector2(1f, 0f), new Vector2(-40f, 26f), new Vector2(182f, 44f),
            "RESTART  (F6)", new Color(0.48f, 0.18f, 0.18f, 1f), () =>
            {
                SetPauseMenuOpen(false);
                if (GameLoopManager.Instance != null) GameLoopManager.Instance.RestartMatch();
            });

        _pauseModal.gameObject.SetActive(false);
    }

    private static Button CreateButton(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, string label, Color bgColor, UnityEngine.Events.UnityAction onClick)
    {
        Image bg = RuntimeUI.SlicedImg(name, parent, RuntimeUI.ButtonSprite, bgColor);
        bg.raycastTarget = true;
        RuntimeUI.Place(bg.rectTransform, anchor, pos, size);

        Button btn = bg.gameObject.AddComponent<Button>();
        btn.targetGraphic = bg;
        ColorBlock cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1.16f, 1.12f, 1.04f, 1f);
        cb.pressedColor = new Color(0.80f, 0.76f, 0.70f, 1f);
        btn.colors = cb;
        btn.onClick.AddListener(onClick);

        Text txt = RuntimeUI.Txt("Label", bg.transform, label, 13, RuntimeUI.TextMain, TextAnchor.MiddleCenter, FontStyle.Bold, serif: true);
        RuntimeUI.Stretch(txt.rectTransform);
        return btn;
    }

    private static Slider CreateSlider(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, float initialVal, UnityEngine.Events.UnityAction<float> onChanged)
    {
        RectTransform root = RuntimeUI.Rect(name, parent);
        RuntimeUI.Place(root, anchor, pos, size);

        Image track = RuntimeUI.SlicedImg("Track", root, RuntimeUI.SubPanelSprite, Color.white);
        track.raycastTarget = true;
        RuntimeUI.Stretch(track.rectTransform, 0f, 5f, 0f, 5f);

        RectTransform fillArea = RuntimeUI.Rect("FillArea", root);
        RuntimeUI.Stretch(fillArea, 2f, 6f, 2f, 6f);
        Image fill = RuntimeUI.SlicedImg("Fill", fillArea, RuntimeUI.BarFillSprite, RuntimeUI.Gold);
        RuntimeUI.Stretch(fill.rectTransform);

        RectTransform handleSlide = RuntimeUI.Rect("HandleArea", root);
        RuntimeUI.Stretch(handleSlide);
        Image handle = RuntimeUI.SimpleImg("Handle", handleSlide, RuntimeUI.PipDiamondSprite, RuntimeUI.GoldBright);
        handle.raycastTarget = true;
        handle.rectTransform.sizeDelta = new Vector2(22f, 22f);

        Slider slider = root.gameObject.AddComponent<Slider>();
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.fillRect = fill.rectTransform;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        slider.direction = Slider.Direction.LeftToRight;
        slider.SetValueWithoutNotify(initialVal);
        slider.onValueChanged.AddListener(onChanged);
        return slider;
    }

    private void UpdateVolumeLabel(float val)
    {
        if (_volumeValueTxt != null) _volumeValueTxt.text = $"{Mathf.RoundToInt(val * 100f)}%";
    }

    // =========================================================================
    // LIVE HUD REFRESH
    // =========================================================================
    public void RefreshAll(bool snapBars)
    {
        float dt = snapBars ? 1f : (Time.unscaledDeltaTime > 0f ? Mathf.Min(0.1f, Time.unscaledDeltaTime) : 0.016f);
        ThirdPersonPlayerController p = ThirdPersonPlayerController.Instance;

        RefreshPlayerHud(p, dt, snapBars);
        RefreshCompanionsHud(dt, snapBars);
        RefreshClockAndTargetEnemy(p, dt, snapBars);
        RefreshConquestAndTelemetry(p);
        RefreshPromptAndHotbar(p);
        RefreshModals(p);
    }

    private void RefreshPlayerHud(ThirdPersonPlayerController p, float dt, bool snap)
    {
        if (p == null) return;

        bool isPyro = p.ActiveCharacterIndex == 0;
        _heroNameTxt.text = p.ActiveCharacterName;
        if (_heroCrestIcon != null) _heroCrestIcon.sprite = RuntimeUI.GetIcon(isPyro ? "pyro_crest" : "hydro_crest");
        _elementBadgeBg.color = isPyro ? new Color(1.05f, 0.54f, 0.28f, 1f) : new Color(0.38f, 0.78f, 1.05f, 1f);
        _elementBadgeTxt.text = isPyro ? "PYRO" : "HYDRO";

        float hp01 = p.maxHp > 0.01f ? p.CurrentHp / p.maxHp : 0f;
        float st01 = p.maxStamina > 0.01f ? p.CurrentStamina / p.maxStamina : 0f;
        float en01 = p.maxEnergy > 0.01f ? p.CurrentEnergy / p.maxEnergy : 0f;

        if (snap)
        {
            _playerHpBar.SetImmediate(hp01);
            _playerStaminaBar.SetImmediate(st01);
            _playerEnergyBar.SetImmediate(en01);
        }
        else
        {
            _playerHpBar.Tick(hp01, dt);
            _playerStaminaBar.Tick(st01, dt);
            _playerEnergyBar.Tick(en01, dt);
        }

        _playerHpBar.FillImage.color = hp01 <= 0.30f ? RuntimeUI.HpRed : RuntimeUI.HpGreen;
        _playerHpBar.Label.text = $"HP  {Mathf.CeilToInt(Mathf.Max(0f, p.CurrentHp))} / {Mathf.RoundToInt(p.maxHp)}";
        _playerStaminaBar.Label.text = $"STAMINA  {Mathf.RoundToInt(p.CurrentStamina)} / {Mathf.RoundToInt(p.maxStamina)}";
        _playerEnergyBar.Label.text = $"ENERGY  {Mathf.RoundToInt(p.CurrentEnergy)}%";

        if (p.IsMounted && p.ActiveHorse != null)
        {
            _mountBadgeBg.color = new Color(1.35f, 1.15f, 0.76f, 0.98f);
            _mountBadgeTxt.color = RuntimeUI.GoldBright;
            string mode = p.IsSprinting ? "GALLOP" : (p.CurrentPlanarSpeed > 0.5f ? "TROT" : "IDLE");
            _mountBadgeTxt.text = $"MOUNTED: {p.ActiveHorse.horseName.ToUpper()} ({mode}) • {p.horseTrotSpeed:F1}/{p.horseGallopSpeed:F1} m/s";
        }
        else
        {
            _mountBadgeBg.color = Color.white;
            _mountBadgeTxt.color = RuntimeUI.TextMain;
            _mountBadgeTxt.text = $"ON FOOT  •  Walk {p.walkSpeed:F1} / Run {p.sprintSpeed:F1} m/s  (Mount)";
        }

        _partyCardPyroBg.sprite = isPyro ? RuntimeUI.SlotActiveSprite : RuntimeUI.SlotFrameSprite;
        _partyCardPyroBg.color = isPyro ? new Color(1.12f, 0.96f, 0.84f, 1f) : new Color(0.86f, 0.84f, 0.82f, 0.92f);
        _partyCardPyroTxt.color = isPyro ? RuntimeUI.TextMain : RuntimeUI.TextDim;
        _partyCardPyroTxt.fontStyle = isPyro ? FontStyle.Bold : FontStyle.Normal;
        _partyCardPyroTxt.text = isPyro ? "Pyro Ranger\n<color=#E6C275>ACTIVE • Sword</color>" : "Pyro Ranger\nStandby";

        _partyCardHydroBg.sprite = !isPyro ? RuntimeUI.SlotActiveSprite : RuntimeUI.SlotFrameSprite;
        _partyCardHydroBg.color = !isPyro ? new Color(0.86f, 1.02f, 1.14f, 1f) : new Color(0.86f, 0.84f, 0.82f, 0.92f);
        _partyCardHydroTxt.color = !isPyro ? RuntimeUI.TextMain : RuntimeUI.TextDim;
        _partyCardHydroTxt.fontStyle = !isPyro ? FontStyle.Bold : FontStyle.Normal;
        _partyCardHydroTxt.text = !isPyro ? "Hydro Ranger\n<color=#7CCDF5>ACTIVE • Sword</color>" : "Hydro Ranger\nStandby";
    }

    private void RefreshCompanionsHud(float dt, bool snap)
    {
        int recruited = VillageNPCController.RecruitedCount;
        if (recruited <= 0)
        {
            if (_companionsPanel.gameObject.activeSelf) _companionsPanel.gameObject.SetActive(false);
            return;
        }

        if (!_companionsPanel.gameObject.activeSelf) _companionsPanel.gameObject.SetActive(true);
        _companionsHeaderTxt.text = $"ALLY COMPANIONS ({recruited})";

        int shown = 0;
        for (int i = 0; i < VillageNPCController.AllNpcs.Count && shown < _companionRows.Count; i++)
        {
            VillageNPCController npc = VillageNPCController.AllNpcs[i];
            if (npc == null || !npc.IsRecruited) continue;

            CompanionRow row = _companionRows[shown];
            row.Root.gameObject.SetActive(true);
            float ratio = npc.IsDowned ? 0f : (npc.CurrentHp / Mathf.Max(1f, npc.maxHp));
            if (snap) row.HpBar.SetImmediate(ratio);
            else row.HpBar.Tick(ratio, dt);
            row.HpBar.FillImage.color = npc.IsDowned ? RuntimeUI.StaminaYellow : RuntimeUI.HpGreen;
            row.NameAndState.text = $"{npc.displayName}  •  <color=#C7B59B>{Mathf.CeilToInt(npc.CurrentHp)}/{Mathf.RoundToInt(npc.maxHp)} ({npc.CurrentActivityText})</color>";
            shown++;
        }

        for (int i = shown; i < _companionRows.Count; i++)
        {
            _companionRows[i].Root.gameObject.SetActive(false);
        }

        _companionsPanel.sizeDelta = new Vector2(404f, 48f + shown * 33f);
    }

    private void RefreshClockAndTargetEnemy(ThirdPersonPlayerController p, float dt, bool snap)
    {
        DayNightCycleManager sky = DayNightCycleManager.Instance;
        if (sky != null)
        {
            _clockTxt.text = $"{sky.FormattedClock} • {sky.CurrentPhaseLabel}";
        }

        EnemyAIController target = SelectBestHudEnemy(p);
        if (target == null)
        {
            _trackedEnemy = null;
            if (_targetEnemyPanel.gameObject.activeSelf) _targetEnemyPanel.gameObject.SetActive(false);
            return;
        }

        bool switchedTarget = _trackedEnemy != target;
        _trackedEnemy = target;
        if (!_targetEnemyPanel.gameObject.activeSelf) _targetEnemyPanel.gameObject.SetActive(true);

        _targetEnemyTitleTxt.text = target.DisplayTitle;
        string st = target.CurrentState.ToString().ToUpper();
        _targetEnemyStateTxt.text = st;
        if (_targetEnemyStateBg != null)
        {
            _targetEnemyStateBg.color = st == "ATTACK"
                ? new Color(0.68f, 0.22f, 0.16f, 0.96f)
                : (st == "FLEE" ? new Color(0.24f, 0.44f, 0.56f, 0.96f) : new Color(0.46f, 0.34f, 0.16f, 0.96f));
        }

        float ratio = target.maxHp > 0.01f ? target.CurrentHp / target.maxHp : 0f;
        if (snap || switchedTarget) _targetEnemyHpBar.SetImmediate(ratio);
        else _targetEnemyHpBar.Tick(ratio, dt);

        _targetEnemyHpBar.FillImage.color = target.maxHp >= 150f ? new Color(0.88f, 0.56f, 0.14f, 1f) : RuntimeUI.HpRed;
        _targetEnemyHpBar.Label.text = $"{Mathf.CeilToInt(Mathf.Max(0f, target.CurrentHp))} / {Mathf.RoundToInt(target.maxHp)} HP";
    }

    private static EnemyAIController SelectBestHudEnemy(ThirdPersonPlayerController p)
    {
        if (p == null) return null;
        if (p.LastHitEnemy != null && !p.LastHitEnemy.IsDead && Time.time - p.LastHitEnemyTime <= 6.5f)
        {
            return p.LastHitEnemy;
        }

        EnemyAIController best = null;
        float bestDist = 15f;
        for (int i = 0; i < EnemyAIController.ActiveEnemies.Count; i++)
        {
            EnemyAIController e = EnemyAIController.ActiveEnemies[i];
            if (e == null || e.IsDead || !e.IsEngagedOrDamaged) continue;
            float d = Vector3.Distance(p.transform.position, e.transform.position);
            if (d < bestDist)
            {
                bestDist = d;
                best = e;
            }
        }
        return best;
    }

    private void RefreshConquestAndTelemetry(ThirdPersonPlayerController p)
    {
        GameLoopManager gm = GameLoopManager.Instance;
        if (gm != null)
        {
            IReadOnlyList<TerritoryCaptureZone> zones = gm.Territories;
            int cap = 0;
            for (int i = 0; i < zones.Count; i++)
            {
                if (zones[i] != null && zones[i].IsCaptured) cap++;
            }
            _conquestHeaderTxt.text = $"VILLAGE CONQUEST ({cap} / {zones.Count})";

            int rowIdx = 0;
            for (int i = 0; i < zones.Count && rowIdx < _conquestRowTxts.Count; i++)
            {
                TerritoryCaptureZone z = zones[i];
                if (z == null) continue;
                Text row = _conquestRowTxts[rowIdx++];
                row.gameObject.SetActive(true);
                if (z.IsCaptured)
                {
                    row.color = new Color(0.46f, 0.90f, 0.60f);
                    row.text = $"◆  {z.territoryName}  —  CAPTURED";
                }
                else
                {
                    row.color = RuntimeUI.TextMain;
                    string distStr = p != null ? $"{Vector3.Distance(p.transform.position, z.transform.position):F0}m" : "-";
                    row.text = $"<color=#E6C275>◇</color>  {z.territoryName}  <color=#B5A28A>— {distStr} ({z.AliveDefenderCount} guards)</color>";
                }
            }
            for (int i = rowIdx; i < _conquestRowTxts.Count; i++)
            {
                _conquestRowTxts[i].gameObject.SetActive(false);
            }
            if (_conquestPanel != null)
            {
                float h = Mathf.Max(110f, 56f + rowIdx * 21f);
                _conquestPanel.sizeDelta = new Vector2(382f, h);
                if (_telemetryPanel != null) _telemetryPanel.anchoredPosition = new Vector2(-20f, -(28f + h));
            }
        }

        DDAManager dda = DDAManager.Instance;
        PCGWorldEcosystemManager pcg = PCGWorldEcosystemManager.Instance;
        bool showTele = dda != null && dda.showDdaHud;
        if (_telemetryPanel.gameObject.activeSelf != showTele) _telemetryPanel.gameObject.SetActive(showTele);

        if (showTele)
        {
            int sfxClips = CharacterAudioController.Instance != null ? CharacterAudioController.Instance.LoadedClipCount : 0;
            int sfxPlayed = CharacterAudioController.Instance != null ? CharacterAudioController.Instance.LastPlayedCount : 0;
            _telemetryBodyTxt.text =
                $"<color=#D9B86C>Difficulty:</color> {dda.difficultyIndex:F2} [{dda.CurrentTier}]   |   <color=#D9B86C>Perf:</color> {dda.LastPerformanceScore:F2}\n" +
                $"<color=#D9B86C>Accuracy:</color> {(dda.Accuracy * 100f):F0}%   |   <color=#D9B86C>Enemies:</color> {EnemyAIController.ActiveEnemies.Count}\n" +
                $"<color=#D9B86C>PCG Packs:</color> {dda.ForestPackCount} (Max {dda.MaxMonstersPerPack})   |   <color=#D9B86C>Forest:</color> {(pcg != null ? pcg.ActiveForestMonsterCount : 0)}\n" +
                $"<color=#D9B86C>Mix:</color> Brute {(dda.BruteRatio * 100f):F0}% • Caster {(dda.RangedRatio * 100f):F0}% • Respawn {dda.RespawnInterval:F0}s\n" +
                $"<color=#D9B86C>Pickups:</color> Heal {dda.HealMushroomCount} • Ore {dda.EnergyOreCount}\n" +
                $"<color=#D9B86C>AI Sight:</color> {dda.AISightRange:F1}m ({dda.AISightAngle:F0}°) • CD {dda.AIAttackCooldown:F2}s • Flee <{(dda.AIFleeHpThreshold * 100f):F0}%\n" +
                $"<color=#D9B86C>Tactics:</color> {(dda.AIUseTacticalBehavior ? "ACTIVE (Flank/Cover)" : "STANDARD")}   |   <color=#D9B86C>SFX:</color> {sfxClips} ({sfxPlayed})";
        }
    }

    private void RefreshPromptAndHotbar(ThirdPersonPlayerController p)
    {
        if (p == null || p.IsDead)
        {
            if (_promptPanel.gameObject.activeSelf) _promptPanel.gameObject.SetActive(false);
            return;
        }

        if (_mountedReticle != null)
        {
            bool showReticle = !p.IsDead && !IsPaused && p.IsMounted;
            if (_mountedReticle.gameObject.activeSelf != showReticle) _mountedReticle.gameObject.SetActive(showReticle);
        }

        // Priority context prompt banner
        HorseMountController nearHorse = !p.IsMounted
            ? HorseMountController.FindNearestAvailableHorse(p.transform.position, p.horseMountRadius)
            : null;
        VillageNPCController nearNpc = VillageNPCController.FindNearestPromptTarget(p.transform.position, 3.8f);

        if (nearHorse != null)
        {
            _promptPanel.gameObject.SetActive(true);
            if (_promptKeyTxt != null) _promptKeyTxt.text = "F";
            _promptTxt.text = $"Naik Kuda ({nearHorse.horseName})  •  Lari Cepat";
        }
        else if (nearNpc != null && !p.IsMounted)
        {
            _promptPanel.gameObject.SetActive(true);
            if (_promptKeyTxt != null) _promptKeyTxt.text = "E";
            _promptTxt.text = nearNpc.IsRecruited
                ? $"Pulangkan {nearNpc.displayName} ke Desa"
                : $"Ajak {nearNpc.displayName} Bertarung Bersama";
        }
        else if (p.IsMounted && p.ActiveHorse != null)
        {
            _promptPanel.gameObject.SetActive(true);
            if (_promptKeyTxt != null) _promptKeyTxt.text = "LMB";
            _promptTxt.text = "Tebas  •  [RMB] Tembak  •  [Q] Serbuan  •  [F] Turun";
        }
        else
        {
            _promptPanel.gameObject.SetActive(false);
        }

        // Update 6 BG3 Icon Hotbar Slots
        // 0: LMB Sword Combo / Cavalry Slash
        _hotbarSlots[0].TitleLabel.text = p.IsMounted ? "Cavalry Slash" : "Sword Combo";
        _hotbarSlots[0].IconImg.sprite = RuntimeUI.GetIcon(p.IsMounted ? "cavalry" : "sword");
        UpdateSlot(0, 0f, $"Hit {p.ComboStep + 1}/4", false);

        // 1: Q Heavy Slash / Mounted Charge
        _hotbarSlots[1].TitleLabel.text = p.IsMounted ? "Mounted Charge" : "Heavy Slash";
        _hotbarSlots[1].IconImg.sprite = RuntimeUI.GetIcon(p.IsMounted ? "charge" : "heavy");
        float burstCd = p.BurstCooldownRemaining;
        float burstFill = p.burstCooldown > 0.01f ? Mathf.Clamp01(burstCd / p.burstCooldown) : 0f;
        UpdateSlot(1, burstFill, burstCd > 0.05f ? $"{burstCd:F1}s" : "Ready", false);

        // 2: RMB Dodge Dash / Mounted Elemental Shot
        float slot2Fill;
        if (p.IsMounted)
        {
            _hotbarSlots[2].TitleLabel.text = "Elem Shot";
            _hotbarSlots[2].IconImg.sprite = RuntimeUI.GetIcon("shot");
            float skCd = p.SkillCooldownRemaining;
            slot2Fill = Mathf.Clamp01(skCd / 0.65f);
            UpdateSlot(2, slot2Fill, skCd > 0.05f ? $"{skCd:F1}s" : "Aim", false);
        }
        else
        {
            _hotbarSlots[2].TitleLabel.text = "Dodge Dash";
            _hotbarSlots[2].IconImg.sprite = RuntimeUI.GetIcon("dash");
            float dashCd = p.DashCooldownRemaining;
            slot2Fill = p.dashCooldown > 0.01f ? Mathf.Clamp01(dashCd / p.dashCooldown) : 0f;
            UpdateSlot(2, slot2Fill, dashCd > 0.05f ? $"{dashCd:F1}s" : "Ready", false);
        }

        // 3: F Mount Steed
        UpdateSlot(3, 0f, p.IsMounted ? "RIDING" : "Mount", p.IsMounted);

        // 4: E Ally Squad
        int allies = VillageNPCController.RecruitedCount;
        UpdateSlot(4, 0f, allies > 0 ? $"x{allies}" : "Ally", allies > 0);

        // 5: Esc Game Menu
        UpdateSlot(5, 0f, IsPaused ? "OPEN" : "Menu", IsPaused);

        // Update BG3 Resource Pips along top edge of Hotbar
        if (_pipAction != null) _pipAction.color = new Color(0.28f, 0.88f, 0.48f, 1f);
        if (_pipBurst != null) _pipBurst.color = burstFill > 0.02f ? new Color(0.40f, 0.26f, 0.16f, 0.48f) : new Color(0.98f, 0.56f, 0.18f, 1f);
        if (_pipDash != null) _pipDash.color = slot2Fill > 0.02f ? new Color(0.18f, 0.30f, 0.36f, 0.48f) : new Color(0.32f, 0.82f, 0.98f, 1f);
        if (_pipMount != null) _pipMount.color = p.IsMounted ? RuntimeUI.GoldBright : new Color(0.54f, 0.44f, 0.30f, 0.55f);

        if (_hoveredSlotIndex >= 0) RefreshTooltipContent();
    }

    private void UpdateSlot(int idx, float cdRatio01, string subText, bool highlighted)
    {
        HotbarSlot s = _hotbarSlots[idx];
        bool cooling = cdRatio01 > 0.02f;
        s.CooldownFill.rectTransform.anchorMax = new Vector2(1f, Mathf.Clamp01(cdRatio01));
        s.CooldownBigTxt.text = cooling ? subText : string.Empty;
        s.SubLabel.text = cooling ? string.Empty : subText;
        s.SubLabel.color = highlighted ? RuntimeUI.GoldBright : RuntimeUI.TextDim;
        s.FrameBg.sprite = highlighted ? RuntimeUI.SlotActiveSprite : RuntimeUI.SlotFrameSprite;
        s.IconImg.color = cooling ? new Color(0.52f, 0.48f, 0.44f, 0.80f) : Color.white;
    }

    private void RefreshModals(ThirdPersonPlayerController p)
    {
        bool dead = p != null && p.IsDead;
        if (_knockedOutBanner.gameObject.activeSelf != dead) _knockedOutBanner.gameObject.SetActive(dead);

        GameLoopManager gm = GameLoopManager.Instance;
        bool victory = gm != null && gm.IsVictoryAchieved;
        if (_victoryModal.gameObject.activeSelf != victory) _victoryModal.gameObject.SetActive(victory);
        if (victory && _victoryStatsTxt != null)
        {
            _victoryStatsTxt.text = $"Clear Time: {gm.MatchElapsedSeconds:F1}s  •  Final DDA Difficulty: {(DDAManager.Instance != null ? DDAManager.Instance.difficultyIndex.ToString("F2") : "0.40")}";
        }

        if (IsPaused && _audioStatusTxt != null && CharacterAudioController.Instance != null)
        {
            _audioStatusTxt.text = $"Audio Engine Active  •  {CharacterAudioController.Instance.LoadedClipCount} SFX Clips Loaded  •  {CharacterAudioController.Instance.LastPlayedCount} Played";
        }
    }
}

/// <summary>Memicu BG3 Hover Tooltip Card saat kursor diarahkan ke slot hotbar (LMB..ESC).</summary>
public class HotbarSlotHoverTrigger : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private GameUIManager _manager;
    private int _slotIndex;

    public void Init(GameUIManager manager, int slotIndex)
    {
        _manager = manager;
        _slotIndex = slotIndex;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (_manager != null) _manager.ShowSlotTooltip(_slotIndex);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (_manager != null) _manager.HideSlotTooltip(_slotIndex);
    }
}
