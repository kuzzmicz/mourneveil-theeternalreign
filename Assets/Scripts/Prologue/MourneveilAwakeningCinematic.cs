using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Mourneveil
{
    /// <summary>
    /// v1.7: first-person coffin awakening before the EXISTING five-vial sequence.
    /// Add to the SAME _Prologue object as MourneveilPrologue. The cinematic never
    /// changes game state, blood, vial inventory, memories, or scene transitions.
    /// Art can be overridden in Inspector. Default textures ship under Resources.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MourneveilAwakeningCinematic : MonoBehaviour
    {
        [Header("Art (optional overrides)")]
        [SerializeField] private Texture2D coffinInside;
        [SerializeField] private Texture2D chapelCeiling;
        [SerializeField] private Texture2D bloodTable;
        [SerializeField] private Texture2D vignette;

        [Header("Opening")]
        [SerializeField, Range(0.6f, 4f)] private float blackIntroSeconds = 1.8f;
        [SerializeField, Range(0.8f, 5f)] private float holdToOpenSeconds = 2.0f;
        [SerializeField, Range(0.5f, 5f)] private float ceilingLookSeconds = 2.6f;
        [SerializeField, Range(0.5f, 5f)] private float tableLookSeconds = 2.5f;
        [SerializeField, Range(0.1f, 2f)] private float crossFadeSeconds = 0.75f;

        [Header("Accessibility")]
        [Tooltip("Player can always click SKIP CINEMATIC; skipping does not skip the five blood vials.")]
        [SerializeField] private bool allowSkip = true;

        private GameObject runtimeCanvas;
        private CanvasGroup fullGroup;
        private RawImage coffinArt;
        private RawImage ceilingArt;
        private RawImage tableArt;
        private RawImage vignetteArt;
        private RectTransform coffinRect;
        private RectTransform ceilingRect;
        private RectTransform tableRect;
        private TMP_Text narration;
        private TMP_Text actionHint;
        private Image blackVeil;
        private Image progressFill;
        private GameObject holdPanel;
        private bool pointerHeld;
        private bool skipped;
        private bool playing;
        // The Input System/Legacy Input path is selected at compile time.

        private static readonly Color Ink = new Color(0.030f, 0.018f, 0.029f, 1f);
        private static readonly Color Pale = new Color(0.91f, 0.82f, 0.79f, 1f);
        private static readonly Color Muted = new Color(0.71f, 0.58f, 0.61f, 1f);
        private static readonly Color Red = new Color(0.43f, 0.13f, 0.22f, 0.98f);

        public IEnumerator Play(bool reduceMotion)
        {
            // Caller controls the actual prologue timeline. No second coroutine
            // is started here, so restarting the prologue stops the sequence too.
            ClearVisuals();
            skipped = false;
            pointerHeld = false;
            playing = true;
            Build();

            if (reduceMotion)
            {
                blackVeil.color = Color.black;
                narration.text = "Darkness. A wooden lid. The air is cold.";
                yield return new WaitForSecondsRealtime(0.7f);
                if (!skipped)
                {
                    blackVeil.color = new Color(0f, 0f, 0f, 0f);
                    coffinArt.color = new Color(1f, 1f, 1f, 0f);
                    ceilingArt.color = Color.white;
                    narration.text = "A funeral chapel. You are lying in an open coffin.";
                    yield return new WaitForSecondsRealtime(1.3f);
                }
                if (!skipped)
                {
                    tableArt.color = Color.white;
                    narration.text = "A table. Five bottles of blood. Someone left them for you.";
                    yield return new WaitForSecondsRealtime(1.5f);
                }
                ClearVisuals();
                yield break;
            }

            // I. In the coffin: the player wakes in darkness.
            narration.text = "Cold wood beneath your fingertips...";
            SetAlpha(blackVeil, 1f);
            SetAlpha(ceilingArt, 0f);
            SetAlpha(tableArt, 0f);
            SetAlpha(coffinArt, 1f);
            yield return FadeBlack(1f, 0f, blackIntroSeconds);
            if (skipped) { ClearVisuals(); yield break; }

            holdPanel.SetActive(true);
            narration.text = "Something is above you. Push it away.";
            actionHint.text = "HOLD E  /  HOLD MOUSE BUTTON";

            // II. Opening the lid, from Lucien's perspective.
            float opened = 0f;
            while (opened < 1f && !skipped)
            {
                float rate = Time.unscaledDeltaTime / holdToOpenSeconds;
                opened = Mathf.Clamp01(opened + (HoldingInput() ? rate : -rate * 0.27f));
                coffinRect.anchoredPosition = new Vector2(-270f * opened, 850f * opened);
                coffinRect.localRotation = Quaternion.Euler(0f, 0f, -19f * opened);
                coffinRect.localScale = Vector3.one * Mathf.Lerp(1f, 1.16f, opened);
                SetAlpha(ceilingArt, Mathf.SmoothStep(0f, 1f, opened));
                if (progressFill != null)
                    progressFill.rectTransform.anchorMax = new Vector2(opened, 1f);
                yield return null;
            }
            holdPanel.SetActive(false);
            if (skipped) { ClearVisuals(); yield break; }
            SetAlpha(coffinArt, 0f);
            SetAlpha(ceilingArt, 1f);

            // III. Lucien looks at the ceiling of the small mourning chapel.
            narration.text = "Stone arches. Candlelight. A funeral chapel...";
            float elapsed = 0f;
            while (elapsed < ceilingLookSeconds && !skipped)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / ceilingLookSeconds);
                ceilingRect.localScale = Vector3.one * Mathf.Lerp(1.10f, 1.0f, t);
                ceilingRect.anchoredPosition = new Vector2(Mathf.Lerp(-25f, 0f, t), Mathf.Lerp(-28f, 0f, t));
                yield return null;
            }
            if (skipped) { ClearVisuals(); yield break; }

            // IV. POV turns toward the table and the five blood vials.
            narration.text = "To your right... five bottles. Someone expected you to wake.";
            elapsed = 0f;
            while (elapsed < crossFadeSeconds && !skipped)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / crossFadeSeconds));
                SetAlpha(tableArt, t);
                SetAlpha(ceilingArt, 1f - t);
                tableRect.anchoredPosition = new Vector2(Mathf.Lerp(100f, 0f, t), 0f);
                yield return null;
            }
            if (skipped) { ClearVisuals(); yield break; }
            SetAlpha(tableArt, 1f);
            SetAlpha(ceilingArt, 0f);
            yield return WaitUnlessSkipped(tableLookSeconds);
            if (skipped) { ClearVisuals(); yield break; }

            // V. Crossfade to the real, existing five clickable vial buttons.
            narration.text = "Drink. Remember.";
            elapsed = 0f;
            while (elapsed < crossFadeSeconds && !skipped)
            {
                elapsed += Time.unscaledDeltaTime;
                fullGroup.alpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / crossFadeSeconds));
                yield return null;
            }
            ClearVisuals();
        }

        private IEnumerator WaitUnlessSkipped(float seconds)
        {
            float t = 0f;
            while (t < seconds && !skipped)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        private IEnumerator FadeBlack(float from, float to, float duration)
        {
            float t = 0f;
            while (t < duration && !skipped)
            {
                t += Time.unscaledDeltaTime;
                SetAlpha(blackVeil, Mathf.Lerp(from, to,
                    Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / Mathf.Max(0.01f, duration)))));
                yield return null;
            }
            SetAlpha(blackVeil, to);
        }

        // v1.7.2 - Native E support with either Unity keyboard backend.
        // Uses compile-time guards: no hard dependency on the Input System package
        // in projects still configured for legacy input only.
        private bool HoldingInput()
        {
            if (pointerHeld) return true;
#if ENABLE_INPUT_SYSTEM
            UnityEngine.InputSystem.Keyboard keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard != null && (keyboard.eKey.isPressed || keyboard.enterKey.isPressed))
                return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKey(KeyCode.E) || Input.GetKey(KeyCode.Return))
                return true;
