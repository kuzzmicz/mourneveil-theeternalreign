using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Mourneveil v1.6 - Eternal Slumber: presentation only.
// This component never adds Blood or writes a save. MourneveilParkGame remains
// the ONLY authority for offline production. Add ONCE to _ParkSystems.
[DisallowMultipleComponent]
public sealed class MourneveilEternalSlumber : MonoBehaviour
{
    [Header("Shared Game State")]
    [SerializeField] private MourneveilParkGame parkGame;

    [Header("Subtle return summary")]
    [SerializeField, Range(3f, 20f)] private float visibleSeconds = 9f;
    [SerializeField, Range(0.1f, 2f)] private float fadeSeconds = 0.35f;

    private static readonly Color Ink = new Color(0.085f, 0.034f, 0.055f, 0.95f);
    private static readonly Color Burgundy = new Color(0.45f, 0.13f, 0.24f, 1f);
    private static readonly Color Pale = new Color(0.96f, 0.86f, 0.86f, 1f);
    private static readonly Color Muted = new Color(0.80f, 0.67f, 0.69f, 1f);

    private GameObject canvasObject;
    private CanvasGroup toastGroup;
    private TMP_Text titleText;
    private TMP_Text summaryText;
    private TMP_Text durationText;
    private bool visible;
    private float hideAt;

    private void Awake()
    {
        if (parkGame == null) parkGame = GetComponent<MourneveilParkGame>();
        if (parkGame == null)
        {
            Debug.LogError("[Eternal Slumber] Add this component to _ParkSystems with MourneveilParkGame.");
            enabled = false;
        }
    }

    private IEnumerator Start()
    {
        if (parkGame == null) yield break;
        BuildToast();
        // Park and Castle build their canvases during Start; avoid fighting their setup.
        yield return null;
        if (parkGame.LastOfflineBloodGain >= 0.1f)
        {
            Show(parkGame.LastOfflineBloodGain, parkGame.LastOfflineAwaySeconds,
                parkGame.LastOfflineCreditedSeconds, false);
        }
    }

    private void Update()
    {
        if (toastGroup == null) return;
        if (visible && Time.unscaledTime >= hideAt) visible = false;
        float target = visible ? 1f : 0f;
        toastGroup.alpha = Mathf.MoveTowards(toastGroup.alpha, target,
            Time.unscaledDeltaTime / Mathf.Max(0.1f, fadeSeconds));
        toastGroup.blocksRaycasts = toastGroup.alpha > 0.05f;
        toastGroup.interactable = toastGroup.blocksRaycasts;
    }

    [ContextMenu("DEV: Preview Eternal Slumber toast (no Blood awarded)")]
    private void Preview()
    {
        if (!Application.isPlaying)
        {
            Debug.Log("[Eternal Slumber] Enter Play Mode to preview the UI.");
            return;
        }
        if (toastGroup == null) BuildToast();
        Show(246.5f, 3 * 3600d + 17 * 60d, 2 * 3600d, true);
    }

    private void Show(float blood, double awaySeconds, double creditedSeconds, bool preview)
    {
        if (toastGroup == null) return;
        titleText.text = preview ? "ETERNAL SLUMBER  /  PREVIEW" : "ETERNAL SLUMBER  /  WELCOME BACK";
        summaryText.text = "While you slumbered, your dynasty gathered " + blood.ToString("N1") + " Blood.";

        string line = "Away: " + FormatDuration(awaySeconds);
        if (awaySeconds > creditedSeconds + 1d)
            line += "  |  Produced for " + FormatDuration(creditedSeconds) + " (offline limit)";
        else
            line += "  |  Passive production continued";
        if (preview) line += "  |  No Blood added";
        durationText.text = line;

        visible = true;
        hideAt = Time.unscaledTime + visibleSeconds;
        toastGroup.alpha = 0f;
        toastGroup.blocksRaycasts = true;
    }

    private static string FormatDuration(double seconds)
    {
        int total = Mathf.Max(0, Mathf.FloorToInt((float)Math.Min(seconds, int.MaxValue - 1)));
        int hours = total / 3600;
        int minutes = (total % 3600) / 60;
        int secs = total % 60;
        if (hours > 0) return hours + "h " + minutes + "m";
        if (minutes > 0) return minutes + "m " + secs + "s";
        return secs + "s";
    }

    private static RectTransform MakeRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go.GetComponent<RectTransform>();
    }

    private static TMP_Text MakeText(Transform parent, string name, float fontSize, Color color,
        Vector2 min, Vector2 max)
    {
        RectTransform rect = MakeRect(name, parent);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = min;
        rect.offsetMax = max;
        TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.fontSize = fontSize;
        text.color = color;
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.raycastTarget = false;
        return text;
    }

    private void BuildToast()
    {
        if (canvasObject != null) return;
        canvasObject = new GameObject("EternalSlumber_RuntimeCanvas", typeof(RectTransform),
            typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 150;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        RectTransform toast = MakeRect("Eternal Slumber Toast", canvasObject.transform);
        toast.anchorMin = new Vector2(0.5f, 0f);
        toast.anchorMax = new Vector2(0.5f, 0f);
        toast.pivot = new Vector2(0.5f, 0f);
        toast.sizeDelta = new Vector2(640f, 116f);
        toast.anchoredPosition = new Vector2(0f, 27f);

        Image panel = toast.gameObject.AddComponent<Image>();
        panel.color = Ink;
        panel.raycastTarget = false; // Don't block movement/hunting outside the X button.
        toastGroup = toast.gameObject.AddComponent<CanvasGroup>();
        toastGroup.alpha = 0f;
        toastGroup.blocksRaycasts = false;

        RectTransform border = MakeRect("Burgundy Line", toast);
        border.anchorMin = new Vector2(0f, 1f);
        border.anchorMax = new Vector2(1f, 1f);
        border.pivot = new Vector2(0.5f, 1f);
        border.sizeDelta = new Vector2(0f, 3f);
        border.anchoredPosition = Vector2.zero;
        Image line = border.gameObject.AddComponent<Image>();
        line.color = Burgundy;
        line.raycastTarget = false;

        titleText = MakeText(toast, "Title", 21f, Pale,
            new Vector2(22f, 78f), new Vector2(-72f, -12f));
        summaryText = MakeText(toast, "Reward", 19f, Pale,
            new Vector2(22f, 42f), new Vector2(-22f, -38f));
        durationText = MakeText(toast, "Duration", 14f, Muted,
            new Vector2(22f, 10f), new Vector2(-22f, -77f));

        RectTransform close = MakeRect("Close Toast", toast);
        close.anchorMin = new Vector2(1f, 1f);
        close.anchorMax = new Vector2(1f, 1f);
        close.pivot = new Vector2(1f, 1f);
        close.sizeDelta = new Vector2(43f, 36f);
        close.anchoredPosition = new Vector2(-12f, -11f);
        Image buttonImage = close.gameObject.AddComponent<Image>();
        buttonImage.color = Burgundy;
        Button button = close.gameObject.AddComponent<Button>();
        button.targetGraphic = buttonImage;
        button.onClick.AddListener(() => visible = false);
        TMP_Text x = MakeText(close, "X", 21f, Pale, Vector2.zero, Vector2.zero);
        x.text = "X";
        x.alignment = TextAlignmentOptions.Center;
    }

    private void OnDestroy()
    {
        if (canvasObject != null) Destroy(canvasObject);
    }
}
