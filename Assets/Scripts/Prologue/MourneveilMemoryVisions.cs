using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Mourneveil
{
    /// <summary>
    /// v1.7.3 - Presentation only. The existing MourneveilPrologue still owns
    /// vial consumption, memories, animation, dialogue and scene transitions.
    /// Add to the SAME _Prologue object and call PlayVision(1..5) after a vial.
    /// Does not write to saves or award Blood.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MourneveilMemoryVisions : MonoBehaviour
    {
        [Header("Fragments of the Past")]
        [SerializeField] private bool showVisions = true;
        [SerializeField, Range(1.5f, 6f)] private float durationSeconds = 2.8f;
        [SerializeField, Range(0.05f, 1.0f)] private float fadeInSeconds = 0.25f;
        [SerializeField, Range(0.05f, 1.0f)] private float fadeOutSeconds = 0.42f;
        [SerializeField, Range(1f, 1.16f)] private float finalZoom = 1.055f;

        [Tooltip("Optional art overrides, in vial order. Leave empty to load the five supplied Resources PNGs automatically.")]
        [SerializeField] private Texture2D[] customVisions = new Texture2D[0];

        private static readonly string[] ResourceNames =
        {
            "Mourneveil/Memories/Memory_01_Crest",
            "Mourneveil/Memories/Memory_02_Villagers",
            "Mourneveil/Memories/Memory_03_Fire",
            "Mourneveil/Memories/Memory_04_Rain",
            "Mourneveil/Memories/Memory_05_Gates"
        };

        // Deliberately ambiguous: the prologue must not reveal the conspirators.
        private static readonly string[] Captions =
        {
            "A crest... the shape of a name you cannot remember.",
            "Hands reaching out. Warm bread. Why does it feel familiar?",
            "Smoke. Fire. Someone is shouting beyond the flames.",
            "A voice you knew. A hand you almost managed to hold.",
            "A gate. A home that no longer welcomes you."
        };

        private GameObject overlayObject;
        private CanvasGroup overlayGroup;
        private RawImage artwork;
        private TMP_Text title;
        private TMP_Text caption;
        private RectTransform artworkRect;
        private Coroutine sequence;
        public bool IsPlaying => overlayObject != null && overlayObject.activeSelf && isActiveAndEnabled;

        public void PlayVision(int consumedCount, bool reduceMotion)
        {
            if (!showVisions || !isActiveAndEnabled || consumedCount < 1 || consumedCount > 5)
                return;

            EnsureOverlay();
            if (overlayObject == null || overlayGroup == null || artwork == null)
                return;
            if (sequence != null)
            {
                StopCoroutine(sequence);
                sequence = null;
            }

            int index = consumedCount - 1;
            Texture2D texture = null;
            if (customVisions != null && index < customVisions.Length)
                texture = customVisions[index];
            if (texture == null)
                texture = Resources.Load<Texture2D>(ResourceNames[index]);
            if (texture == null)
            {
                Debug.LogWarning("[Fragments of the Past] Missing image at Resources/" +
                    ResourceNames[index] + ". Ensure the five PNGs were copied to Assets/Resources.", this);
                return;
            }

            artwork.texture = texture;
            title.text = "MEMORY FRAGMENT  /  " + consumedCount.ToString("00") + " OF 05";
            caption.text = Captions[index];
            overlayObject.SetActive(true);
            overlayGroup.alpha = 0f;
            overlayGroup.blocksRaycasts = true;
            overlayGroup.interactable = false;
            artworkRect.localScale = Vector3.one;
            sequence = StartCoroutine(AnimateVision(reduceMotion));
        }

        public void ResetVisions()
        {
            if (sequence != null)
            {
                StopCoroutine(sequence);
                sequence = null;
            }
            if (overlayGroup != null)
                overlayGroup.alpha = 0f;
            if (overlayObject != null)
                overlayObject.SetActive(false);
        }

        private IEnumerator AnimateVision(bool reduceMotion)
        {
            float fadeIn = reduceMotion ? 0.12f : fadeInSeconds;
            float fadeOut = reduceMotion ? 0.12f : fadeOutSeconds;
            float hold = Mathf.Max(0.15f, durationSeconds - fadeIn - fadeOut);
            float total = fadeIn + hold + fadeOut;
            float elapsed = 0f;

            while (elapsed < total)
            {
                elapsed += Time.unscaledDeltaTime;
                if (elapsed < fadeIn)
                    overlayGroup.alpha = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, fadeIn));
                else if (elapsed < fadeIn + hold)
                    overlayGroup.alpha = 1f;
                else
                    overlayGroup.alpha = 1f - Mathf.Clamp01((elapsed - fadeIn - hold) /
                        Mathf.Max(0.01f, fadeOut));

                if (!reduceMotion)
                {
                    float progress = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, total));
                    float zoom = Mathf.Lerp(1f, finalZoom, progress);
                    artworkRect.localScale = new Vector3(zoom, zoom, 1f);
                }
                yield return null;
            }

            overlayGroup.alpha = 0f;
            overlayObject.SetActive(false);
            sequence = null;
        }

        private void EnsureOverlay()
        {
            if (overlayObject != null) return;

            overlayObject = new GameObject("Memory_Visions_Runtime", typeof(RectTransform),
                typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup), typeof(GraphicRaycaster));
            Canvas canvas = overlayObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 650;
            CanvasScaler scaler = overlayObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            overlayGroup = overlayObject.GetComponent<CanvasGroup>();
            overlayGroup.alpha = 0f;
            overlayGroup.blocksRaycasts = false;
            overlayGroup.interactable = false;

            Transform parent = overlayObject.transform;
            // A dark substrate keeps memory scenes legible on every aspect ratio.
            Image backdrop = CreateImage(parent, "Memory_Darkness",
                new Color(0.018f, 0.008f, 0.017f, 1f));
            Stretch(backdrop.rectTransform);
            backdrop.raycastTarget = true;

            GameObject artworkObject = new GameObject("Memory_Image", typeof(RectTransform), typeof(RawImage));
            artworkObject.transform.SetParent(parent, false);
            artwork = artworkObject.GetComponent<RawImage>();
            artwork.color = Color.white;
            artwork.raycastTarget = false;
            artworkRect = artwork.rectTransform;
            Stretch(artworkRect);

            // Simple letterboxing is intentionally consistent with the coffin cinematic.
            Image top = CreateImage(parent, "Letterbox_Top", new Color(0.045f, 0.014f, 0.031f, 0.94f));
            AnchorBar(top.rectTransform, true, 94f);
            Image bottom = CreateImage(parent, "Letterbox_Bottom", new Color(0.045f, 0.014f, 0.031f, 0.96f));
            AnchorBar(bottom.rectTransform, false, 172f);

            title = CreateText(parent, "Memory_Number", new Vector2(0f, 465f),
                new Vector2(1200f, 60f), 26f,
                new Color(0.92f, 0.70f, 0.78f, 1f));
            caption = CreateText(parent, "Memory_Phrase", new Vector2(0f, -442f),
                new Vector2(1450f, 90f), 32f,
                new Color(0.97f, 0.88f, 0.86f, 1f));

            overlayObject.SetActive(false);
        }

        private static Image CreateImage(Transform parent, string name, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Image img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static void AnchorBar(RectTransform rect, bool upper, float height)
        {
            float y = upper ? 1f : 0f;
            rect.anchorMin = new Vector2(0f, y);
            rect.anchorMax = new Vector2(1f, y);
            rect.pivot = new Vector2(0.5f, y);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(0f, height);
        }

        private static TMP_Text CreateText(Transform parent, string name,
            Vector2 position, Vector2 size, float fontSize, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            TMP_Text result = go.GetComponent<TextMeshProUGUI>();
            result.fontSize = fontSize;
            result.alignment = TextAlignmentOptions.Center;
            result.color = color;
            result.raycastTarget = false;
            result.enableAutoSizing = false;
            result.textWrappingMode = TextWrappingModes.Normal;
            return result;
        }

        [ContextMenu("DEV: Preview fragment 1 (Play Mode)")]
        private void PreviewFirst()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("[Fragments of the Past] Enter Play Mode before preview.", this);
                return;
            }
            PlayVision(1, false);
        }

        [ContextMenu("DEV: Preview fragment 5 (Play Mode)")]
        private void PreviewLast()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("[Fragments of the Past] Enter Play Mode before preview.", this);
                return;
            }
            PlayVision(5, false);
        }

        private void OnDisable() { ResetVisions(); }

        private void OnDestroy()
        {
            ResetVisions();
            if (overlayObject != null) Destroy(overlayObject);
            overlayObject = null;
        }
    }
}
