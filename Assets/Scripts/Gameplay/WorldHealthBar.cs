using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Health bar world-space (uGUI) di atas kepala karakter/musuh/NPC.
/// Dibangun prosedural; mengikuti target, billboard ke kamera, delayed damage trail.
/// </summary>
public class WorldHealthBar : MonoBehaviour
{
    private Canvas _canvas;
    private RectTransform _root;
    private UIBar _bar;
    private Text _title;
    private Text _subtitle;
    private Transform _follow;
    private float _height = 2.2f;
    private float _value01 = 1f;
    private bool _visible = true;
    private bool _forceHidden;
    private float _hideDistance = 42f;
    private CanvasGroup _group;

    public float Value01 => _value01;
    public bool IsVisible => _visible && !_forceHidden;
    public Canvas CanvasRef => _canvas;

    public static WorldHealthBar Attach(GameObject target, string title, Color fill, float extraHeight = 0.45f)
    {
        WorldHealthBar hb = target.GetComponent<WorldHealthBar>();
        if (hb == null) hb = target.AddComponent<WorldHealthBar>();
        hb.Build(title, fill, extraHeight);
        return hb;
    }

    private void Build(string title, Color fill, float extraHeight)
    {
        if (_canvas != null)
        {
            SetTitle(title);
            return;
        }

        _follow = transform;
        float top = 0f;
        Renderer[] rends = GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < rends.Length; i++)
        {
            if (rends[i] == null) continue;
            if (rends[i] is TrailRenderer || rends[i] is ParticleSystemRenderer) continue;
            if (rends[i].GetComponent<TextMesh>() != null) continue;
            float h = rends[i].bounds.max.y - transform.position.y;
            if (h > top && h < 8f) top = h;
        }
        _height = Mathf.Max(1.6f, top) + extraHeight;

        GameObject go = new GameObject("HPBar_" + gameObject.name, typeof(RectTransform));
        _canvas = go.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.WorldSpace;
        _canvas.sortingOrder = 10;
        _group = go.AddComponent<CanvasGroup>();
        _group.interactable = false;
        _group.blocksRaycasts = false;
        _root = go.GetComponent<RectTransform>();
        _root.sizeDelta = new Vector2(236f, 82f);
        _root.localScale = Vector3.one * 0.0060f;

        _title = RuntimeUI.Txt("Title", _root, title, 21, RuntimeUI.TextMain, TextAnchor.MiddleCenter, FontStyle.Bold, shadow: false, serif: true);
        RuntimeUI.Place(_title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(290f, 24f));
        Outline titleOl = _title.gameObject.AddComponent<Outline>();
        titleOl.effectColor = new Color(0.03f, 0.02f, 0.015f, 0.95f);
        titleOl.effectDistance = new Vector2(1.2f, -1.2f);

        _bar = UIBar.Create("Bar", _root, new Vector2(0.5f, 0.5f), new Vector2(0f, -1f), new Vector2(208f, 18f), fill, 0, true);

        _subtitle = RuntimeUI.Txt("Sub", _root, string.Empty, 15, RuntimeUI.TextDim, TextAnchor.MiddleCenter, FontStyle.Bold, shadow: false, serif: false);
        RuntimeUI.Place(_subtitle.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(290f, 20f));
        Outline subOl = _subtitle.gameObject.AddComponent<Outline>();
        subOl.effectColor = new Color(0.03f, 0.02f, 0.015f, 0.95f);
        subOl.effectDistance = new Vector2(1.1f, -1.1f);

        _bar.SetImmediate(1f);
        UpdateTransform(true);
    }

    public void SetValue(float cur, float max)
    {
        _value01 = max > 0.01f ? Mathf.Clamp01(cur / max) : 0f;
    }

    public void SetTitle(string t)
    {
        if (_title != null && _title.text != t) _title.text = t;
    }

    public void SetSubtitle(string t, Color c)
    {
        if (_subtitle == null) return;
        if (_subtitle.text != t) _subtitle.text = t;
        _subtitle.color = c;
    }

    public void SetFillColor(Color c)
    {
        if (_bar != null) _bar.FillImage.color = c;
    }

    public void SetVisible(bool v) => _visible = v;

    public void Hide()
    {
        _forceHidden = true;
        if (_canvas != null) _canvas.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (_canvas != null) Destroy(_canvas.gameObject);
    }

    private void LateUpdate()
    {
        if (_canvas == null) return;
        if (_forceHidden) return;
        UpdateTransform(false);
    }

    private void UpdateTransform(bool snap)
    {
        Camera cam = Camera.main;
        Vector3 pos = _follow.position + Vector3.up * _height;
        _root.position = pos;
        if (_canvas.worldCamera == null && cam != null) _canvas.worldCamera = cam;

        bool show = _visible;
        float dist = 0f;
        if (cam != null)
        {
            dist = Vector3.Distance(cam.transform.position, pos);
            _root.rotation = Quaternion.LookRotation(pos - cam.transform.position, cam.transform.up);
            if (dist > _hideDistance) show = false;
            float s = 0.0062f * Mathf.Clamp(dist / 10.5f, 0.58f, 1.65f);
            _root.localScale = Vector3.one * s;
        }

        if (_canvas.gameObject.activeSelf != show) _canvas.gameObject.SetActive(show);
        if (show) _bar.Tick(_value01, snap ? 1f : Time.deltaTime);
    }
}
