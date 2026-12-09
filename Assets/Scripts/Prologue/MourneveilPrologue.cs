using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Mourneveil
{
    [Serializable]
    public class BloodVialUI
    {
        [Tooltip("UI Button representing this vial (Image on the Button can show the full bottle).")]
        public Button button;

        // v1.7.1 - Vial sprite swap (full -> empty, without overlay)
        [Tooltip("Optional: the Image displaying the bottle. Assign if the art is on a child UI Image; otherwise auto-detects.")]
        public Image bottleImage;

        [Tooltip("Transparent empty-bottle Sprite, shown after this vial has been drunk. Leave null to keep old Empty Overlay behavior.")]
        public Sprite emptySprite;

        [NonSerialized] public Sprite fullSpriteAtStart;

        [Tooltip("Optional child object showing an empty/dimmed vial after drinking. Start inactive. Disable Raycast Target on its Image.")]
        public GameObject emptyOverlay;

        [Tooltip("Optional child RectTransform containing only the bottle art. If empty, animates the Button itself.")]
        public RectTransform visualTransform;

        [Tooltip("Optional CanvasGroup on the visualTransform (or on the button). Used for a gentle fade during drinking.")]
        public CanvasGroup canvasGroup;
    }

    public enum PrologueSpeaker { Lucien, Rowan }

    public enum DialogueEmotion { Neutral, Exhausted, Confused, Suspicious, Angry, Worried, Sad, Relieved, Scared }

    [Serializable]
    public class PrologueDialogueLine
    {
        public PrologueSpeaker speaker = PrologueSpeaker.Rowan;
        [TextArea(2, 5)] public string text;
        public DialogueEmotion emotion = DialogueEmotion.Neutral;
        public bool changeListenerEmotion;
        public DialogueEmotion listenerEmotion = DialogueEmotion.Neutral;
        [Min(0f)] public float pauseBefore;

        public PrologueDialogueLine() { }

        public PrologueDialogueLine(PrologueSpeaker who, string content, DialogueEmotion expression = DialogueEmotion.Neutral, DialogueEmotion? listener = null, float pause = 0f)
        {
            speaker = who;
            text = content;
            emotion = expression;
            changeListenerEmotion = listener.HasValue;
            listenerEmotion = listener.GetValueOrDefault();
            pauseBefore = pause;
        }
    }

    /// <summary>
    /// Prologue v0.5: dynamic narration, fading memories and vial hover;
    /// retains v0.4 animated vials, character portraits and v0.2
    /// intro fade, flashbacks, hunger, heartbeat, knocks and typewriter.
    /// Attach to _Prologue in Crypt_Intro (not to each vial).
    /// </summary>
    public sealed class MourneveilPrologue : MonoBehaviour
    {
        private enum ProloguePhase
        {
            Drinking,
            Hunger,
            Knocking,
            Dialogue,
            Finished
        }

        [Header("Intro UI - existing v0.2 references")]
        [SerializeField] private GameObject introPanel;
        [SerializeField] private TMP_Text storyText;
        [SerializeField] private TMP_Text memoryText;
        [SerializeField] private TMP_Text vialsText;
        [Tooltip("Old Drink button. Keep its reference for compatibility; it is hidden when Blood Vials are configured.")]
        [SerializeField] private Button drinkButton;
        [Tooltip("Legacy decorative icons. Leave empty when using interactive Blood Vials.")]
        [SerializeField] private GameObject[] vialIcons;

        [Header("v0.3 - Interactive Blood Vials")]
        [Tooltip("Create 5 UI Buttons in VialsPanel and assign them here, in the desired order. With vials configured, their count replaces Starting Vials.")]
        [SerializeField] private BloodVialUI[] bloodVials = new BloodVialUI[0];
        [Tooltip("If true, only the next vial can be clicked. If false, the player can drink the 5 vials in any order.")]
        [SerializeField] private bool requireSequentialVials = true;

        [Header("v0.4 - Vial Animation")]
        [SerializeField] private bool animateVials = true;
        [SerializeField, Range(0.10f, 1f)] private float vialAnimationSeconds = 0.32f;
        [SerializeField, Range(0f, 70f)] private float vialLiftPixels = 26f;
        [SerializeField, Range(0f, 50f)] private float vialTiltDegrees = 18f;
        [SerializeField, Range(0.55f, 1f)] private float vialShrinkScale = 0.84f;

        [Header("v0.5 - Living Narration")]
        [Tooltip("Replace StoryText after each consumed vial with the corresponding entry (index 0 = before drinking).")]
        [SerializeField] private bool useDynamicNarration = true;
        [SerializeField, TextArea(2, 4)] private string[] narrationByConsumedVials =
        {
            "The stone is cold. You open your eyes beside a coffin.\nThere are bottles filled with blood.",
            "The first taste burns. A little warmth returns to your limbs.",
            "Your senses sharpen. The silence feels strangely familiar.",
            "A name, a crest... and fire in the corridors.",
            "A distant voice calls to you. You almost recognize it.",
            "The last bottle is empty. The hunger is not."
        };
        [Tooltip("Hide the redundant Blood vials counter while using five interactive bottles.")]
        [SerializeField] private bool hideCounterWhenUsingInteractiveVials = true;
        [Tooltip("Optional: assign Canvas/VialsPanel if it is a sibling of IntroPanel, to hide bottles during Rowen's dialogue.")]
        [SerializeField] private GameObject interactiveVialsPanel;

        [Header("v0.5 - Memory Text Fade")]
        [SerializeField] private bool fadeMemoryText = true;
        [SerializeField, Min(0f)] private float memoryFadeInSeconds = 0.35f;
        [SerializeField, Min(0f)] private float memoryHoldSeconds = 2.4f;
        [SerializeField, Min(0f)] private float memoryFadeOutSeconds = 0.70f;

        [Header("v0.5 - Vial Hover (optional)")]
        [SerializeField] private bool enableVialHover = true;
        [SerializeField, Range(1f, 1.25f)] private float hoverScale = 1.12f;
        [SerializeField, Range(0f, 1f)] private float hoverTintStrength = 0.22f;
        [SerializeField] private Color hoverTintColor = new Color(1f, 0.70f, 0.78f, 1f);
        [SerializeField, Min(0f)] private float hoverTransitionSeconds = 0.12f;

        [Header("Atmosphere - existing v0.2 references")]
        [SerializeField] private Image hungerOverlay;
        [SerializeField] private AudioSource soundSource;
        [SerializeField] private AudioClip drinkingSound;
        [SerializeField] private AudioClip knockingSound;

        [Header("Friend dialogue - existing v0.2 references")]
        [SerializeField] private GameObject friendPanel;
        [SerializeField] private TMP_Text friendDialogueText;
        [SerializeField] private Button nextDialogueButton;

        [Header("v0.4 - Dialogue Portraits (optional)")]
        [SerializeField] private Image lucienPortrait;
        [SerializeField] private Image rowanPortrait;
        [SerializeField] private TMP_Text speakerNameText;
        [SerializeField, Range(0.1f, 1f)] private float inactivePortraitBrightness = 0.46f;
        [SerializeField, Range(0f, 1f)] private float portraitFadeSeconds = 0.22f;

        [Header("v1.7.5 - The Forgotten Friend")]
        [SerializeField] private bool useEmotionalPortraits = true;
        private DialoguePortraitLibrary emotionPortraits = new DialoguePortraitLibrary();
        private Sprite originalLucienPortrait;
        private Sprite originalRowenPortrait;
        private bool portraitsCaptured;

        [Tooltip("OFF preserves your existing v0.2/v0.3 Friend Dialogue text. ON uses the speaker-aware lines below.")]
        [SerializeField] private bool useCharacterDialogue = false;
        [SerializeField] private PrologueDialogueLine[] characterDialogue =
        {
            new PrologueDialogueLine(PrologueSpeaker.Rowan, "Lucien...? Thank the night. I was afraid you would never wake."),
            new PrologueDialogueLine(PrologueSpeaker.Lucien, "Who are you...?"),
            new PrologueDialogueLine(PrologueSpeaker.Rowan, "Rowen. I left those bottles for you. I knew you would be starving."),
            new PrologueDialogueLine(PrologueSpeaker.Lucien, "Mourneveil... I remember fire. My family..."),
            new PrologueDialogueLine(PrologueSpeaker.Rowan, "The hunters came. Your family... they're gone."),
            new PrologueDialogueLine(PrologueSpeaker.Lucien, "And you? Why did you come back for me?"),
            new PrologueDialogueLine(PrologueSpeaker.Rowan, "Because you're my friend. The last heir must survive."),
            new PrologueDialogueLine(PrologueSpeaker.Lucien, "I need more blood."),
            new PrologueDialogueLine(PrologueSpeaker.Rowan, "Then come. There's a park nearby. We must be careful.")
        };
        [Tooltip("Speaker for each original Friend Dialogue element (only used while Use Character Dialogue is OFF).")]
        [SerializeField] private PrologueSpeaker[] legacyDialogueSpeakers =
        {
            PrologueSpeaker.Rowan, PrologueSpeaker.Rowan, PrologueSpeaker.Rowan,
            PrologueSpeaker.Rowan, PrologueSpeaker.Rowan, PrologueSpeaker.Rowan
        };

        [Header("End of current prototype - existing v0.2 references")]
        [SerializeField] private GameObject endPanel;
        [SerializeField] private TMP_Text endText;

        [Header("Timing and content - existing v0.2 references")]
        [Tooltip("Used only if Blood Vials are not configured (old Drink button fallback).")]
        [SerializeField, Min(1)] private int startingVials = 5;
        [SerializeField, Min(0.5f)] private float hungerSeconds = 4f;
        [SerializeField, Min(0.2f)] private float pauseBetweenKnocks = 0.8f;

        [SerializeField, TextArea(2, 4)] private string[] memoryFragments =
        {
            "Cold stone... Where am I?",
            "A silver crest. A name I cannot quite recall...",
            "Fire in the halls. Steel striking steel.",
            "Someone was calling out to me. A voice I knew.",
            "Mourneveil... Why does that name hurt?"
        };

        [SerializeField, TextArea(2, 5)] private string[] friendDialogue =
        {
            "There you are. I was afraid you wouldn't wake.",
            "I left those bottles beside you. I knew you would be starving.",
            "You don't remember me, do you? We were friends, a long time ago.",
            "The hunters came for your family. The House of Mourneveil fell.",
            "You are its last heir. But the bloodline does not have to end here.",
            "The bottles were only enough to wake you. Come. We have to find more blood."
        };

        [Header("v0.2 - Optional visuals")]
        [SerializeField] private Image blackFadeOverlay;
        [SerializeField] private Image memoryFlashOverlay;
        [SerializeField] private RectTransform shakeTarget;
        [SerializeField, Min(0f)] private float introFadeSeconds = 1.8f;
        [SerializeField, Min(0f)] private float memoryFlashSeconds = 0.32f;
        [SerializeField, Range(0f, 20f)] private float knockShakePixels = 9f;
        [Tooltip("Disables flashing, shaking and animated dialogue typing.")]
        [SerializeField] private bool reduceMotion = false;

        [Header("v1.7.4 - Someone at the Door")]
        [SerializeField] private bool useDoorSuspenseV174 = true;
        [SerializeField, Min(0f)] private float doorSilenceSeconds = 1.6f;
        [SerializeField, Min(0f)] private float firstKnockPauseSeconds = 1.35f;
        [SerializeField, Min(0f)] private float doubleKnockGapSeconds = 0.18f;
        [SerializeField, Min(0f)] private float beforeVoiceSeconds = 1.0f;
        [SerializeField, Min(0f)] private float doorVoiceHoldSeconds = 1.5f;
        [SerializeField] private AudioClip doorVoiceClip;

        [Header("v0.2 - Optional dialogue typewriter")]
        [SerializeField] private bool typewriterEnabled = true;
        [SerializeField, Range(10f, 120f)] private float dialogueCharactersPerSecond = 42f;

        [Header("v0.2 - Optional heartbeat")]
        [SerializeField] private AudioSource heartbeatSource;
        [SerializeField] private AudioClip heartbeatSound;

        // v1.7 - first-person coffin cinematic and chapel dialogue.
        // Existing fields, inspector references, vignette and vial logic stay intact.
        [Header("v1.7 - The Awakening")]
        [SerializeField] private bool useAwakeningCinematicV17 = true;
        [SerializeField] private MourneveilAwakeningCinematic awakeningCinematic;
        [Tooltip("Overrides only spoken dialogue at runtime; original serialized dialogue remains untouched.")]
        [SerializeField] private bool useChapelDialogueV17 = true;
        [Header("v1.7.6 - Unspoken Truths")]
        [SerializeField] private bool useUnspokenTruths = true;
        [SerializeField] private bool enableDialogueHistory = true;
        [SerializeField, Min(0f)] private float punctuationPause = 0.18f;
        [SerializeField, Min(0f)] private float sentencePause = 0.32f;
        private Button historyButton;
        private TMP_Text historyLabel;
        private bool historyOpen;
        private GameObject historyOverlay;
        private ScrollRect historyScroll;
        private RectTransform historyContent;
        private bool historyNextWasInteractable;
        private static readonly PrologueDialogueLine[] UnspokenDialogue =
        {
            new PrologueDialogueLine(PrologueSpeaker.Rowan, "Lucien...? You're awake. I thought I'd lost you.", DialogueEmotion.Relieved, DialogueEmotion.Exhausted),
            new PrologueDialogueLine(PrologueSpeaker.Lucien, "You... know me?", DialogueEmotion.Confused, DialogueEmotion.Worried),
            new PrologueDialogueLine(PrologueSpeaker.Rowan, "Of course I do. Don't you remember?", DialogueEmotion.Worried, null, 0.45f),
            new PrologueDialogueLine(PrologueSpeaker.Lucien, "I remember fire. A crest... Nothing that makes sense.", DialogueEmotion.Exhausted, DialogueEmotion.Sad),
            new PrologueDialogueLine(PrologueSpeaker.Rowan, "I see... My name is Rowen. I'm your friend.", DialogueEmotion.Sad, null, 0.55f),
            new PrologueDialogueLine(PrologueSpeaker.Lucien, "Where are we?", DialogueEmotion.Confused),
            new PrologueDialogueLine(PrologueSpeaker.Rowan, "A mourning chapel, far from the old road. You're safe here.", DialogueEmotion.Neutral),
            new PrologueDialogueLine(PrologueSpeaker.Lucien, "The bottles. You left them?", DialogueEmotion.Suspicious),
            new PrologueDialogueLine(PrologueSpeaker.Rowan, "Yes. I knew you'd need blood when you woke.", DialogueEmotion.Worried),
            new PrologueDialogueLine(PrologueSpeaker.Lucien, "And my family? Where is our home?", DialogueEmotion.Confused, DialogueEmotion.Sad),
            new PrologueDialogueLine(PrologueSpeaker.Rowan, "The house fell. Your home was taken.", DialogueEmotion.Sad, null, 0.8f),
            new PrologueDialogueLine(PrologueSpeaker.Lucien, "Taken? By whom?", DialogueEmotion.Angry, DialogueEmotion.Worried),
            new PrologueDialogueLine(PrologueSpeaker.Rowan, "Hunters came in the night. We cannot return to the castle. Not yet.", DialogueEmotion.Worried),
            new PrologueDialogueLine(PrologueSpeaker.Lucien, "Why can't I remember any of it?", DialogueEmotion.Exhausted),
            new PrologueDialogueLine(PrologueSpeaker.Rowan, "I don't know. But you don't have to face this alone.", DialogueEmotion.Neutral, null, 0.35f),
            new PrologueDialogueLine(PrologueSpeaker.Lucien, "I'm still hungry.", DialogueEmotion.Exhausted, DialogueEmotion.Worried),
            new PrologueDialogueLine(PrologueSpeaker.Rowan, "Five bottles were enough to wake you, not sustain you. There’s a park beyond the chapel. Come. We must be careful.", DialogueEmotion.Worried),
            new PrologueDialogueLine(PrologueSpeaker.Lucien, "And if I lose control?", DialogueEmotion.Confused, DialogueEmotion.Worried),
            new PrologueDialogueLine(PrologueSpeaker.Rowan, "Then remember this: hunger is not a command. You still have a choice.", DialogueEmotion.Neutral, DialogueEmotion.Neutral, 0.4f)
        };
        private PrologueDialogueLine[] ActiveChapelDialogue => useUnspokenTruths ? UnspokenDialogue : ChapelDialogueV17;
        private static readonly PrologueDialogueLine[] ChapelDialogueV17 =
        {
            new PrologueDialogueLine(PrologueSpeaker.Rowan, "Lucien...? Thank the night. You are awake.", DialogueEmotion.Relieved),
            new PrologueDialogueLine(PrologueSpeaker.Lucien, "Where... am I?", DialogueEmotion.Confused),
            new PrologueDialogueLine(PrologueSpeaker.Rowan, "A mourning chapel. Hidden far from the old road.", DialogueEmotion.Neutral),
            new PrologueDialogueLine(PrologueSpeaker.Lucien, "The coffin... Those bottles... Who left them?", DialogueEmotion.Confused),
            new PrologueDialogueLine(PrologueSpeaker.Rowan, "I did. I knew you would need blood when you woke.", DialogueEmotion.Worried),
            new PrologueDialogueLine(PrologueSpeaker.Lucien, "And the castle? My family?", DialogueEmotion.Confused),
            new PrologueDialogueLine(PrologueSpeaker.Rowan, "The house fell. Your home was taken.", DialogueEmotion.Sad),
            new PrologueDialogueLine(PrologueSpeaker.Lucien, "By whom?", DialogueEmotion.Suspicious),
            new PrologueDialogueLine(PrologueSpeaker.Rowan, "Hunters came in the night. The castle is not safe for us to return to.", DialogueEmotion.Worried),
            new PrologueDialogueLine(PrologueSpeaker.Lucien, "And you... Who are you?", DialogueEmotion.Suspicious),
            new PrologueDialogueLine(PrologueSpeaker.Rowan, "Rowen. We were friends. We still are.", DialogueEmotion.Sad),
            new PrologueDialogueLine(PrologueSpeaker.Lucien, "Then why does everything feel so empty?", DialogueEmotion.Exhausted),
            new PrologueDialogueLine(PrologueSpeaker.Rowan, "Those five bottles were enough to wake you, not sustain you.", DialogueEmotion.Worried),
            new PrologueDialogueLine(PrologueSpeaker.Rowan, "There's a park beyond the chapel. Come. We must be careful.", DialogueEmotion.Neutral)
        };

        // v1.7.2 - The First Thirst: gradual clarity as Lucien drinks.
        [Header("v1.7.2 - The First Thirst")]
        [Tooltip("After each vial, gently restore the chapel background brightness (no shaders or postprocessing).")]
        [SerializeField] private bool enableFirstThirstRecovery = true;
        [Tooltip("Image component showing Crypt_Background. Usually found automatically by sprite name; drag it here if needed.")]
        [SerializeField] private Image recoveryBackground;
        [SerializeField, Range(0.4f, 1f)] private float initialBackgroundBrightness = 0.76f;
        [SerializeField, Range(0f, 2f)] private float recoveryFadeSeconds = 0.65f;
        private Color recoveryOriginalBackgroundColor = Color.white;
        private bool recoveryTintCaptured;
        private Coroutine recoveryTransition;

        // v1.7.3 - Fragments of the Past; visual-only flashbacks after blood vials.
        [Header("v1.7.3 - Fragments of the Past")]
        [SerializeField] private MourneveilMemoryVisions memoryVisions;

        private ProloguePhase phase;
        private int vialsRemaining;
        private int totalVials;
        private int dialogueIndex;
        private bool usingInteractiveVials;
        private bool[] consumedVials;
        private bool openingFadeInProgress;
        private bool typingDialogue;
        private bool vialAnimationInProgress;
        private bool memorySequenceInProgress;
        [Header("v1.8.1 - Prologue polish")]
        [SerializeField] private bool showLegacyMemoryTextAfterVision = false;
        [Tooltip("Optional dialogue box background Image. If empty, the dialogue text area itself is clickable.")]
        [SerializeField] private Graphic dialogueClickArea;
        private UnityEngine.EventSystems.EventTrigger dialogueClickTrigger;
        private UnityEngine.EventSystems.EventTrigger.Entry dialogueClickEntry;
        private readonly System.Collections.Generic.List<RectTransform> shakingRects = new System.Collections.Generic.List<RectTransform>();
        private readonly System.Collections.Generic.List<Vector2> shakingOrigins = new System.Collections.Generic.List<Vector2>();
        private Coroutine vialAnimation;
        private Coroutine portraitTransition;
        private RectTransform animatedVialTransform;
        private CanvasGroup animatedVialCanvasGroup;
        private Vector3 vialOriginalLocalPosition;
        private Vector3 vialOriginalLocalScale;
        private Quaternion vialOriginalLocalRotation;
        private float vialOriginalAlpha;
        private Color lucienPortraitBaseColor = Color.white;
        private Color rowanPortraitBaseColor = Color.white;

        private sealed class VialHoverVisual
        {
            public RectTransform rect;
            public Image image;
            public Vector3 baseScale;
            public Color baseColor;
            public bool hovered;
        }

        private VialHoverVisual[] hoverVisuals;
        private Coroutine memoryTextFade;
        private Color memoryTextBaseColor = Color.white;

        private UnityAction[] vialClickActions;
        private Coroutine sequence;
        private Coroutine dialogueTyping;
        private Coroutine memoryFlash;
        private Coroutine openingFade;
        private Vector2 shakeOriginalPosition;

        private void Start()
        {
            if (storyText == null || vialsText == null || friendPanel == null ||
                friendDialogueText == null || nextDialogueButton == null || endPanel == null)
            {
                Debug.LogError("[Mourneveil Prologue] Missing required text/panel references on _Prologue.", this);
                enabled = false;
                return;
            }

            usingInteractiveVials = bloodVials != null && bloodVials.Length > 0;
            totalVials = usingInteractiveVials ? bloodVials.Length : Mathf.Max(1, startingVials);

            if (usingInteractiveVials)
            {
                for (int i = 0; i < bloodVials.Length; i++)
                {
                    if (bloodVials[i] == null || bloodVials[i].button == null)
                    {
                        Debug.LogError($"[Mourneveil Prologue] Assign Button for Blood Vials Element {i}.", this);
                        enabled = false;
                        return;
                    }
                }

                consumedVials = new bool[totalVials];
                vialClickActions = new UnityAction[totalVials];

                // Cache the original full sprite BEFORE RestartPrologue() calls RefreshVials().
                for (int i = 0; i < totalVials; i++)
                {
                    BloodVialUI vial = bloodVials[i];
                    Image image = ResolveVialBottleImage(vial);
                    vial.fullSpriteAtStart = image != null ? image.sprite : null;
                    if (vial.emptySprite != null)
                    {
                        if (image == null)
                            Debug.LogWarning("[Mourneveil Prologue] No Image found for Blood Vials element " + i + ". Assign Bottle Image.", this);
                        // Disabled Buttons must not be dimmed when displaying the empty bottle.
                        vial.button.transition = Selectable.Transition.None;
                    }
                }

                for (int i = 0; i < totalVials; i++)
                {
                    int vialIndex = i; // Each listener captures its OWN index.
                    vialClickActions[i] = () => OnBloodVialClicked(vialIndex);
                    bloodVials[i].button.onClick.AddListener(vialClickActions[i]);
                }

                // Preserve serialized legacy Drink Button, but don't show a second way to drink.
                if (drinkButton != null)
                    drinkButton.gameObject.SetActive(false);

                if (startingVials != totalVials)
                    Debug.LogWarning("[Mourneveil Prologue] Starting Vials is ignored when interactive Blood Vials are configured. Using " + totalVials + ".", this);
            }
            else
            {
                if (drinkButton == null)
                {
                    Debug.LogError("[Mourneveil Prologue] Add Blood Vials or assign the old Drink Button.", this);
                    enabled = false;
                    return;
                }

                drinkButton.onClick.AddListener(DrinkFromVial);
            }

            nextDialogueButton.onClick.AddListener(NextDialogue);
            SetupDialogueClickArea();

            if (memoryText != null)
                memoryTextBaseColor = memoryText.color;

            SetupVialHover();

            if (shakeTarget != null)
                shakeOriginalPosition = shakeTarget.anchoredPosition;
            if (lucienPortrait != null) lucienPortraitBaseColor = lucienPortrait.color;
            if (rowanPortrait != null) rowanPortraitBaseColor = rowanPortrait.color;

            originalLucienPortrait = lucienPortrait != null ? lucienPortrait.sprite : null;
            originalRowenPortrait = rowanPortrait != null ? rowanPortrait.sprite : null;
            portraitsCaptured = true;
            InitializeFirstThirstRecovery();
            RestartPrologue();
        }

        private void OnDestroy()
        {
            RestoreShake();
            if (dialogueClickTrigger != null && dialogueClickEntry != null)
                dialogueClickTrigger.triggers.Remove(dialogueClickEntry);
            ClearExitOverlay();
            emotionPortraits.Dispose();
            if (drinkButton != null)
                drinkButton.onClick.RemoveListener(DrinkFromVial);

            if (nextDialogueButton != null)
                nextDialogueButton.onClick.RemoveListener(NextDialogue);

            if (vialClickActions != null && bloodVials != null)
            {
                for (int i = 0; i < vialClickActions.Length; i++)
                {
                    if (bloodVials[i] != null && bloodVials[i].button != null)
                        bloodVials[i].button.onClick.RemoveListener(vialClickActions[i]);
                }
            }

            RestoreVialVisual();
            ResetAllVialHoverVisuals();
            StopHeartbeat();
            if (recoveryTintCaptured && recoveryBackground != null)
                recoveryBackground.color = recoveryOriginalBackgroundColor;
        }

        // v0.5: Hover is attached at runtime, so no manual EventTrigger setup is required.
        private void SetupVialHover()
        {
            if (!usingInteractiveVials || !enableVialHover)
                return;

            hoverVisuals = new VialHoverVisual[totalVials];
            for (int i = 0; i < totalVials; i++)
            {
                BloodVialUI vial = bloodVials[i];
                RectTransform visual = vial.visualTransform != null
                    ? vial.visualTransform : vial.button.GetComponent<RectTransform>();
                Image visualImage = visual != null ? visual.GetComponent<Image>() : null;
                if (visualImage == null)
                    visualImage = vial.button.GetComponent<Image>();

                hoverVisuals[i] = new VialHoverVisual
                {
                    rect = visual,
                    image = visualImage,
                    baseScale = visual != null ? visual.localScale : Vector3.one,
                    baseColor = visualImage != null ? visualImage.color : Color.white,
                    hovered = false
                };

                // ColorTint would fight the manual vignette/tint on the same Image.
                vial.button.transition = Selectable.Transition.None;
                MourneveilVialHover callback = vial.button.GetComponent<MourneveilVialHover>();
                if (callback == null)
                    callback = vial.button.gameObject.AddComponent<MourneveilVialHover>();
                callback.Configure(i, OnVialPointerHover);
            }
        }

        private void OnVialPointerHover(int index, bool pointerInside)
        {
            if (hoverVisuals == null || index < 0 || index >= hoverVisuals.Length)
                return;

            bool canHighlight = pointerInside && !reduceMotion &&
                phase == ProloguePhase.Drinking && !openingFadeInProgress &&
                !vialAnimationInProgress && !memorySequenceInProgress && consumedVials != null &&
                !consumedVials[index] && bloodVials[index].button.interactable;
            hoverVisuals[index].hovered = canHighlight;
        }

        private void Update()
        {
            if (hoverVisuals == null || vialAnimationInProgress)
                return;

            float blend = reduceMotion || hoverTransitionSeconds <= 0f
                ? 1f
                : 1f - Mathf.Exp(-Time.deltaTime / Mathf.Max(0.01f, hoverTransitionSeconds));

            for (int i = 0; i < hoverVisuals.Length; i++)
            {
                VialHoverVisual visual = hoverVisuals[i];
                if (visual == null) continue;
                bool highlight = visual.hovered && !memorySequenceInProgress && phase == ProloguePhase.Drinking &&
                    consumedVials != null && !consumedVials[i];

                if (visual.rect != null)
                {
                    Vector3 target = visual.baseScale * (highlight ? hoverScale : 1f);
                    visual.rect.localScale = Vector3.Lerp(visual.rect.localScale, target, blend);
                }
                if (visual.image != null)
                {
                    Color targetColor = highlight
                        ? Color.Lerp(visual.baseColor,
                            new Color(hoverTintColor.r, hoverTintColor.g,
                                hoverTintColor.b, visual.baseColor.a), hoverTintStrength)
                        : visual.baseColor;
                    visual.image.color = Color.Lerp(visual.image.color, targetColor, blend);
                }
            }
        }

        private void ResetAllVialHoverVisuals()
        {
            if (hoverVisuals == null) return;
            foreach (VialHoverVisual visual in hoverVisuals)
            {
                if (visual == null) continue;
                visual.hovered = false;
                if (visual.rect != null) visual.rect.localScale = visual.baseScale;
                if (visual.image != null) visual.image.color = visual.baseColor;
            }
        }

        private void ResetVialHoverVisual(int index)
        {
            if (hoverVisuals == null || index < 0 || index >= hoverVisuals.Length)
                return;
            VialHoverVisual visual = hoverVisuals[index];
            if (visual == null) return;
            visual.hovered = false;
            if (visual.rect != null) visual.rect.localScale = visual.baseScale;
            if (visual.image != null) visual.image.color = visual.baseColor;
        }

        // For a UI Image background, restoring its original tint is cheap and
        // safe: no additional Canvas, raycast layer, shader or save-data field.
        // If automatic detection misses your chapel art, assign Recovery Background
        // on _Prologue in Inspector. Keep the UI/vials as separate Images.
        private void InitializeFirstThirstRecovery()
        {
            if (!enableFirstThirstRecovery) return;
            if (recoveryBackground == null)
            {
                Image[] images = FindObjectsByType<Image>(
                    FindObjectsInactive.Include, FindObjectsSortMode.None);
                foreach (Image candidate in images)
                {
                    if (candidate == null || candidate.gameObject.scene != gameObject.scene)
                        continue;
                    string art = candidate.sprite != null ? candidate.sprite.name : "";
                    if (art.IndexOf("Crypt_Background", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        art.IndexOf("Chapel_Background", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        recoveryBackground = candidate;
                        break;
                    }
                }
            }
            if (recoveryBackground == null)
                Debug.LogWarning("[First Thirst v1.7.2] Background not found automatically. Assign the chapel's background Image to Recovery Background on _Prologue; the rest of the prologue still works.", this);
            else
            {
                recoveryOriginalBackgroundColor = recoveryBackground.color;
                recoveryTintCaptured = true;
            }
        }

        private Color FirstThirstColor(float recoveredFraction)
        {
            float brightness = Mathf.Lerp(initialBackgroundBrightness, 1f,
                Mathf.Clamp01(recoveredFraction));
            Color original = recoveryOriginalBackgroundColor;
            return new Color(original.r * brightness,
                original.g * brightness, original.b * brightness, original.a);
        }

        private void SetInitialFirstThirstRecovery()
        {
            if (recoveryTintCaptured && enableFirstThirstRecovery && recoveryBackground != null)
                recoveryBackground.color = FirstThirstColor(0f);
        }

        private void ApplyFirstThirstRecovery(int consumedCount)
        {
            if (!enableFirstThirstRecovery || !recoveryTintCaptured || recoveryBackground == null)
                return;
            float fraction = (float)consumedCount / Mathf.Max(1, totalVials);
            if (recoveryTransition != null)
            {
                StopCoroutine(recoveryTransition);
                recoveryTransition = null;
            }
            if (reduceMotion || recoveryFadeSeconds <= 0f)
            {
                recoveryBackground.color = FirstThirstColor(fraction);
                return;
            }
            recoveryTransition = StartCoroutine(FadeFirstThirstRecovery(fraction));
        }

        private IEnumerator FadeFirstThirstRecovery(float fraction)
        {
            Color from = recoveryBackground.color;
            Color to = FirstThirstColor(fraction);
            float elapsed = 0f;
            while (elapsed < recoveryFadeSeconds && recoveryBackground != null)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.SmoothStep(0f, 1f,
                    Mathf.Clamp01(elapsed / Mathf.Max(0.01f, recoveryFadeSeconds)));
                recoveryBackground.color = Color.Lerp(from, to, t);
                yield return null;
            }
            if (recoveryBackground != null) recoveryBackground.color = to;
            recoveryTransition = null;
        }

        private void SetNarration(int consumedCount)
        {
            if (storyText == null) return;
            if (useAwakeningCinematicV17 && consumedCount == 0)
            {
                // The old opening line claimed Lucien wakes BESIDE a coffin.
                // In the new canon he wakes INSIDE it, in the mourning chapel.
                storyText.text = "The candlelight is faint. Five bottles wait on the table.\nSomeone left them for you.";
                return;
            }
            if (!useDynamicNarration ||
                narrationByConsumedVials == null || narrationByConsumedVials.Length == 0)
                return;
            int index = Mathf.Clamp(consumedCount, 0, narrationByConsumedVials.Length - 1);
            storyText.text = narrationByConsumedVials[index];
        }

        private void ShowMemory(string message)
        {
            if (memoryText == null)
                return;
            if (memoryTextFade != null)
            {
                StopCoroutine(memoryTextFade);
                memoryTextFade = null;
            }
            memoryText.text = message ?? string.Empty;
            if (!fadeMemoryText)
            {
                SetMemoryAlpha(1f);
                return;
            }
            memoryTextFade = StartCoroutine(ShowMemoryRoutine());
        }

        private IEnumerator ShowMemoryRoutine()
        {
            if (!reduceMotion && memoryFadeInSeconds > 0f)
            {
                SetMemoryAlpha(0f);
                float elapsed = 0f;
                while (elapsed < memoryFadeInSeconds)
                {
                    elapsed += Time.deltaTime;
                    SetMemoryAlpha(Mathf.Clamp01(elapsed / memoryFadeInSeconds));
                    yield return null;
                }
            }
            SetMemoryAlpha(1f);
            if (memoryHoldSeconds > 0f)
                yield return new WaitForSeconds(memoryHoldSeconds);
            if (!reduceMotion && memoryFadeOutSeconds > 0f)
            {
                float elapsed = 0f;
                while (elapsed < memoryFadeOutSeconds)
                {
                    elapsed += Time.deltaTime;
                    SetMemoryAlpha(1f - Mathf.Clamp01(elapsed / memoryFadeOutSeconds));
                    yield return null;
                }
            }
            SetMemoryAlpha(0f);
            memoryTextFade = null;
        }

        private void SetMemoryAlpha(float factor)
        {
            if (memoryText == null) return;
            Color color = memoryTextBaseColor;
            color.a = Mathf.Clamp01(factor) * Mathf.Max(0.01f, memoryTextBaseColor.a);
            memoryText.color = color;
        }

        /// <summary>Legacy fallback for the original single Drink button.</summary>
        public void DrinkFromVial()
        {
            if (usingInteractiveVials || phase != ProloguePhase.Drinking ||
                openingFadeInProgress || memorySequenceInProgress || vialAnimationInProgress || vialsRemaining <= 0)
                return;

            ConsumeOneVial(-1);
        }

        private void OnBloodVialClicked(int index)
        {
            if (!usingInteractiveVials || phase != ProloguePhase.Drinking ||
                openingFadeInProgress || memorySequenceInProgress || vialAnimationInProgress || vialsRemaining <= 0 ||
                index < 0 || index >= totalVials || consumedVials[index])
                return;

            if (requireSequentialVials && index != totalVials - vialsRemaining)
                return;
            if (vialAnimationInProgress)
                return;

            ResetVialHoverVisual(index);
            if (animateVials && !reduceMotion)
                vialAnimation = StartCoroutine(DrinkVialAnimation(index));
            else
                ConsumeOneVial(index);
        }

        private IEnumerator DrinkVialAnimation(int index)
        {
            vialAnimationInProgress = true;
            SetButtonsInteractable(false);

            BloodVialUI vial = bloodVials[index];
            animatedVialTransform = vial.visualTransform != null
                ? vial.visualTransform : vial.button.GetComponent<RectTransform>();
            animatedVialCanvasGroup = vial.canvasGroup;
            if (animatedVialCanvasGroup == null && animatedVialTransform != null)
                animatedVialCanvasGroup = animatedVialTransform.GetComponent<CanvasGroup>();

            if (animatedVialTransform != null)
            {
                vialOriginalLocalPosition = animatedVialTransform.localPosition;
                vialOriginalLocalScale = animatedVialTransform.localScale;
                vialOriginalLocalRotation = animatedVialTransform.localRotation;
            }
            vialOriginalAlpha = animatedVialCanvasGroup != null ? animatedVialCanvasGroup.alpha : 1f;

            float duration = Mathf.Max(0.05f, vialAnimationSeconds);
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float smooth = t * t * (3f - 2f * t);
                if (animatedVialTransform != null)
                {
                    animatedVialTransform.localPosition = vialOriginalLocalPosition + Vector3.up * (vialLiftPixels * smooth);
                    animatedVialTransform.localScale = Vector3.Lerp(vialOriginalLocalScale, vialOriginalLocalScale * vialShrinkScale, smooth);
                    animatedVialTransform.localRotation = vialOriginalLocalRotation * Quaternion.Euler(0f, 0f, -vialTiltDegrees * smooth);
                }
                if (animatedVialCanvasGroup != null)
                    animatedVialCanvasGroup.alpha = Mathf.Lerp(vialOriginalAlpha, 0.15f, smooth);
                yield return null;
            }

            // Restore original visuals so EmptyOverlay can mark the vial as consumed.
            RestoreVialVisual();
            ResetAllVialHoverVisuals();
            vialAnimationInProgress = false;
            vialAnimation = null;
            ConsumeOneVial(index); // Existing memories, audio, hunger and knocking.
        }

        private void RestoreVialVisual()
        {
            if (animatedVialTransform != null)
            {
                animatedVialTransform.localPosition = vialOriginalLocalPosition;
                animatedVialTransform.localScale = vialOriginalLocalScale;
                animatedVialTransform.localRotation = vialOriginalLocalRotation;
            }
            if (animatedVialCanvasGroup != null)
                animatedVialCanvasGroup.alpha = vialOriginalAlpha;
            animatedVialTransform = null;
            animatedVialCanvasGroup = null;
        }

        private void ConsumeOneVial(int clickedIndex)
        {
            if (phase != ProloguePhase.Drinking || memorySequenceInProgress || vialsRemaining <= 0)
                return;

            memorySequenceInProgress = true;
            SetButtonsInteractable(false);
            ResetAllVialHoverVisuals();
            if (memoryTextFade != null) StopCoroutine(memoryTextFade);
            memoryTextFade = null;
            SetMemoryAlpha(0f);
            if (usingInteractiveVials) consumedVials[clickedIndex] = true;
            vialsRemaining--;
            int consumedCount = totalVials - vialsRemaining;
            SetNarration(consumedCount);
            PlaySound(drinkingSound);
            RefreshVials();
            ApplyFirstThirstRecovery(consumedCount);
            sequence = StartCoroutine(WaitForMemoryThenContinue(consumedCount));
        }

        private IEnumerator WaitForMemoryThenContinue(int consumedCount)
        {
            if (memoryVisions == null) memoryVisions = GetComponent<MourneveilMemoryVisions>();
            if (memoryVisions != null && memoryVisions.isActiveAndEnabled)
                memoryVisions.PlayVision(consumedCount, reduceMotion);
            bool visionPlayed = memoryVisions != null && memoryVisions.IsPlaying;
            if (memoryFlash != null) StopCoroutine(memoryFlash);
            memoryFlash = null;
            SetImageAlpha(memoryFlashOverlay, 0f);
            if (!visionPlayed && !reduceMotion && memoryFlashOverlay != null)
                memoryFlash = StartCoroutine(FlashMemory());
            // Wait for the actual overlay, including its fade-out, not a hardcoded time.
            yield return null;
            while (memoryVisions != null && memoryVisions.IsPlaying) yield return null;
            if ((!visionPlayed || showLegacyMemoryTextAfterVision) && memoryFragments != null && memoryFragments.Length > 0)
            {
                ShowMemory(memoryFragments[Mathf.Min(consumedCount - 1, memoryFragments.Length - 1)]);
                if (visionPlayed && fadeMemoryText)
                    while (memoryTextFade != null) yield return null;
            }
            memorySequenceInProgress = false;
            if (vialsRemaining <= 0)
            {
                SetButtonsInteractable(false);
                yield return HungerAndKnocking();
            }
            else SetButtonsInteractable(true);
            sequence = null;
        }

        private void SetButtonsInteractable(bool allowDrinking)
        {
            bool canDrink = allowDrinking && phase == ProloguePhase.Drinking &&
                            !openingFadeInProgress && !vialAnimationInProgress && !memorySequenceInProgress && vialsRemaining > 0;

            if (!usingInteractiveVials)
            {
                if (drinkButton != null)
                    drinkButton.interactable = canDrink;
                return;
            }

            int nextIndex = totalVials - vialsRemaining;
            for (int i = 0; i < totalVials; i++)
            {
                if (bloodVials[i] != null && bloodVials[i].button != null)
                    bloodVials[i].button.interactable = canDrink && !consumedVials[i] &&
                        (!requireSequentialVials || i == nextIndex);
            }
        }

        // Finds the precise UI Image of the bottle, not necessarily the Button background.
        private Image ResolveVialBottleImage(BloodVialUI vial)
        {
            if (vial == null) return null;
            if (vial.bottleImage != null) return vial.bottleImage;
            if (vial.visualTransform != null)
            {
                Image childImage = vial.visualTransform.GetComponent<Image>();
                if (childImage != null) return childImage;
            }
            if (vial.button == null) return null;
            Image buttonImage = vial.button.targetGraphic as Image;
            return buttonImage != null ? buttonImage : vial.button.GetComponent<Image>();
        }

        private void RefreshVials()
        {
            if (vialsText != null)
            {
                vialsText.text = "Blood vials: " + vialsRemaining + " / " + totalVials;
                bool counterVisible = !usingInteractiveVials || !hideCounterWhenUsingInteractiveVials;
                if (vialsText.gameObject.activeSelf != counterVisible)
                    vialsText.gameObject.SetActive(counterVisible);
            }

            if (usingInteractiveVials)
            {
                for (int i = 0; i < totalVials; i++)
                {
                    BloodVialUI vial = bloodVials[i];
                    if (vial == null) continue;

                    if (vial.emptySprite != null)
                    {
                        Image image = ResolveVialBottleImage(vial);
                        if (image != null)
                        {
                            image.sprite = consumedVials[i] ? vial.emptySprite : vial.fullSpriteAtStart;
                            image.preserveAspect = true;
                        }

                        // Never stack the old overlay above the new sprite.
                        if (vial.emptyOverlay != null) vial.emptyOverlay.SetActive(false);
                    }
                    else if (vial.emptyOverlay != null)
                    {
                        // Backward compatible: unconfigured vials keep the old behavior.
                        vial.emptyOverlay.SetActive(consumedVials[i]);
                    }
                }
            }
            else if (vialIcons != null)
            {
                // Legacy decorative icon logic retained for existing v0.2 scenes.
                for (int i = 0; i < vialIcons.Length; i++)
                {
                    if (vialIcons[i] != null)
                        vialIcons[i].SetActive(i < vialsRemaining);
                }
            }

            SetButtonsInteractable(true);
        }

        private IEnumerator OpeningFade()
        {
            openingFadeInProgress = true;
            SetButtonsInteractable(false);

            // Cinematic is strictly BEFORE the existing five-vial sequence.
            // No changes to memory fragments, game state, dialogue panels,
            // hunger, knocks, or park transition. Missing component = old fade.
            if (useAwakeningCinematicV17)
            {
                if (awakeningCinematic == null)
                    awakeningCinematic = GetComponent<MourneveilAwakeningCinematic>();
                if (awakeningCinematic != null && awakeningCinematic.isActiveAndEnabled)
                {
                    SetImageAlpha(blackFadeOverlay, 0f);
                    yield return StartCoroutine(awakeningCinematic.Play(reduceMotion));
                    if (phase != ProloguePhase.Drinking) yield break;
                    openingFadeInProgress = false;
                    SetButtonsInteractable(true);
                    ShowMemory("Who am I...?");
                    openingFade = null;
                    yield break;
                }
                Debug.LogWarning("[Prologue v1.7] Missing MourneveilAwakeningCinematic on _Prologue. Using old intro fade.", this);
            }

            if (blackFadeOverlay == null || reduceMotion || introFadeSeconds <= 0f)
            {
                SetImageAlpha(blackFadeOverlay, 0f);
                openingFadeInProgress = false;
                SetButtonsInteractable(true);
                ShowMemory("Who am I...?");
                openingFade = null;
                yield break;
            }

            SetImageAlpha(blackFadeOverlay, 1f);
            float elapsed = 0f;
            while (elapsed < introFadeSeconds)
            {
                elapsed += Time.deltaTime;
                SetImageAlpha(blackFadeOverlay, 1f - Mathf.Clamp01(elapsed / introFadeSeconds));
                yield return null;
            }

            SetImageAlpha(blackFadeOverlay, 0f);
            openingFadeInProgress = false;
            SetButtonsInteractable(true);
            ShowMemory("Who am I...?");
            openingFade = null;
        }

        private IEnumerator FlashMemory()
        {
            float duration = Mathf.Max(0.01f, memoryFlashSeconds);
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                SetImageAlpha(memoryFlashOverlay, (1f - t) * 0.25f);
                yield return null;
            }

            SetImageAlpha(memoryFlashOverlay, 0f);
            memoryFlash = null;
        }

        private IEnumerator HungerAndKnocking()
        {
            phase = ProloguePhase.Hunger;
            if (useDynamicNarration)
                SetNarration(totalVials);
            else
                storyText.text = "The last bottle is empty. The hunger is not.";
            StartHeartbeat();

            float elapsed = 0f;
            float duration = Mathf.Max(0.5f, hungerSeconds);
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float progress = Mathf.Clamp01(elapsed / duration);
                float pulse = (Mathf.Sin(elapsed * Mathf.Lerp(5f, 11f, progress)) + 1f) * 0.5f;
                float alpha = reduceMotion ? 0.07f : Mathf.Lerp(0.05f, 0.12f + 0.26f * progress, pulse);
                SetImageAlpha(hungerOverlay, alpha);

                if (heartbeatSource != null && heartbeatSource.isPlaying)
                {
                    heartbeatSource.volume = Mathf.Lerp(0.18f, 0.58f, progress);
                    heartbeatSource.pitch = Mathf.Lerp(0.90f, 1.20f, progress);
                }
                yield return null;
            }

            StopHeartbeat();
            phase = ProloguePhase.Knocking;
            if (useDoorSuspenseV174)
            {
                yield return DoorSuspenseV174();
                BeginFriendDialogue();
                sequence = null;
                yield break;
            }

            storyText.text = "...Someone is at the door.";
            yield return new WaitForSeconds(0.5f);

            for (int i = 0; i < 3; i++)
            {
                storyText.text = i == 0 ? "BANG!" : i == 1 ? "BANG! BANG!" : "THE DOOR SHUDDERS.";
                PlaySound(knockingSound);
                SetImageAlpha(hungerOverlay, reduceMotion ? 0.07f : 0.35f);

                if (!reduceMotion && shakeTarget != null)
                    yield return StartCoroutine(ShakeScreen(0.21f));
                else
                    yield return new WaitForSeconds(0.21f);

                SetImageAlpha(hungerOverlay, 0.025f);
                yield return new WaitForSeconds(Mathf.Max(0.2f, pauseBetweenKnocks));
            }

            SetImageAlpha(hungerOverlay, 0f);
            BeginFriendDialogue();
            sequence = null;
        }

        // v1.7.4: keep the original hunger, memory and dialogue systems intact.
        private IEnumerator DoorSuspenseV174()
        {
            SetImageAlpha(hungerOverlay, 0f);
            storyText.text = "Something moves beyond the door.";
            yield return new WaitForSeconds(doorSilenceSeconds);

            storyText.text = "...";
            yield return DoorImpactV174(0.48f, 0.12f, 0.16f);
            yield return new WaitForSeconds(firstKnockPauseSeconds);

            storyText.text = "Two more knocks break the silence.";
            yield return DoorImpactV174(0.70f, 0.18f, 0.12f);
            yield return new WaitForSeconds(doubleKnockGapSeconds);
            yield return DoorImpactV174(0.85f, 0.24f, 0.20f);
            yield return new WaitForSeconds(beforeVoiceSeconds);

            storyText.text = "\"Lucien...?\"";
            if (soundSource != null && doorVoiceClip != null)
                soundSource.PlayOneShot(doorVoiceClip, 0.7f);
            yield return new WaitForSeconds(doorVoiceHoldSeconds);
            storyText.text = "\"It's me.\"";
            yield return new WaitForSeconds(doorVoiceHoldSeconds);
            SetImageAlpha(hungerOverlay, 0f);
        }

        private IEnumerator DoorImpactV174(float volume, float alpha, float duration)
        {
            if (soundSource != null && knockingSound != null)
                soundSource.PlayOneShot(knockingSound, volume);

            if (!reduceMotion)
            {
                SetImageAlpha(hungerOverlay, alpha);
                if (shakeTarget != null)
                    yield return ShakeScreen(duration);
                else
                    yield return new WaitForSeconds(duration);
            }
            else
            {
                yield return new WaitForSeconds(duration);
            }
            SetImageAlpha(hungerOverlay, 0f);
        }

        private void AddShakeRect(RectTransform rect)
        {
            if (rect == null) return;
            for (int i = shakingRects.Count - 1; i >= 0; i--)
            {
                RectTransform existing = shakingRects[i];
                if (rect == existing || rect.IsChildOf(existing)) return;
                if (existing.IsChildOf(rect))
                {
                    shakingRects.RemoveAt(i);
                    shakingOrigins.RemoveAt(i);
                }
            }
            shakingRects.Add(rect);
            shakingOrigins.Add(rect.anchoredPosition);
        }

        private void RestoreShake()
        {
            for (int i = 0; i < shakingRects.Count; i++)
                if (shakingRects[i] != null) shakingRects[i].anchoredPosition = shakingOrigins[i];
            shakingRects.Clear();
            shakingOrigins.Clear();
        }

        private IEnumerator ShakeScreen(float duration)
        {
            if (shakeTarget == null) yield break;
            RestoreShake();
            AddShakeRect(shakeTarget);
            if (interactiveVialsPanel != null)
                AddShakeRect(interactiveVialsPanel.transform as RectTransform);
            if (bloodVials != null)
                foreach (BloodVialUI vial in bloodVials)
                    if (vial != null && vial.button != null) AddShakeRect(vial.button.transform as RectTransform);
            if (vialIcons != null)
                foreach (GameObject icon in vialIcons)
                    if (icon != null) AddShakeRect(icon.transform as RectTransform);
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float strength = knockShakePixels * (1f - Mathf.Clamp01(elapsed / duration));
                Vector2 offset = new Vector2(UnityEngine.Random.Range(-strength, strength), UnityEngine.Random.Range(-strength, strength));
                Vector3 worldOffset = shakeTarget.parent != null ? shakeTarget.parent.TransformVector(offset) : (Vector3)offset;
                for (int i = 0; i < shakingRects.Count; i++)
                {
                    RectTransform rect = shakingRects[i];
                    if (rect == null) continue;
                    Vector3 localOffset = rect.parent != null ? rect.parent.InverseTransformVector(worldOffset) : worldOffset;
                    rect.anchoredPosition = shakingOrigins[i] + (Vector2)localOffset;
                }
                yield return null;
            }
            RestoreShake();
        }

        private void SetupDialogueClickArea()
        {
            Graphic graphic = dialogueClickArea != null ? dialogueClickArea : friendDialogueText;
            if (graphic == null || graphic.gameObject == nextDialogueButton.gameObject || graphic.transform.IsChildOf(nextDialogueButton.transform)) return;
            graphic.raycastTarget = true;
            dialogueClickTrigger = graphic.GetComponent<UnityEngine.EventSystems.EventTrigger>();
            if (dialogueClickTrigger == null)
                dialogueClickTrigger = graphic.gameObject.AddComponent<UnityEngine.EventSystems.EventTrigger>();
            dialogueClickEntry = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerClick };
            dialogueClickEntry.callback.AddListener(data =>
            {
                var pointer = data as UnityEngine.EventSystems.PointerEventData;
                if (pointer != null && pointer.button == UnityEngine.EventSystems.PointerEventData.InputButton.Left && nextDialogueButton.interactable)
                    NextDialogue();
            });
            dialogueClickTrigger.triggers.Add(dialogueClickEntry);
        }

        private void BeginFriendDialogue()
        {
            phase = ProloguePhase.Dialogue;
            dialogueIndex = 0;
            ResetEmotionalPortraits();
            if (introPanel != null) introPanel.SetActive(false);
            if (interactiveVialsPanel != null) interactiveVialsPanel.SetActive(false);
            friendPanel.SetActive(true);
            CloseHistory();
            EnsureHistoryButton();
            nextDialogueButton.interactable = true;
            ShowDialogueLine();
        }

        private int DialogueCount()
        {
            if (useChapelDialogueV17) return ActiveChapelDialogue.Length;
            if (useCharacterDialogue && characterDialogue != null && characterDialogue.Length > 0)
                return characterDialogue.Length;
            return friendDialogue != null ? friendDialogue.Length : 0;
        }

        private string DialogueTextAt(int index)
        {
            if (useChapelDialogueV17) return ActiveChapelDialogue[index].text;
            if (useCharacterDialogue && characterDialogue != null && characterDialogue.Length > 0)
                return characterDialogue[index] != null ? characterDialogue[index].text : "";
            return friendDialogue[index];
        }

        private PrologueSpeaker SpeakerAt(int index)
        {
            if (useChapelDialogueV17) return ActiveChapelDialogue[index].speaker;
            if (useCharacterDialogue && characterDialogue != null && characterDialogue.Length > 0)
                return characterDialogue[index] != null ? characterDialogue[index].speaker : PrologueSpeaker.Rowan;
            if (legacyDialogueSpeakers != null && index < legacyDialogueSpeakers.Length)
                return legacyDialogueSpeakers[index];
            return PrologueSpeaker.Rowan;
        }

        private DialogueEmotion EmotionAt(int index)
        {
            if (useChapelDialogueV17) return ActiveChapelDialogue[index].emotion;
            if (useCharacterDialogue && characterDialogue != null && characterDialogue.Length > 0)
                return characterDialogue[index] != null ? characterDialogue[index].emotion : DialogueEmotion.Neutral;
            return DialogueEmotion.Neutral;
        }

        private void ApplyEmotion(PrologueSpeaker speaker, DialogueEmotion emotion)
        {
            if (!useEmotionalPortraits) return;
            bool lucien = speaker == PrologueSpeaker.Lucien;
            Image portrait = lucien ? lucienPortrait : rowanPortrait;
            if (portrait == null) return;
            Sprite art = emotionPortraits.Get(lucien ? "Lucien" : "Rowen", emotion);
            if (art == null) art = lucien ? originalLucienPortrait : originalRowenPortrait;
            if (art != null) portrait.sprite = art;
            portrait.preserveAspect = true;
        }

        private void ResetEmotionalPortraits()
        {
            if (!portraitsCaptured) return;
            if (lucienPortrait != null) lucienPortrait.sprite = originalLucienPortrait;
            if (rowanPortrait != null) rowanPortrait.sprite = originalRowenPortrait;
            ApplyEmotion(PrologueSpeaker.Lucien, DialogueEmotion.Neutral);
            ApplyEmotion(PrologueSpeaker.Rowan, DialogueEmotion.Neutral);
        }

        private void UpdateSpeakerVisuals(PrologueSpeaker speaker)
        {
            if (speakerNameText != null)
                speakerNameText.text = speaker == PrologueSpeaker.Lucien ? "Lucien" : "Rowen";

            Color lucienTarget = PortraitTint(lucienPortraitBaseColor, speaker == PrologueSpeaker.Lucien);
            Color rowanTarget = PortraitTint(rowanPortraitBaseColor, speaker == PrologueSpeaker.Rowan);
            if (portraitTransition != null)
                StopCoroutine(portraitTransition);
            portraitTransition = null;

            if (reduceMotion || portraitFadeSeconds <= 0f)
            {
                if (lucienPortrait != null) lucienPortrait.color = lucienTarget;
                if (rowanPortrait != null) rowanPortrait.color = rowanTarget;
            }
            else
                portraitTransition = StartCoroutine(FadePortraits(lucienTarget, rowanTarget));
        }

        private Color PortraitTint(Color baseColor, bool active)
        {
            if (active) return baseColor;
            return new Color(baseColor.r * inactivePortraitBrightness,
                baseColor.g * inactivePortraitBrightness,
                baseColor.b * inactivePortraitBrightness, baseColor.a);
        }

        private IEnumerator FadePortraits(Color lucienTarget, Color rowanTarget)
        {
            Color lucienStart = lucienPortrait != null ? lucienPortrait.color : Color.white;
            Color rowanStart = rowanPortrait != null ? rowanPortrait.color : Color.white;
            float elapsed = 0f;
            while (elapsed < portraitFadeSeconds)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / portraitFadeSeconds);
                if (lucienPortrait != null) lucienPortrait.color = Color.Lerp(lucienStart, lucienTarget, t);
                if (rowanPortrait != null) rowanPortrait.color = Color.Lerp(rowanStart, rowanTarget, t);
                yield return null;
            }
            if (lucienPortrait != null) lucienPortrait.color = lucienTarget;
            if (rowanPortrait != null) rowanPortrait.color = rowanTarget;
            portraitTransition = null;
        }

        public void NextDialogue()
        {
            if (phase != ProloguePhase.Dialogue)
                return;

            if (historyOpen) return;
            if (typingDialogue)
            {
                if (dialogueTyping != null)
                    StopCoroutine(dialogueTyping);
                dialogueTyping = null;
                typingDialogue = false;
                friendDialogueText.maxVisibleCharacters = int.MaxValue;
                return;
            }

            dialogueIndex++;
            if (dialogueIndex >= DialogueCount())
            {
                FinishPrologue();
                return;
            }

            ShowDialogueLine();
        }

        private void ShowDialogueLine()
        {
            if (dialogueTyping != null)
            {
                StopCoroutine(dialogueTyping);
                dialogueTyping = null;
            }
            typingDialogue = false;

            if (DialogueCount() == 0)
            {
                friendDialogueText.text = "We must leave. The night is waiting.";
                ApplyEmotion(PrologueSpeaker.Rowan, DialogueEmotion.Neutral);
                UpdateSpeakerVisuals(PrologueSpeaker.Rowan);
            }
            else
            {
                int line = Mathf.Clamp(dialogueIndex, 0, DialogueCount() - 1);
                friendDialogueText.text = DialogueTextAt(line);
                ApplyEmotion(SpeakerAt(line), EmotionAt(line));
                PrologueDialogueLine data = LineDataAt(line);
                if (data != null && data.changeListenerEmotion)
                    ApplyEmotion(SpeakerAt(line) == PrologueSpeaker.Lucien ? PrologueSpeaker.Rowan : PrologueSpeaker.Lucien, data.listenerEmotion);
                UpdateSpeakerVisuals(SpeakerAt(line));
            }

            friendDialogueText.maxVisibleCharacters = int.MaxValue;
            if (typewriterEnabled && !reduceMotion)
                dialogueTyping = StartCoroutine(RevealDialogue());
        }

        private PrologueDialogueLine LineDataAt(int index)
        {
            if (index < 0 || index >= DialogueCount()) return null;
            if (useChapelDialogueV17) return ActiveChapelDialogue[index];
            if (useCharacterDialogue && characterDialogue != null && characterDialogue.Length > 0) return characterDialogue[index];
            return null;
        }

        private IEnumerator RevealDialogue()
        {
            typingDialogue = true;
            friendDialogueText.maxVisibleCharacters = 0;
            friendDialogueText.ForceMeshUpdate();
            int characterCount = friendDialogueText.textInfo.characterCount;
            PrologueDialogueLine data = LineDataAt(dialogueIndex);
            float delay = useUnspokenTruths && data != null ? Mathf.Max(0f, data.pauseBefore) : 0f;
            float interval = 1f / Mathf.Max(10f, dialogueCharactersPerSecond);
            int revealed = 0;
            // Yield once so the coroutine handle is assigned even for empty lines.
            yield return null;
            while (revealed < characterCount)
            {
                if (historyOpen) { yield return null; continue; }
                delay -= Time.unscaledDeltaTime;
                while (delay <= 0f && revealed < characterCount)
                {
                    char c = friendDialogueText.textInfo.characterInfo[revealed].character;
                    revealed++;
                    friendDialogueText.maxVisibleCharacters = revealed;
                    delay += interval;
                    if (useUnspokenTruths)
                    {
                        bool repeated = revealed < characterCount && friendDialogueText.textInfo.characterInfo[revealed].character == c;
                        if (c == ',' || c == ';' || c == ':') delay += punctuationPause;
                        else if ((c == '.' || c == '?' || c == '!' || c == '…') && !repeated) delay += sentencePause;
                    }
                }
                yield return null;
            }
            friendDialogueText.maxVisibleCharacters = int.MaxValue;
            typingDialogue = false;
            dialogueTyping = null;
        }

        private void EnsureHistoryButton()
        {
            if (historyButton != null) { historyButton.gameObject.SetActive(enableDialogueHistory); return; }
            if (!enableDialogueHistory || !(friendPanel.transform is RectTransform)) return;
            GameObject go = new GameObject("DialogueHistoryButton", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            go.transform.SetParent(friendPanel.transform, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -18f);
            rt.sizeDelta = new Vector2(210f, 48f);
            go.GetComponent<Image>().color = new Color(0.16f, 0.06f, 0.08f, 0.95f);
            historyButton = go.GetComponent<Button>();
            historyButton.targetGraphic = go.GetComponent<Image>();
            historyButton.onClick.AddListener(ToggleHistory);
            GameObject label = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            label.transform.SetParent(go.transform, false);
            RectTransform lr = (RectTransform)label.transform;
            lr.anchorMin = Vector2.zero; lr.anchorMax = Vector2.one;
            lr.offsetMin = lr.offsetMax = Vector2.zero;
            historyLabel = label.GetComponent<TextMeshProUGUI>();
            historyLabel.font = friendDialogueText.font;
            historyLabel.fontSize = 23f;
            historyLabel.alignment = TextAlignmentOptions.Center;
            historyLabel.color = new Color(0.94f, 0.83f, 0.76f);
            historyLabel.raycastTarget = false;
            historyLabel.text = "History";
        }

        // v1.7.7: independent, modal dialogue backlog. No changes to the live line.
        private RectTransform HistoryRect(string name, Transform parent, Vector2 min, Vector2 max,
            Vector2 offsetMin, Vector2 offsetMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = min; rt.anchorMax = max;
            rt.offsetMin = offsetMin; rt.offsetMax = offsetMax;
            return rt;
        }

        private Image HistoryImage(RectTransform rt, Color color, bool raycast = false)
        {
            var image = rt.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = raycast;
            return image;
        }

        private TextMeshProUGUI HistoryText(RectTransform rt, string text, float size, Color color)
        {
            var label = rt.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = friendDialogueText.font;
            label.fontSize = size;
            label.color = color;
            label.richText = false;
            label.raycastTarget = false;
            label.text = text ?? string.Empty;
            return label;
        }

        private void EnsureHistoryOverlay()
        {
            if (historyOverlay != null) return;
            var root = HistoryRect("DialogueHistoryOverlay", friendPanel.transform,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            historyOverlay = root.gameObject;
            HistoryImage(root, new Color(0.035f, 0.015f, 0.025f, 0.84f), true);
            var frame = HistoryRect("ChronicleFrame", root, new Vector2(.12f,.09f),
                new Vector2(.88f,.91f), Vector2.zero, Vector2.zero);
            HistoryImage(frame, new Color(.46f,.29f,.29f), true);
            var panel = HistoryRect("Chronicle", frame, Vector2.zero, Vector2.one,
                new Vector2(2,2), new Vector2(-2,-2));
            HistoryImage(panel, new Color(.13f,.075f,.095f), true);
            var heading = HistoryRect("Title", panel, new Vector2(0, .88f), Vector2.one,
                new Vector2(28,0), new Vector2(-28,-8));
            var title = HistoryText(heading, "Echoes of Conversation", 34, new Color(.91f,.76f,.65f));
            title.alignment = TextAlignmentOptions.MidlineLeft;
            title.enableAutoSizing = true; title.fontSizeMin = 16; title.fontSizeMax = 34;
            var line = HistoryRect("HeaderRule", panel, new Vector2(0,.88f), new Vector2(1,.88f),
                new Vector2(26,-1), new Vector2(-26,1));
            HistoryImage(line, new Color(.40f,.25f,.28f));

            var scroll = HistoryRect("Scroll", panel, new Vector2(0,.15f), new Vector2(1,.88f),
                new Vector2(25,10), new Vector2(-25,-12));
            historyScroll = scroll.gameObject.AddComponent<ScrollRect>();
            var viewport = HistoryRect("Viewport", scroll, Vector2.zero, Vector2.one,
                Vector2.zero, new Vector2(-12,0));
            HistoryImage(viewport, new Color(0,0,0,0), true);
            viewport.gameObject.AddComponent<RectMask2D>();
            historyContent = HistoryRect("Entries", viewport, new Vector2(0,1), new Vector2(1,1),
                Vector2.zero, Vector2.zero);
            historyContent.pivot = new Vector2(.5f,1);
            historyContent.anchoredPosition = Vector2.zero;
            var layout = historyContent.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(8,12,8,12);
            layout.spacing = 12;
            layout.childControlWidth = true; layout.childControlHeight = true;
            layout.childForceExpandWidth = true; layout.childForceExpandHeight = false;
            var fitter = historyContent.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            historyScroll.viewport = viewport; historyScroll.content = historyContent;
            historyScroll.horizontal = false; historyScroll.vertical = true;
            historyScroll.movementType = ScrollRect.MovementType.Clamped;
            historyScroll.scrollSensitivity = 35f;

            var bar = HistoryRect("Scrollbar", scroll, new Vector2(1,0), Vector2.one,
                new Vector2(-8,0), Vector2.zero);
            HistoryImage(bar, new Color(.22f,.13f,.16f), true);
            var area = HistoryRect("SlidingArea", bar, Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero);
            var handle = HistoryRect("Handle", area, Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero);
            var handleImage = HistoryImage(handle, new Color(.65f,.43f,.39f), true);
            var scrollbar = bar.gameObject.AddComponent<Scrollbar>();
            scrollbar.handleRect = handle; scrollbar.targetGraphic = handleImage;
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            historyScroll.verticalScrollbar = scrollbar;

            var close = HistoryRect("ReturnButton", panel, new Vector2(.23f,.025f),
                new Vector2(.77f,.125f), Vector2.zero, Vector2.zero);
            var closeImage = HistoryImage(close, new Color(.29f,.12f,.17f), true);
            var button = close.gameObject.AddComponent<Button>(); button.targetGraphic = closeImage;
            button.onClick.AddListener(CloseHistory);
            var closeText = HistoryText(HistoryRect("Label", close, Vector2.zero, Vector2.one,
                new Vector2(8,0), new Vector2(-8,0)), "Return to dialogue", 24, new Color(.94f,.83f,.76f));
            closeText.alignment = TextAlignmentOptions.Center;
            closeText.enableAutoSizing = true; closeText.fontSizeMin = 12; closeText.fontSizeMax = 24;
            historyOverlay.SetActive(false);
        }

        private void AddHistoryEntry(int index)
        {
            bool lucien = SpeakerAt(index) == PrologueSpeaker.Lucien;
            var name = HistoryRect("Speaker", historyContent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var nameText = HistoryText(name, lucien ? "Lucien" : "Rowen", 26,
                lucien ? new Color(.73f,.73f,.82f) : new Color(.83f,.60f,.50f));
            nameText.fontStyle = FontStyles.Bold;
            var body = HistoryRect("Line", historyContent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var bodyText = HistoryText(body, DialogueTextAt(index), 25, new Color(.90f,.85f,.82f));
            bodyText.overflowMode = TextOverflowModes.Overflow;
            var divider = HistoryRect("Divider", historyContent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            HistoryImage(divider, new Color(.32f,.20f,.23f));
            divider.gameObject.AddComponent<LayoutElement>().preferredHeight = 1f;
        }

        private void ToggleHistory()
        {
            if (phase != ProloguePhase.Dialogue || !enableDialogueHistory) return;
            if (historyOpen) { CloseHistory(); return; }
            int last = Mathf.Min(dialogueIndex - (typingDialogue ? 1 : 0), DialogueCount() - 1);
            EnsureHistoryOverlay();
            for (int i = historyContent.childCount - 1; i >= 0; i--)
            {
                var child = historyContent.GetChild(i).gameObject;
                child.SetActive(false);
                child.transform.SetParent(null, false);
                Destroy(child);
            }
            if (last < 0)
            {
                var empty = HistoryRect("Empty", historyContent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                HistoryText(empty, "No completed dialogue yet.", 25, new Color(.90f,.85f,.82f));
            }
            else for (int i = 0; i <= last; i++) AddHistoryEntry(i);
            historyOpen = true;
            historyNextWasInteractable = nextDialogueButton.interactable;
            nextDialogueButton.interactable = false;
            historyButton.interactable = false;
            historyOverlay.transform.SetAsLastSibling();
            historyOverlay.SetActive(true);
            if (UnityEngine.EventSystems.EventSystem.current != null)
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(historyContent);
            Canvas.ForceUpdateCanvases();
            historyScroll.StopMovement();
            historyScroll.verticalNormalizedPosition = 0f;
        }

        private void CloseHistory()
        {
            if (historyOpen && nextDialogueButton != null)
                nextDialogueButton.interactable = historyNextWasInteractable;
            historyOpen = false;
            if (historyButton != null) historyButton.interactable = true;
            if (historyOverlay != null) historyOverlay.SetActive(false);
            if (UnityEngine.EventSystems.EventSystem.current != null)
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
        }

        [Header("v1.8.0 - Into the Night")]
        [SerializeField] private bool useIntoTheNight = true;
        [SerializeField, Min(0f)] private float exitFadeSeconds = 1.1f;
        [SerializeField, Min(0f)] private float chapterHoldSeconds = 2.8f;
        [Header("v1.8.2 - Chapter Card Polish")]
        [Tooltip("Optional: assign the existing Begin the First Hunt button from End Panel. Auto-detects if empty.")]
        [SerializeField] private Button chapterHuntButtonSource;
        [SerializeField, Min(0f)] private float chapterButtonFadeSeconds = .6f;
        [SerializeField] private Sprite chapelExitArt;
        [SerializeField] private AudioClip chapelDoorSound;
        [SerializeField] private AudioClip nightWindSound;
        [SerializeField] private AudioClip exitFootstepsSound;
        private GameObject exitOverlay;
        private AudioSource exitAudio;
        private Coroutine exitSequence;

        private void FinishPrologue()
        {
            CloseHistory();
            phase = ProloguePhase.Finished;
            nextDialogueButton.interactable = false;
            if (historyButton != null) historyButton.interactable = false;
            if (useIntoTheNight && friendPanel.GetComponentInParent<Canvas>() != null)
                exitSequence = StartCoroutine(IntoTheNight());
            else ShowHuntPanel();
        }

        private void ShowHuntPanel()
        {
            friendPanel.SetActive(false);
            endPanel.SetActive(true);
            if (endText != null)
                endText.text = "CHAPTER I - THE FIRST HUNT\n\nEven the gentlest soul must face its hunger.";
        }

        private IEnumerator ExitFade(CanvasGroup group, float from, float to)
        {
            group.alpha = from;
            float duration = reduceMotion ? 0f : exitFadeSeconds;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                group.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / duration));
                yield return null;
            }
            group.alpha = to;
        }

        private IEnumerator IntoTheNight()
        {
            Canvas canvas = friendPanel.GetComponentInParent<Canvas>().rootCanvas;
            var root = HistoryRect("IntoTheNightOverlay", canvas.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            exitOverlay = root.gameObject;
            root.SetAsLastSibling();
            HistoryImage(root, Color.black, true);
            var group = root.gameObject.AddComponent<CanvasGroup>();
            exitAudio = root.gameObject.AddComponent<AudioSource>();
            exitAudio.playOnAwake = false;
            exitAudio.spatialBlend = 0f;
            group.alpha = 0f;
            yield return ExitFade(group, 0f, 1f);
            friendPanel.SetActive(false);

            var visual = HistoryRect("ExitArt", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            if (chapelExitArt != null)
            {
                var art = HistoryImage(visual, Color.white);
                art.sprite = chapelExitArt;
                art.preserveAspect = true;
            }
            var caption = HistoryText(HistoryRect("ExitCaption", root, new Vector2(.12f,.08f), new Vector2(.88f,.23f), Vector2.zero, Vector2.zero),
                "Beyond the chapel, the night awaits.", 34f, new Color(.88f,.76f,.69f));
            caption.alignment = TextAlignmentOptions.Center;
            if (chapelDoorSound != null) exitAudio.PlayOneShot(chapelDoorSound, .7f);
            if (nightWindSound != null) exitAudio.PlayOneShot(nightWindSound, .45f);
            yield return new WaitForSecondsRealtime(1.1f);
            if (exitFootstepsSound != null) exitAudio.PlayOneShot(exitFootstepsSound, .65f);
            yield return new WaitForSecondsRealtime(.9f);
            visual.gameObject.SetActive(false);
            caption.gameObject.SetActive(false);

            var chapter = HistoryText(HistoryRect("Chapter", root, new Vector2(.1f,.60f), new Vector2(.9f,.72f), Vector2.zero, Vector2.zero),
                "C H A P T E R   I", 30f, new Color(.66f,.49f,.42f));
            chapter.alignment = TextAlignmentOptions.Center;
            var title = HistoryText(HistoryRect("Title", root, new Vector2(.08f,.40f), new Vector2(.92f,.60f), Vector2.zero, Vector2.zero),
                "The First Hunt", 66f, new Color(.91f,.80f,.72f));
            title.alignment = TextAlignmentOptions.Center;
            var motto = HistoryText(HistoryRect("Motto", root, new Vector2(.08f,.27f), new Vector2(.92f,.40f), Vector2.zero, Vector2.zero),
                "Even the gentlest soul must face its hunger.", 28f, new Color(.70f,.56f,.50f));
            motto.alignment = TextAlignmentOptions.Center;
            motto.fontStyle = FontStyles.Italic;
            // Keep the chapter card visible. Reuse the existing button art and action.
            Button source = chapterHuntButtonSource;
            if (source == null && endPanel != null)
            {
                var candidates = endPanel.GetComponentsInChildren<Button>(true);
                foreach (var candidate in candidates)
                {
                    var label = candidate.GetComponentInChildren<TMP_Text>(true);
                    if (label != null && label.text.IndexOf("First Hunt", StringComparison.OrdinalIgnoreCase) >= 0)
                    { source = candidate; break; }
                }
                if (source == null && candidates.Length == 1) source = candidates[0];
            }
            if (source == null)
            {
                Debug.LogWarning("[Mourneveil] Assign Chapter Hunt Button Source. Using legacy end panel.", this);
                ShowHuntPanel();
                yield return ExitFade(group, 1f, 0f);
                ClearExitOverlay();
                exitSequence = null;
                yield break;
            }

            var slot = HistoryRect("ChapterHuntButtonSlot", root, new Vector2(.35f,.13f),
                new Vector2(.65f,.22f), Vector2.zero, Vector2.zero);
            var button = Instantiate(source, slot, false);
            button.gameObject.name = "BeginTheFirstHunt";
            var rt = (RectTransform)button.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            rt.localScale = Vector3.one; rt.localRotation = Quaternion.identity;
            // Forward to the original event, including runtime listeners; never invoke twice.
            button.onClick = new Button.ButtonClickedEvent();
            button.interactable = false;
            var buttonGroup = button.GetComponent<CanvasGroup>();
            if (buttonGroup == null) buttonGroup = button.gameObject.AddComponent<CanvasGroup>();
            buttonGroup.alpha = 0f;
            buttonGroup.interactable = false;
            buttonGroup.blocksRaycasts = false;
            button.gameObject.SetActive(true);
            bool launched = false;
            button.onClick.AddListener(() =>
            {
                if (launched || source == null) return;
                launched = true;
                button.interactable = false;
                buttonGroup.blocksRaycasts = false;
                source.onClick.Invoke();
            });
            yield return new WaitForSecondsRealtime(chapterHoldSeconds);
            float fade = reduceMotion ? 0f : chapterButtonFadeSeconds;
            float elapsed = 0f;
            while (elapsed < fade)
            {
                elapsed += Time.unscaledDeltaTime;
                buttonGroup.alpha = Mathf.Clamp01(elapsed / fade);
                yield return null;
            }
            buttonGroup.alpha = 1f;
            buttonGroup.interactable = true;
            buttonGroup.blocksRaycasts = true;
            button.interactable = true;
            exitSequence = null;
        }

        private void ClearExitOverlay()
        {
            if (exitOverlay != null)
            {
                exitOverlay.SetActive(false);
                Destroy(exitOverlay);
            }
            exitOverlay = null;
            exitAudio = null;
        }

        private void PlaySound(AudioClip clip)
        {
            if (soundSource != null && clip != null)
                soundSource.PlayOneShot(clip, 0.7f);
        }

        private void StartHeartbeat()
        {
            if (heartbeatSource == null || heartbeatSound == null)
                return;

            heartbeatSource.Stop();
            heartbeatSource.clip = heartbeatSound;
            heartbeatSource.loop = true;
            heartbeatSource.playOnAwake = false;
            heartbeatSource.volume = 0.18f;
            heartbeatSource.pitch = 0.90f;
            heartbeatSource.Play();
        }

        private void StopHeartbeat()
        {
            if (heartbeatSource == null)
                return;
            heartbeatSource.Stop();
            heartbeatSource.pitch = 1f;
        }

        private void SetImageAlpha(Image image, float alpha)
        {
            if (image == null) return;
            Color tint = image.color;
            tint.a = Mathf.Clamp01(alpha);
            image.color = tint;
        }

        [ContextMenu("DEV: Restart Prologue (Play Mode)")]
        public void RestartPrologue()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("[Mourneveil Prologue] Restart is available in Play Mode.", this);
                return;
            }

            // v1.7.3: immediately dismiss any unfinished visual memory on restart.
            if (memoryVisions == null)
                memoryVisions = GetComponent<MourneveilMemoryVisions>();
            if (memoryVisions != null)
                memoryVisions.ResetVisions();

            if (awakeningCinematic == null)
                awakeningCinematic = GetComponent<MourneveilAwakeningCinematic>();
            if (awakeningCinematic != null)
                awakeningCinematic.ClearVisuals();
            StopAllCoroutines();
            RestoreShake();
            memorySequenceInProgress = false;
            memoryTextFade = null;
            exitSequence = null;
            ClearExitOverlay();
            recoveryTransition = null; // StopAllCoroutines also stops the previous tint transition.
            SetInitialFirstThirstRecovery();
            RestoreVialVisual();
            vialAnimationInProgress = false;
            vialAnimation = null;
            portraitTransition = null;
            ResetEmotionalPortraits();
            if (lucienPortrait != null) lucienPortrait.color = lucienPortraitBaseColor;
            if (rowanPortrait != null) rowanPortrait.color = rowanPortraitBaseColor;
            if (speakerNameText != null) speakerNameText.text = "";
            sequence = null;
            memoryFlash = null;
            openingFade = null;
            dialogueTyping = null;
            typingDialogue = false;
            openingFadeInProgress = true;
            StopHeartbeat();

            if (shakeTarget != null)
                shakeTarget.anchoredPosition = shakeOriginalPosition;

            CloseHistory();
            phase = ProloguePhase.Drinking;
            vialsRemaining = totalVials;
            dialogueIndex = 0;
            if (consumedVials != null)
                Array.Clear(consumedVials, 0, consumedVials.Length);

            if (introPanel != null) introPanel.SetActive(true);
            if (interactiveVialsPanel != null) interactiveVialsPanel.SetActive(true);
            friendPanel.SetActive(false);
            endPanel.SetActive(false);
            friendDialogueText.maxVisibleCharacters = int.MaxValue;
            storyText.text = useAwakeningCinematicV17
                ? "The candlelight is faint. Five bottles wait on the table."
                : "The stone is cold. You open your eyes beside a coffin.\nThere are bottles filled with blood.";
            SetNarration(0);
            if (memoryText != null)
            {
                memoryText.text = "Who am I...?";
                SetMemoryAlpha(fadeMemoryText ? 0f : 1f);
            }

            SetImageAlpha(hungerOverlay, 0f);
            SetImageAlpha(memoryFlashOverlay, 0f);
            SetImageAlpha(blackFadeOverlay, 0f);
            RefreshVials();
            openingFade = StartCoroutine(OpeningFade());
        }
    }
}