#endif
            return false;
        }

        public void SetPointerHeld(bool value) { pointerHeld = value; }
        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) pointerHeld = false;
        }
        public void Skip() { if (allowSkip) skipped = true; }

        // Called by MourneveilPrologue.RestartPrologue (before StopAllCoroutines).
        public void ClearVisuals()
        {
            pointerHeld = false;
            playing = false;
            if (runtimeCanvas != null)
            {
                Destroy(runtimeCanvas);
                runtimeCanvas = null;
            }
            fullGroup = null;
            coffinRect = null;
            ceilingRect = null;
            tableRect = null;
            coffinArt = null;
            ceilingArt = null;
            tableArt = null;
            vignetteArt = null;
            narration = null;
            actionHint = null;
            blackVeil = null;
            progressFill = null;
            holdPanel = null;
        }

        private void OnDestroy() { ClearVisuals(); }

        private void Build()
        {
            runtimeCanvas = new GameObject("Awakening_Cinematic_Runtime", typeof(RectTransform),
                typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = runtimeCanvas.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 500;
            CanvasScaler scaler = runtimeCanvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            fullGroup = runtimeCanvas.AddComponent<CanvasGroup>();
            fullGroup.alpha = 1f;
            fullGroup.interactable = true;
            fullGroup.blocksRaycasts = true;

            Transform parent = runtimeCanvas.transform;
            Image backdrop = ImageRect(parent, "Ink", 0f, 0f, 1920f, 1080f, Ink);
            backdrop.raycastTarget = true;

            ceilingArt = ArtRect(parent, "POV_Chapel_Ceiling",
                chapelCeiling, "Mourneveil/Prologue/Chapel_Ceiling");
            ceilingRect = ceilingArt.rectTransform;
            tableArt = ArtRect(parent, "POV_Blood_Table",
                bloodTable, "Mourneveil/Prologue/Blood_Table");
            tableRect = tableArt.rectTransform;
            coffinArt = ArtRect(parent, "POV_Coffin_Lid",
                coffinInside, "Mourneveil/Prologue/Coffin_Inside");
            coffinRect = coffinArt.rectTransform;
            vignetteArt = ArtRect(parent, "Eye_Vignette",
                vignette, "Mourneveil/Prologue/Eye_Vignette");
            vignetteArt.raycastTarget = false;

            // Letterbox bars emphasise the first-person cinematic framing.
            ImageRect(parent, "Letterbox_Top", 0f, 524f, 1920f, 64f, Ink).raycastTarget = false;
            ImageRect(parent, "Letterbox_Bottom", 0f, -524f, 1920f, 64f, Ink).raycastTarget = false;
            Image narrativeShadow = ImageRect(parent, "Narration_Shadow", 0f, -360f,
                1350f, 160f, new Color(0.025f, 0.01f, 0.02f, 0.58f));
            narrativeShadow.raycastTarget = false;
            narration = Label(parent, "Lucien_POV_Narration", "", 35f, Pale,
                new Vector2(0f, -352f), new Vector2(1260f, 125f));
            narration.alignment = TextAlignmentOptions.Center;

            blackVeil = ImageRect(parent, "Opening_Darkness", 0f, 0f, 1920f, 1080f, Color.black);
            blackVeil.raycastTarget = false;
            // Narration should remain visible during black opening.
            narration.transform.SetAsLastSibling();

            holdPanel = new GameObject("Hold_To_Open", typeof(RectTransform));
            RectTransform hp = holdPanel.GetComponent<RectTransform>();
            hp.SetParent(parent, false);
            CenterRect(hp, 0f, -448f, 470f, 110f);
            Image hit = ImageRect(hp, "HoldButton_HitArea", 0f, 0f, 450f, 65f, Red);
            hit.raycastTarget = true;
            MourneveilCoffinHold hold = hit.gameObject.AddComponent<MourneveilCoffinHold>();
            hold.Initialize(this);
            actionHint = Label(hit.transform, "Instruction", "HOLD E  /  HOLD MOUSE BUTTON",
                22f, Pale, Vector2.zero, new Vector2(440f, 58f));
            actionHint.alignment = TextAlignmentOptions.Center;
            Image track = ImageRect(hp, "Progress_Track", 0f, -44f, 450f, 8f,
                new Color(0.13f, 0.06f, 0.09f, 1f));
            track.raycastTarget = false;
            Image fill = ImageRect(track.transform, "Progress_Fill", 0f, 0f, 450f, 8f,
                new Color(0.88f, 0.43f, 0.54f, 1f));
            fill.raycastTarget = false;
            RectTransform fr = fill.rectTransform;
            fr.anchorMin = new Vector2(0f, 0f);
            fr.anchorMax = new Vector2(0f, 1f);
            fr.pivot = new Vector2(0f, 0.5f);
            fr.offsetMin = Vector2.zero;
            fr.offsetMax = Vector2.zero;
            progressFill = fill;
            holdPanel.SetActive(false);

            if (allowSkip)
            {
                Image skipBg = ImageRect(parent, "Skip_Cinematic", 810f, 470f,
                    215f, 56f, new Color(0.18f, 0.08f, 0.12f, 0.92f));
                Button skipButton = skipBg.gameObject.AddComponent<Button>();
                skipButton.transition = Selectable.Transition.None;
                skipButton.onClick.AddListener(Skip);
                TMP_Text skipText = Label(skipBg.transform, "Text", "SKIP CINEMATIC",
                    19f, Muted, Vector2.zero, new Vector2(205f, 50f));
                skipText.alignment = TextAlignmentOptions.Center;
            }
        }

        private static RawImage ArtRect(Transform parent, string name, Texture2D overrideTexture, string resourcesPath)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(RawImage));
            RectTransform r = go.GetComponent<RectTransform>();
            r.SetParent(parent, false);
            CenterRect(r, 0f, 0f, 1920f, 1080f);
            RawImage image = go.GetComponent<RawImage>();
            image.texture = overrideTexture != null ? overrideTexture : Resources.Load<Texture2D>(resourcesPath);
            image.color = Color.white;
            image.raycastTarget = false;
            if (image.texture == null)
                Debug.LogWarning("[Awakening] Missing art at Resources/" + resourcesPath + ". Add the supplied PNG art.");
            return image;
        }

        private static Image ImageRect(Transform parent, string name,
            float x, float y, float w, float h, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            CenterRect(rect, x, y, w, h);
            Image img = go.GetComponent<Image>();
            img.color = color;
            return img;
        }

        private static TMP_Text Label(Transform parent, string name, string content, float size,
            Color color, Vector2 position, Vector2 dimensions)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            RectTransform r = go.GetComponent<RectTransform>();
            r.SetParent(parent, false);
            CenterRect(r, position.x, position.y, dimensions.x, dimensions.y);
            TextMeshProUGUI t = go.GetComponent<TextMeshProUGUI>();
            t.text = content;
            t.fontSize = size;
            t.color = color;
            t.raycastTarget = false;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Ellipsis;
            return t;
        }

        private static void CenterRect(RectTransform r, float x, float y, float w, float h)
        {
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
            r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = new Vector2(x, y);
            r.sizeDelta = new Vector2(w, h);
        }

        private static void SetAlpha(Graphic image, float a)
        {
            if (image == null) return;
            Color col = image.color;
            col.a = Mathf.Clamp01(a);
            image.color = col;
        }
    }

    /// <summary>
    /// Holding with a mouse button/touch, compatible with the EventSystem's UI input module.
    /// </summary>
    public sealed class MourneveilCoffinHold : MonoBehaviour,
        IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        private MourneveilAwakeningCinematic cinematic;
        public void Initialize(MourneveilAwakeningCinematic parent) { cinematic = parent; }
        public void OnPointerDown(PointerEventData e) { if (cinematic != null) cinematic.SetPointerHeld(true); }
        public void OnPointerUp(PointerEventData e) { if (cinematic != null) cinematic.SetPointerHeld(false); }
        public void OnPointerExit(PointerEventData e) { if (cinematic != null) cinematic.SetPointerHeld(false); }
    }
}
