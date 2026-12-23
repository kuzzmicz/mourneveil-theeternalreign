using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Mourneveil Park v0.8: enlarged park, contextual hunt panel, sliding Dynasty drawer.
// Based on the working v0.6 Park UI; maintains v0.7 animation compatibility,
// v0.5 readable hunt results, and full confrontation and Dynasty Management logic.
// UI is generated at runtime; no manually created UI elements are required.
[DisallowMultipleComponent]
public class MourneveilParkUI : MonoBehaviour
{
    [Header("v0.2 - assign optional passerby PNG sprites (Student, Guard, Wanderer)")]
    [SerializeField] private Sprite studentSprite;
    [SerializeField] private Sprite guardSprite;
    [SerializeField] private Sprite wandererSprite;
    [Header("v0.3 - Lucien controllable avatar (optional sprite)")]
    [SerializeField] private Sprite lucienSprite;
    [SerializeField, Range(55f, 160f)] private float interactionRange = 100f;
    [Header("v0.4 - Detection tuning")]
    [SerializeField, Range(0.3f, 2f)] private float detectionDifficulty = 1f;
    [SerializeField, Range(0.05f, 1f)] private float sneakDetectionMultiplier = 0.22f;

    [Header("v0.5.1 - Hunt results")]
    [Tooltip("If enabled, every completed hunt shows a result popup. Click CONTINUE HUNTING to dismiss it.")]
    [SerializeField] private bool showHuntOutcomePopup = true;

    private readonly Color ivory = new Color(0.94f, 0.85f, 0.80f);
    private readonly Color muted = new Color(0.73f, 0.60f, 0.61f);
    private readonly Color panel = new Color(0.085f, 0.034f, 0.055f, 0.96f);
    private readonly Color border = new Color(0.56f, 0.27f, 0.32f);

    private TMP_Text bloodText, humanityText, soulText, suspicionText;
    private TMP_Text encounterTitleText, encounterStatsText, encounterHintText;
    private TMP_Text networkText, allyText, resultText, warningText;
    private TMP_Text networkButtonLabel, layLowButtonLabel, releaseCaption;
    private Button leaveButton, smallButton, eraseButton, drainButton, turnButton;
    private Button networkButton, layLowButton, manageDynastyButton;

    // v0.8 — dynamic overlay panels. The park keeps its original local movement
    // coordinate system while being enlarged visually using localScale.
    [Header("v0.8 — UI Reflow")]
    [SerializeField, Range(1.0f, 1.65f)] private float parkViewScale = 1.54f;
    [SerializeField, Range(400f, 2400f)] private float panelSlideSpeed = 1500f;
    [SerializeField] private bool openDynastyDrawerAtStart = false;
    [SerializeField, Range(200f, 650f)] private float dynastyToggleY = 300f;
    private RectTransform huntPanelRect;
    private CanvasGroup huntPanelGroup;
    private RectTransform dynastyDrawerRect;
    private CanvasGroup dynastyDrawerGroup;
    private Button dynastyToggleButton;
    private TMP_Text dynastyToggleLabel;
    private bool huntPanelRequested;
    private bool dynastyDrawerRequested;
    private bool dynastyDrawerPinned;
    private bool dynastyPointerOverTab, dynastyPointerOverDrawer;
    private bool dynastySuppressTabHoverUntilExit;
    private float dynastyCloseAt = -1f;
    private TMP_Text dynastyOrdersText;
    private Button dynastyCastleButton;
    private const float HuntX = 362f;
    private const float HuntOpenY = 714f;
    private const float HuntHiddenY = 1108f;
    private const float DynastyOpenX = 1428f;
    private const float DynastyHiddenX = 1955f;
    private const float DynastyY = 362f;


    // v0.5 - Modal Dynasty roster, generated without custom prefabs.
    private RectTransform rosterOverlay, rosterListContent;
    private TMP_Text rosterCounter, rosterName, rosterStats, rosterRoleInfo, rosterEmptyHint;
    private Image rosterPortrait;
    private readonly Button[] roleButtons = new Button[4];
    private int selectedFollowerId = -1;
    private int rosterCachedCount = -1;
    private bool rosterDirty = true;
    private readonly MourneveilParkWalker[] walkers = new MourneveilParkWalker[3];
    private MourneveilParkPlayer player;
    private MourneveilParkGame gameRef;
    private TMP_Text nearbyHintText;
    private int markedWalker = -1;
    private int lastEngagedWalker = -1;
    private int lastResolvedCount;

    // UI-only result state: never overwrites the saved progress or lastMessage.
    private RectTransform outcomeOverlay;
    private TMP_Text outcomeHeadingText, outcomeBodyText;
    private string pinnedOutcomeMessage;
    private bool IsOutcomeVisible
    {
        get { return outcomeOverlay != null && outcomeOverlay.gameObject.activeSelf; }
    }

    // v0.6: Genuine face-to-face confrontation (not a passive NPC state).
    private RectTransform confrontationOverlay;
    private TMP_Text confrontationHeadingText, confrontationBodyText;
    private readonly Button[] confrontationChoiceButtons = new Button[4];
    private Button confrontationContinueButton;
    private MourneveilParkWalker confrontationTarget;
    private bool confrontationResultPending;
    private bool confrontationSucceeded;
    private bool confrontationMesmerized;
    private bool confrontationBackingOff;
    private string confrontationMethod;
    private const float MesmerizeSoulCost = 6f;
    private enum ConfrontChoice { Overpower, Intimidate, Mesmerize, BackOff }
    private bool IsConfrontationVisible
    {
        get { return confrontationOverlay != null && confrontationOverlay.gameObject.activeSelf; }
    }

    // v1.9.4: a capture is a decision, not a human encounter.
    private RectTransform hunterEncounterOverlay;
    private TMP_Text hunterHeading, hunterBody, hunterBreakAwayDetails, hunterMesmerizeDetails, hunterYieldDetails;
    private Button hunterBreakAwayButton, hunterMesmerizeButton, hunterYieldButton, hunterContinueButton;
    private MourneveilHunter encounterHunter;
    private bool hunterResultPending;
    public bool IsHunterEncounterVisible
    {
        get { return hunterEncounterOverlay != null && hunterEncounterOverlay.gameObject.activeSelf; }
    }

    private TMP_Text parkControls, firstNightStatus;
    private CanvasScaler lessonCanvas;
    private Button moreActions;
    private const string AllControls = "WASD MOVE  |  SHIFT RUN  |  CTRL SNEAK  |  E HUNT";
    [Header("Lessons of the Night")]
    [Tooltip("Optional tips for older saves. The guided first visit is always available on new saves.")]
    [SerializeField] private bool enableFirstHuntTutorial = true;
    private MourneveilParkTutorial tutorial;
    private bool built;

    public void Build(MourneveilParkGame game)
    {
        if (built) return;
        gameRef = game;
        lastResolvedCount = game.State.encountersResolved;
        Canvas canvas = FindFirstObjectByType<Canvas>();
        if (canvas == null)
        {
            GameObject go = new GameObject("ParkCanvas", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        }
        CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
        if (scaler == null) scaler = canvas.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        // The entire lesson, including its confirmation buttons, must fit on ultrawide displays.
        if (game.FirstNightActive) lessonCanvas = scaler;
        if (canvas.GetComponent<GraphicRaycaster>() == null)
            canvas.gameObject.AddComponent<GraphicRaycaster>();
        if (EventSystem.current == null)
            Debug.LogWarning("[Mourneveil Park] Add UI > Event System to the scene if buttons do not respond.");

        RectTransform root = NewRect("Park_Runtime_UI_v05", canvas.transform);
        Stretch(root);

        // Fullscreen backdrop + shade; the clear version is visible in the park window.
        Image fullBg = AddImage("Fullscreen Park Backdrop", root, Color.white);
        Stretch((RectTransform)fullBg.transform);
        fullBg.sprite = game.Background;
        fullBg.type = Image.Type.Simple;
        fullBg.color = game.Background == null ? new Color(0.11f, 0.07f, 0.11f) : Color.white;
        Image globalShade = AddImage("Fullscreen Dark Tint", root, new Color(0.025f, 0.008f, 0.018f, 0.83f));
        Stretch((RectTransform)globalShade.transform);

        // Slimmer HUD: the upper bar no longer occupies a quarter of the screen.
        TMP_Text title = AddText("Title", root, "MOURNEVEIL   /   CHAPTER I : THE FIRST HUNT",
            27, ivory, TextAlignmentOptions.Left);
        Place(title.rectTransform, 55, 7, 1780, 39);
        TMP_Text subtitle = AddText("Subtitle", root,
            "The city sleeps. Its heartbeats do not.", 17, muted, TextAlignmentOptions.Left);
        Place(subtitle.rectTransform, 56, 41, 1750, 25);

        bloodText = StatBox(root, "Blood", 55);
        humanityText = StatBox(root, "Humanity", 516);
        soulText = StatBox(root, "Soul Integrity", 977);
        suspicionText = StatBox(root, "Suspicion", 1438);

        // Playable UI-space park. The player must approach an NPC and press E.
        // Enlarge the complete park as one unit: artwork, avatar, NPC positions,
        // awareness labels and masks all scale consistently. The *logic* continues
        // using the same 1165x486 local coordinates (important for v0.6 AI).
        RectTransform world = Frame("Moonlit Park", root, 55, 150, 1165, 486);
        world.localScale = new Vector3(parkViewScale, parkViewScale, 1f);
        world.gameObject.AddComponent<RectMask2D>();
        Image parkImage = AddImage("Park Artwork", world, Color.white);
        if (game.Background != null)
        {
            float aspect = game.Background.rect.width / game.Background.rect.height;
            float artworkHeight = Mathf.Max(486f, 1165f / aspect);
            Place(parkImage.rectTransform, 0f, (486f - artworkHeight) * 0.5f, 1165f, artworkHeight);
            parkImage.sprite = game.Background;
            parkImage.preserveAspect = false;
            parkImage.color = new Color(0.88f, 0.83f, 0.85f, 1f);
        }
        else
        {
            Stretch(parkImage.rectTransform);
            parkImage.color = new Color(0.16f, 0.10f, 0.13f, 1f);
        }
        Image horizon = AddImage("Horizon Shade", world, new Color(0.05f, 0.014f, 0.03f, 0.12f));
        Stretch(horizon.rectTransform);
        TMP_Text worldCaption = AddText("World Caption", world,
            "MOURNEVEIL PARK   /   AFTER MIDNIGHT", 20, ivory, TextAlignmentOptions.Left);
        Place(worldCaption.rectTransform, 18, 15, 470, 30);
        parkControls = AddText("Controls", world, AllControls, 17, ivory,
            TextAlignmentOptions.Right);
        Place(parkControls.rectTransform, 500, 18, 640, 33);

        player = CreatePlayer(world);
        if (game.FirstNightActive && (game.State.currentHuman != null ||
            MourneveilFirstNight.FinishedChoice(game.State.firstNight)))
            ((RectTransform)player.transform).anchoredPosition = new Vector2(-270f, 65f);
        Sprite[] sprites = { studentSprite, guardSprite, wandererSprite };
        float[] positionsX = { -355f, -20f, 328f };
        float[] speeds = { 0.64f, 0.48f, 0.54f };
        for (int i = 0; i < 3; i++)
        {
            int index = i;
            ParkHuman candidate = game.State.currentHuman != null &&
                game.State.currentHuman.appearanceIndex == index
                ? game.State.currentHuman : game.CreateHumanPreview(index);
            walkers[i] = CreateWalker(world, sprites[i], index, candidate,
                positionsX[i], 95f + i * 10f, speeds[i], () => MarkWalker(index), player);
        }
        if (MourneveilFirstNight.FinishedChoice(game.State.firstNight))
            walkers[0].BeginRespawn(); // A resumed farewell must not place the departed person beside Lucien.
        player.transform.SetAsLastSibling();
        nearbyHintText = AddText("Park Action Prompt", world,
            "Approach a passerby. Press E when close enough.",
            21, ivory, TextAlignmentOptions.Center);
        Place(nearbyHintText.rectTransform, 155, 440, 855, 33);

        // A single encounter panel is below the world. Nothing blocks walking in the park.
        RectTransform actions = Frame("Hunt Actions", root, HuntX, HuntHiddenY, 1165, 281);
        huntPanelRect = actions;
        huntPanelGroup = actions.gameObject.AddComponent<CanvasGroup>();
        huntPanelGroup.alpha = 0f;
        huntPanelGroup.interactable = false;
        huntPanelGroup.blocksRaycasts = false;
        encounterTitleText = AddText("Selected Person", actions,
            "MOVE CLOSE TO A PASSERBY AND PRESS E", 27, ivory, TextAlignmentOptions.Left);
        Place(encounterTitleText.rectTransform, 23, 10, 1110, 36);
        encounterStatsText = AddText("Person Stats", actions,
            "WASD or Arrows: move  |  Shift: run  |  Ctrl: sneak  |  E: begin encounter",
            20, muted, TextAlignmentOptions.TopLeft);
        Place(encounterStatsText.rectTransform, 23, 53, 1110, 58);

        const float bw = 360f;
        smallButton = MakeButton(actions, "TAKE A LITTLE BLOOD", 23, 116, bw, 55, game.TakeSmallAmount);
        eraseButton = MakeButton(actions, "FEED & ERASE MEMORY", 402, 116, bw, 55, game.FeedAndEraseMemory);
        drainButton = MakeButton(actions, "DRAIN COMPLETELY", 781, 116, bw, 55, game.DrainHuman);
        turnButton = MakeButton(actions, "ATTEMPT TURNING", 23, 184, bw, 55, game.AttemptTurning);
        leaveButton = MakeButton(actions, "LET THEM GO", 402, 184, bw, 55, game.LetGo);
        moreActions = MakeButton(actions, "MORE ACTIONS", 781, 184, bw, 55, game.ExpandHuntMenu);
        releaseCaption = leaveButton.GetComponentInChildren<TextMeshProUGUI>(true);
        releaseCaption.fontSize = 18f;
        encounterHintText = AddText("Decision Hint", actions,
            "First catch a human. The choices unlock only after pressing E nearby.",
            18, muted, TextAlignmentOptions.Left);
        Place(encounterHintText.rectTransform, 23, 248, 1110, 30);

        // v1.5a — Unified Dynasty Status: compact, contextual, no duplicate management modal.
        RectTransform dynasty = Frame("Dynasty", root, DynastyHiddenX, DynastyY, 448f, 510f);
        Image dynastyBackdrop = dynasty.GetChild(0).GetComponent<Image>();
        if (dynastyBackdrop != null) dynastyBackdrop.raycastTarget = true;
        dynastyDrawerRect = dynasty;
        dynastyDrawerGroup = dynasty.gameObject.AddComponent<CanvasGroup>();
        dynastyDrawerPinned = openDynastyDrawerAtStart;
        dynastyDrawerRequested = openDynastyDrawerAtStart;
        dynastyDrawerRect.anchoredPosition = new Vector2(
            dynastyDrawerRequested ? DynastyOpenX : DynastyHiddenX, -DynastyY);
        dynastyDrawerGroup.alpha = dynastyDrawerRequested ? 1f : 0f;
        dynastyDrawerGroup.interactable = dynastyDrawerRequested;
        dynastyDrawerGroup.blocksRaycasts = dynastyDrawerRequested;

        TMP_Text dynastyTitle = AddText("Dynasty Status Title", dynasty,
            "DYNASTY STATUS", 30, ivory, TextAlignmentOptions.Left);
        Place(dynastyTitle.rectTransform, 22f, 16f, 365f, 43f);
        MakeButton(dynasty, "X", 403f, 17f, 29f, 31f, CloseDynastyStatus);
        TMP_Text dynastyIntro = AddText("Dynasty Status Intro", dynasty,
            "Your house grows while you hunt.", 18, muted, TextAlignmentOptions.Left);
        Place(dynastyIntro.rectTransform, 22f, 60f, 400f, 31f);

        networkText = AddText("Dynasty Production", dynasty, "", 22, ivory,
            TextAlignmentOptions.TopLeft);
        Place(networkText.rectTransform, 22f, 113f, 403f, 70f);
        allyText = AddText("Dynasty Followers", dynasty, "", 21, ivory,
            TextAlignmentOptions.TopLeft);
        Place(allyText.rectTransform, 22f, 188f, 403f, 73f);
        dynastyOrdersText = AddText("Dynasty Orders", dynasty, "", 21, ivory,
            TextAlignmentOptions.TopLeft);
        Place(dynastyOrdersText.rectTransform, 22f, 263f, 403f, 75f);
        warningText = AddText("Dynasty Suspicion", dynasty, "", 19, muted,
            TextAlignmentOptions.TopLeft);
        Place(warningText.rectTransform, 22f, 344f, 403f, 50f);

        layLowButton = MakeButton(dynasty, "LAY LOW", 22f, 405f, 186f, 49f, game.LayLow);
        layLowButtonLabel = layLowButton.GetComponentInChildren<TextMeshProUGUI>(true);
        dynastyCastleButton = MakeButton(dynasty, "ASHEN HALL [H]",
            221f, 405f, 205f, 49f, OpenCastleFromDynasty);
        resultText = AddText("Dynasty Recent News", dynasty, "", 17, muted,
            TextAlignmentOptions.TopLeft);
        Place(resultText.rectTransform, 22f, 465f, 404f, 39f);

        // The tab itself is permanent. Hover previews; click pins/unpins.
        dynastyToggleButton = MakeButton(root, "DYNASTY DRAWER TOGGLE",
            1616f, dynastyToggleY, 248f, 47f, ToggleDynastyDrawer);
        dynastyToggleLabel = dynastyToggleButton.GetComponentInChildren<TextMeshProUGUI>(true);
        AddDynastyHoverEvents(dynastyToggleButton.gameObject, true);
        AddDynastyHoverEvents(dynasty.gameObject, false);
        UpdateDynastyToggleLabel();

        // IMPORTANT: do not create the obsolete full-screen Dynasty Management Overlay.
        // Servant roles, XP, missions and talents are managed exclusively in Castle Hub.
        if (game.FirstNightActive || enableFirstHuntTutorial) BuildFirstHuntTutorial(root);
        BuildConfrontationOverlay(root);
        BuildOutcomePopup(root);
        BuildHunterEncounterOverlay(root); // Separate modal, above normal park controls.
        built = true;
    }

    private void BuildFirstHuntTutorial(RectTransform root)
    {
        RectTransform view = Frame("Lessons of the Night", root, 55, 914, 1810, 150);
        Image portrait = AddImage("Rowen Portrait", view, Color.white);
        Place(portrait.rectTransform, 12, 8, 118, 134);
        portrait.preserveAspect = true;
        TMP_Text heading = AddText("Lesson Heading", view, "", 23, ivory, TextAlignmentOptions.Left);
        Place(heading.rectTransform, 150, 12, 1330, 34);
        TMP_Text body = AddText("Lesson Body", view, "", 23, muted, TextAlignmentOptions.TopLeft);
        Place(body.rectTransform, 150, 52, 1320, 90);
        tutorial = view.gameObject.AddComponent<MourneveilParkTutorial>();
        Button skip = MakeButton(view, "SKIP TUTORIAL", 1500, 51, 285, 52, tutorial.Complete);
        tutorial.Initialize(gameRef, view, heading, body, portrait, skip);
        if (gameRef.FirstNightActive)
        {
            firstNightStatus = AddText("First night cue", root, "", 26, ivory, TextAlignmentOptions.Left);
            Place(firstNightStatus.rectTransform, 55, 75, 1790, 60);
            Place(body.rectTransform, 150, 49, 1115, 96);
            Place(heading.rectTransform, 150, 10, 1115, 35);
            Button listen = MakeButton(view, "LISTEN", 1385, 46, 320, 58, gameRef.ListenToStranger);
            Button spare = MakeButton(view, "LET THEM GO", 1300, 13, 480, 55, gameRef.LetGo);
            Button drink = MakeButton(view, "TAKE A LITTLE BLOOD", 1300, 82, 480, 55, gameRef.TakeSmallAmount);
            Button finish = MakeButton(view, "I'M READY", 1385, 46, 320, 58, tutorial.Complete);
            tutorial.BindFirstNight(firstNightStatus, listen, spare, drink, finish);
        }
    }

    public void Refresh(MourneveilParkGame game)
    {
        if (!built) return;
        ParkProgress state = game.State;
        bloodText.text = "BLOOD\n" + state.blood.ToString("0.0") + "  (" + game.BloodPerSecond.ToString("0.00") + "/sec)";
        humanityText.text = "HUMANITY\n" + state.humanity.ToString("0") + "%";
        soulText.text = "SOUL INTEGRITY\n" + state.soulIntegrity.ToString("0") + "%";
        suspicionText.text = "SUSPICION\n" + state.suspicion.ToString("0") + "%";

        ParkHuman person = state.currentHuman;
        bool engaged = person != null;
        bool guided = game.FirstNightActive;
        bool parting = MourneveilFirstNight.FinishedChoice(state.firstNight);
        if (lessonCanvas != null)
        {
            lessonCanvas.matchWidthOrHeight = guided ? (Screen.width * 9 > Screen.height * 16 ? 1f : 0f) : 0.5f;
            if (!guided) lessonCanvas = null;
        }
        bloodText.transform.parent.gameObject.SetActive(!guided);
        humanityText.transform.parent.gameObject.SetActive(!guided);
        soulText.transform.parent.gameObject.SetActive(!guided);
        suspicionText.transform.parent.gameObject.SetActive(!guided);
        parkControls.gameObject.SetActive(!guided);
        nearbyHintText.gameObject.SetActive(!guided);
        dynastyToggleButton.gameObject.SetActive(!guided);
        dynastyDrawerRect.gameObject.SetActive(!guided);
        huntPanelRect.gameObject.SetActive(!guided);
        if (firstNightStatus != null) firstNightStatus.gameObject.SetActive(guided);
        // An encounter takes precedence over the optional Dynasty drawer.
        huntPanelRequested = engaged && !guided;
        if ((guided || engaged || IsOutcomeVisible || IsConfrontationVisible || IsHunterEncounterVisible) && dynastyDrawerRequested)
        {
            dynastyDrawerPinned = false;
            dynastyDrawerRequested = false;
            dynastyCloseAt = -1f;
            UpdateDynastyToggleLabel();
        }
        if (dynastyToggleButton != null)
            dynastyToggleButton.interactable = !engaged && !IsOutcomeVisible &&
                !IsConfrontationVisible && !IsHunterEncounterVisible &&
                !(rosterOverlay != null && rosterOverlay.gameObject.activeSelf);
        if (engaged)
        {
            encounterTitleText.text = person.title.ToUpperInvariant();
            encounterStatsText.text =
                "Willpower: " + person.willpower + "     Fear: " + person.fear +
                "     Strength: " + person.strength + "     Blood: ~" + person.bloodYield + "\n" +
                "Intelligence: " + person.intelligence + "     Stealth: " + person.stealth +
                "     Turning chance: " + game.TurningChance.ToString("0") + "%" +
                (state.currentEncounterAmbush ? "     [STEALTH AMBUSH!]"
                    : state.currentEncounterMesmerized ? "     [MESMERIZED]" : "");
        }
        else
        {
            encounterTitleText.text = game.HuntersAlerted ? "HUNTERS ARE WATCHING" : "NO TARGET SELECTED";
            encounterStatsText.text = game.HuntersAlerted
                ? "Your presence is exposed. Lay low or wait for Suspicion to decrease."
                : "Walk around with WASD. Approach a person and press E to start the hunt.";
        }
        if (engaged)
        {
            lastEngagedWalker = Mathf.Clamp(person.appearanceIndex, 0, 2);
            pinnedOutcomeMessage = null; // New encounter: old result no longer needs to stay pinned.
        }
        else if (state.encountersResolved != lastResolvedCount)
        {
            // CompleteEncounter() updates lastMessage and calls Refresh() immediately.
            // Capture the outcome *before* an NPC detection can overwrite lastMessage.
            pinnedOutcomeMessage = state.lastMessage;
            if (showHuntOutcomePopup && !guided)
                ShowOutcomePopup(pinnedOutcomeMessage);
            if (lastEngagedWalker >= 0 && lastEngagedWalker < walkers.Length && walkers[lastEngagedWalker] != null)
            {
                walkers[lastEngagedWalker].BeginRespawn();
                walkers[lastEngagedWalker].AssignHuman(game.CreateHumanPreview(lastEngagedWalker));
            }
            lastEngagedWalker = -1;
            markedWalker = -1;
        }
        lastResolvedCount = state.encountersResolved;
        bool rosterOpen = rosterOverlay != null && rosterOverlay.gameObject.activeSelf;
        bool outcomeOpen = IsOutcomeVisible;
        bool confrontationOpen = IsConfrontationVisible || IsHunterEncounterVisible;
        player.SetEncounterActive(engaged || parting || rosterOpen || outcomeOpen || confrontationOpen);
        for (int i = 0; i < walkers.Length; i++)
        {
            if (walkers[i] != null)
            {
                // Keep all three roots for the animation bootstrap. Only one person waits here.
                walkers[i].gameObject.SetActive(!guided || (i == 0 && !parting));
                walkers[i].SetState(engaged && person.appearanceIndex == i,
                    guided || engaged || rosterOpen || outcomeOpen || confrontationOpen ||
                    (game.HuntersAlerted && !walkers[i].IsFleeing));
                walkers[i].SetMarked(!engaged && markedWalker == i);
            }
        }
        if (!guided) UpdateNearbyHint(game, engaged);
        if (engaged)
        {
            MourneveilSanctuary.Letter pledge = MourneveilSanctuary.PossiblePledge(state);
            releaseCaption.text = pledge == null ? "LET THEM GO" :
                "LET THEM GO\nRowen covers half for " + pledge.Name;
        }
        leaveButton.interactable = engaged && !game.HuntersAlerted;
        smallButton.interactable = engaged && !game.HuntersAlerted;
        eraseButton.interactable = engaged && !game.HuntersAlerted;
        drainButton.interactable = engaged && !game.HuntersAlerted;
        turnButton.interactable = engaged && !game.HuntersAlerted && state.soulIntegrity >= game.TurnCost;
        layLowButton.interactable = state.suspicion > 0 && !engaged &&
            !IsOutcomeVisible && !IsConfrontationVisible && !IsHunterEncounterVisible && game.LayLowCooldown <= 0f;
        layLowButtonLabel.text = game.LayLowCooldown > 0f
            ? "LAY LOW (" + Mathf.CeilToInt(game.LayLowCooldown) + "s)"
            : "LAY LOW (-25)";

        int allies = state.followers == null ? 0 : state.followers.Count;
        networkText.text = "BLOOD / SEC   +" + game.BloodPerSecond.ToString("0.00") +
            "\nSUPPLY ROUTES   LV " + state.supplyNetworkLevel;
        allyText.text = "VAMPIRES   " + allies +
            "\nH " + game.CountRole(ParkFollowerRole.Hunter) +
            "   S " + game.CountRole(ParkFollowerRole.Spy) +
            "   R " + game.CountRole(ParkFollowerRole.Scholar) +
            "   G " + game.CountRole(ParkFollowerRole.Guardian);

        int activeOrders = 0;
        long earliestFinish = long.MaxValue;
        long nowUtc = DateTime.UtcNow.Ticks;
        if (state.nightOrders != null)
        {
            foreach (MourneveilNightOrder order in state.nightOrders)
            {
                if (order == null || order.finishUtcTicks <= nowUtc) continue;
                activeOrders++;
                if (order.finishUtcTicks < earliestFinish)
                    earliestFinish = order.finishUtcTicks;
            }
        }
        dynastyOrdersText.text = activeOrders == 0
            ? "NIGHT ORDERS   NONE ACTIVE\nSend an ally from the hall."
            : "NIGHT ORDERS   " + activeOrders + " ACTIVE\nNEXT RETURN   " +
              FormatDynastyTime(earliestFinish - nowUtc);
        warningText.text = "SUSPICION   " + state.suspicion.ToString("0") + "%" +
            (game.HuntersAlerted ? "   |   HUNTERS ALERT!" : "   |   Stay discreet.");
        resultText.text = !string.IsNullOrEmpty(state.lastNightOrderReport)
            ? "LAST ORDER: " + state.lastNightOrderReport
            : MourneveilSanctuary.Resident(state, MourneveilSanctuary.Silas) == null ||
              MourneveilSanctuary.Resident(state, MourneveilSanctuary.Iva) == null
                ? "Open LETTERS in the hall to invite allies."
                : "Open NIGHT ORDERS in the hall to send allies.";

        if (dynastyCastleButton != null)
            dynastyCastleButton.interactable = !engaged && !IsOutcomeVisible &&
                !IsConfrontationVisible && !IsHunterEncounterVisible && GetComponent<MourneveilCastleHub>() != null;
        encounterHintText.text = engaged
            ? "Take +" + (person.bloodYield + (state.currentEncounterAmbush ?
                  Mathf.CeilToInt(person.bloodYield * 0.25f) : 0)) +
              " Blood | Erase +" + (Mathf.Max(3, person.bloodYield - 5) +
                  (state.currentEncounterAmbush ? 3 : 0)) +
              " | Drain +" + (person.bloodYield * 3) + " | Turn costs " +
              game.TurnCost.ToString("0") + " Soul." +
              (state.currentEncounterAmbush ? "  UNDETECTED BONUS!"
                  : state.currentEncounterMesmerized ? "  MESMERIZED: QUIETER FEEDING!" : "")
            : "Approach quietly for a stealth reward. Intelligent NPCs detect you sooner.";
        bool simple = state.simpleHuntMenu;
        moreActions.gameObject.SetActive(simple);
        eraseButton.gameObject.SetActive(!simple);
        drainButton.gameObject.SetActive(!simple);
        turnButton.gameObject.SetActive(!simple);
        // Keep More Actions away from all newly revealed buttons.
        ((RectTransform)smallButton.transform).anchoredPosition = new Vector2(23f, simple ? -184f : -116f);
        if (simple && engaged)
        {
            encounterStatsText.text = state.currentEncounterAmbush ? "You reached them unseen."
                : state.currentEncounterMesmerized ? "Their eyes have gone still." : "They know you're here.";
            encounterHintText.text = "Take +" + MourneveilFirstNight.SmallYield(person, state.currentEncounterAmbush) +
                " Blood at the cost of 1 Humanity and some Suspicion. More Actions reveals the full menu.";
        }
        // Hunt outcomes are displayed by the separate Hunt Result popup.
        if (rosterOpen) RefreshRoster(game);
    }

    // --------- v0.5.1: readable encounter outcomes ---------
    private void BuildOutcomePopup(RectTransform root)
    {
        outcomeOverlay = NewRect("Hunt Result Overlay", root);
        Stretch(outcomeOverlay);

        Image shade = AddImage("Hunt Result Backdrop", outcomeOverlay,
            new Color(0.012f, 0.004f, 0.016f, 0.86f));
        Stretch(shade.rectTransform);
        shade.raycastTarget = true; // Prevent interaction with controls behind the result.

        RectTransform surface = Frame("Hunt Result Frame", outcomeOverlay,
            425f, 302f, 1070f, 470f);
        TMP_Text kicker = AddText("Result Kicker", surface, "MOURNEVEIL   /   THE FIRST HUNT",
            19, muted, TextAlignmentOptions.Left);
        Place(kicker.rectTransform, 48f, 30f, 940f, 35f);

        outcomeHeadingText = AddText("Hunt Result Heading", surface, "THE HUNT IS OVER",
            42, ivory, TextAlignmentOptions.Left);
        Place(outcomeHeadingText.rectTransform, 48f, 90f, 975f, 65f);
        outcomeHeadingText.fontStyle = FontStyles.Bold;

        outcomeBodyText = AddText("Hunt Result Details", surface, "",
            27, ivory, TextAlignmentOptions.TopLeft);
        Place(outcomeBodyText.rectTransform, 48f, 184f, 970f, 130f);
        outcomeBodyText.textWrappingMode = TextWrappingModes.Normal;
        outcomeBodyText.overflowMode = TextOverflowModes.Overflow;

        MakeButton(surface, "RETURN TO PARK", 340f, 350f, 390f, 80f, CloseOutcomePopup);
        outcomeOverlay.gameObject.SetActive(false);
    }

    private void ShowOutcomePopup(string message)
    {
        if (outcomeOverlay == null) return;
        string text = string.IsNullOrWhiteSpace(message)
            ? "The encounter has ended." : message;
        bool success = text.StartsWith("Turning succeeded!", StringComparison.OrdinalIgnoreCase);
        bool failure = text.StartsWith("Turning failed.", StringComparison.OrdinalIgnoreCase);

        bool pledge = text.StartsWith("Rowen: ", StringComparison.Ordinal);
        outcomeHeadingText.text = pledge ? "A PROMISE FROM ROWEN"
            : success ? "A NEW VAMPIRE AWAKENS"
            : failure ? "THE TURNING HAS FAILED" : "THE HUNT IS OVER";
        outcomeHeadingText.color = success
            ? new Color(0.91f, 0.79f, 0.67f)
            : failure ? new Color(1f, 0.54f, 0.59f) : ivory;
        outcomeBodyText.text = text;
        outcomeBodyText.fontSize = pledge ? 24f : 27f;
        outcomeOverlay.gameObject.SetActive(true);
    }

    private void CloseOutcomePopup()
    {
        if (outcomeOverlay != null) outcomeOverlay.gameObject.SetActive(false);
        if (gameRef != null) Refresh(gameRef);
    }

    private void BuildHunterEncounterOverlay(RectTransform root)
    {
        hunterEncounterOverlay = NewRect("Hunter Encounter Overlay", root);
        Stretch(hunterEncounterOverlay);
        Image shade = AddImage("Hunter Encounter Shade", hunterEncounterOverlay,
            new Color(0.012f, 0.004f, 0.016f, 0.84f));
        Stretch(shade.rectTransform);
        shade.raycastTarget = true;
        RectTransform surface = Frame("Hunter Encounter Frame", hunterEncounterOverlay, 355, 195, 1210, 690);
        hunterHeading = AddText("Hunter Heading", surface, "FACE TO FACE", 44, ivory, TextAlignmentOptions.Left);
        hunterHeading.fontStyle = FontStyles.Bold;
        Place(hunterHeading.rectTransform, 45, 28, 1120, 65);
        hunterBody = AddText("Hunter Text", surface, "", 27, ivory, TextAlignmentOptions.TopLeft);
        Place(hunterBody.rectTransform, 45, 102, 1120, 138);

        hunterBreakAwayButton = MakeButton(surface, "BREAK AWAY", 45, 260, 340, 66,
            () => ChooseHunterAction(MourneveilHunter.EscapeChoice.BreakAway));
        hunterBreakAwayDetails = AddText("Break Away Details", surface, "", 23, muted, TextAlignmentOptions.TopLeft);
        Place(hunterBreakAwayDetails.rectTransform, 410, 258, 750, 81);
        hunterMesmerizeButton = MakeButton(surface, "MESMERIZE", 45, 376, 340, 66,
            () => ChooseHunterAction(MourneveilHunter.EscapeChoice.Mesmerize));
        hunterMesmerizeDetails = AddText("Mesmerize Details", surface, "", 23, muted, TextAlignmentOptions.TopLeft);
        Place(hunterMesmerizeDetails.rectTransform, 410, 360, 750, 115);
        hunterYieldButton = MakeButton(surface, "ACCEPT THE LOSS", 45, 494, 340, 66,
            () => ChooseHunterAction(MourneveilHunter.EscapeChoice.Yield));
        hunterYieldDetails = AddText("Yield Details", surface, "", 23, muted, TextAlignmentOptions.TopLeft);
        Place(hunterYieldDetails.rectTransform, 410, 492, 750, 90);
        hunterContinueButton = MakeButton(surface, "RETURN TO PARK", 365, 550, 480, 70, CloseHunterEncounter);
        hunterEncounterOverlay.gameObject.SetActive(false);
    }

    public bool TryOpenHunterEncounter(MourneveilHunter hunter, int breakAwayChance, int mesmerizeChance)
    {
        if (!built || !isActiveAndEnabled || hunter == null || hunterEncounterOverlay == null ||
            gameRef == null || gameRef.State.currentHuman != null || player == null ||
            player.EncounterActive || IsHunterEncounterVisible || IsConfrontationVisible ||
            IsOutcomeVisible || (rosterOverlay != null && rosterOverlay.gameObject.activeSelf)) return false;

        encounterHunter = hunter;
        hunterResultPending = false;
        hunterHeading.text = "FACE TO FACE";
        hunterBody.text = "The hunter corners Lucien. How will he escape?\nLosses shown below are maximum amounts; resources cannot drop below zero." ;
        string penalty = "Blood -" + hunter.CaptureBloodPenalty.ToString("0.#") +
            "  |  Suspicion +" + hunter.CaptureSuspicionPenalty.ToString("0.#");
        hunterBreakAwayDetails.text = breakAwayChance + "% escape chance. Success: Suspicion +" +
            MourneveilHunter.BreakAwaySuspicion.ToString("0") + ".\nFailure: Blood -" + (hunter.CaptureBloodPenalty + MourneveilHunter.BreakAwayExtraBloodLoss).ToString("0.#") +
            "  |  Suspicion +" + hunter.CaptureSuspicionPenalty.ToString("0.#") + ".";
        hunterMesmerizeDetails.text = mesmerizeChance + "% escape chance. Costs " +
            MourneveilHunter.MesmerismCost.ToString("0") + " Soul regardless of outcome.\nSuccess: Suspicion " +
            MourneveilHunter.MesmerismSuspicion.ToString("0") + ". Failure: " + penalty + ".";
        hunterYieldDetails.text = "Guaranteed capture penalty: " + penalty +
            ".\nNo Soul cost. You escape afterwards.";
        SetHunterChoiceVisibility(true);
        hunterMesmerizeButton.interactable = gameRef.State.soulIntegrity >= MourneveilHunter.MesmerismCost;
        if (!hunterMesmerizeButton.interactable)
            hunterMesmerizeDetails.text += "\nNot enough Soul.";
        hunterContinueButton.gameObject.SetActive(false);
        hunterEncounterOverlay.SetAsLastSibling();
        hunterEncounterOverlay.gameObject.SetActive(true);
        Refresh(gameRef); // Lock movement, NPCs, background actions and hotkeys immediately.
        return true;
    }

    private void SetHunterChoiceVisibility(bool visible)
    {
        hunterBreakAwayButton.gameObject.SetActive(visible);
        hunterMesmerizeButton.gameObject.SetActive(visible);
        hunterYieldButton.gameObject.SetActive(visible);
        hunterBreakAwayDetails.gameObject.SetActive(visible);
        hunterMesmerizeDetails.gameObject.SetActive(visible);
        hunterYieldDetails.gameObject.SetActive(visible);
    }

    private void ChooseHunterAction(MourneveilHunter.EscapeChoice choice)
    {
        if (!IsHunterEncounterVisible || hunterResultPending || encounterHunter == null) return;
        // Set the lock before the model commits and calls Refresh.
        hunterResultPending = true;
        if (!encounterHunter.ResolveEncounter(choice, out bool escaped, out string result))
        {
            hunterResultPending = false;
            return;
        }
        hunterHeading.text = escaped ? "LOST IN THE FOG" : "THE PRICE OF SURVIVAL";
        hunterBody.text = result;
        SetHunterChoiceVisibility(false);
        hunterContinueButton.gameObject.SetActive(true);
    }

    private void CloseHunterEncounter()
    {
        if (!hunterResultPending || !IsHunterEncounterVisible) return;
        if (encounterHunter != null) encounterHunter.FinishEncounter();
        encounterHunter = null;
        hunterResultPending = false;
        hunterEncounterOverlay.gameObject.SetActive(false);
        Refresh(gameRef);
    }

    // --------- v0.6: confrontations with a readable, manual result ---------
    private void BuildConfrontationOverlay(RectTransform root)
    {
        confrontationOverlay = NewRect("Confrontation Overlay", root);
        Stretch(confrontationOverlay);
        Image shade = AddImage("Confrontation Shade", confrontationOverlay,
            new Color(0.014f, 0.004f, 0.017f, 0.89f));
        Stretch(shade.rectTransform);
        shade.raycastTarget = true;

        RectTransform surface = Frame("Confrontation Frame", confrontationOverlay,
            390f, 233f, 1140f, 620f);
        TMP_Text smallTitle = AddText("Kicker", surface,
            "MOURNEVEIL   /   THE ART OF HUNTING", 19, muted, TextAlignmentOptions.Left);
        Place(smallTitle.rectTransform, 40f, 26f, 1050f, 35f);
        confrontationHeadingText = AddText("Confrontation Title", surface,
            "THE STRANGER STANDS THEIR GROUND", 38, ivory, TextAlignmentOptions.Left);
        Place(confrontationHeadingText.rectTransform, 40f, 76f, 1050f, 65f);
        confrontationBodyText = AddText("Confrontation Description", surface, "",
            24, ivory, TextAlignmentOptions.TopLeft);
        Place(confrontationBodyText.rectTransform, 40f, 163f, 1055f, 143f);
        confrontationBodyText.textWrappingMode = TextWrappingModes.Normal;

        confrontationChoiceButtons[0] = MakeButton(surface, "OVERPOWER", 42f, 324f, 506f, 79f,
            () => ApplyConfrontationChoice(ConfrontChoice.Overpower));
        confrontationChoiceButtons[1] = MakeButton(surface, "INTIMIDATE", 590f, 324f, 506f, 79f,
            () => ApplyConfrontationChoice(ConfrontChoice.Intimidate));
        confrontationChoiceButtons[2] = MakeButton(surface, "MESMERIZE (-6 SOUL)", 42f, 428f, 506f, 79f,
            () => ApplyConfrontationChoice(ConfrontChoice.Mesmerize));
        confrontationChoiceButtons[3] = MakeButton(surface, "BACK OFF", 590f, 428f, 506f, 79f,
            () => ApplyConfrontationChoice(ConfrontChoice.BackOff));
        confrontationContinueButton = MakeButton(surface, "CONTINUE", 352f, 420f, 438f, 87f,
            ContinueConfrontation);
        confrontationContinueButton.gameObject.SetActive(false);
        confrontationOverlay.gameObject.SetActive(false);
    }

    private float ConfrontationChance(ConfrontChoice action, ParkHuman person)
    {
        if (person == null || gameRef == null) return 0f;
        ParkProgress s = gameRef.State;
        float chance;
        switch (action)
        {
            case ConfrontChoice.Overpower:
                chance = 78f + s.soulIntegrity * 0.16f - person.strength * 0.62f -
                         person.willpower * 0.12f;
                break;
            case ConfrontChoice.Intimidate:
                chance = 40f + (100f - s.humanity) * 0.33f + person.fear * 0.28f -
                         person.willpower * 0.32f;
                break;
            case ConfrontChoice.Mesmerize:
                chance = 52f + s.soulIntegrity * 0.25f +
                         Mathf.Min(12f, gameRef.CountRole(ParkFollowerRole.Scholar) * 2f) -
                         person.willpower * 0.55f;
                break;
            default: return 100f;
        }
        return Mathf.Clamp(chance, 12f, 92f);
    }

    private void OpenConfrontation(MourneveilParkWalker target)
    {
        if (gameRef == null || target == null || !target.IsConfronting ||
            IsOutcomeVisible || IsConfrontationVisible || IsHunterEncounterVisible || gameRef.HuntersAlerted) return;
        confrontationTarget = target;
        confrontationResultPending = false;
        confrontationSucceeded = false;
        confrontationMesmerized = false;
        confrontationBackingOff = false;
        confrontationMethod = "";
        ParkHuman h = target.Human;
        confrontationHeadingText.text = "THE STRANGER STANDS THEIR GROUND";
        confrontationBodyText.text = h.title + " refuses to flee. They have seen Lucien." +
            "\nStrength " + h.strength + "   /   Fear " + h.fear +
            "   /   Willpower " + h.willpower + "\n\nChoose your approach:" +
            "   Overpower " + ConfrontationChance(ConfrontChoice.Overpower, h).ToString("0") + "%" +
            "   |   Intimidate " + ConfrontationChance(ConfrontChoice.Intimidate, h).ToString("0") + "%" +
            "   |   Mesmerize " + ConfrontationChance(ConfrontChoice.Mesmerize, h).ToString("0") + "%";
        for (int i = 0; i < confrontationChoiceButtons.Length; i++)
        {
            confrontationChoiceButtons[i].gameObject.SetActive(true);
            confrontationChoiceButtons[i].interactable =
                i != (int)ConfrontChoice.Mesmerize || gameRef.State.soulIntegrity >= MesmerizeSoulCost;
        }
        confrontationContinueButton.gameObject.SetActive(false);
        confrontationOverlay.gameObject.SetActive(true);
        Refresh(gameRef); // Freeze player and walkers, but keep Blood/sec ticking.
    }

    private void ApplyConfrontationChoice(ConfrontChoice choice)
    {
        if (!IsConfrontationVisible || confrontationResultPending ||
            confrontationTarget == null || gameRef == null) return;
        ParkHuman person = confrontationTarget.Human;
        if (person == null) return;
        confrontationBackingOff = choice == ConfrontChoice.BackOff;
        confrontationMesmerized = choice == ConfrontChoice.Mesmerize;
        confrontationMethod = choice.ToString().ToUpperInvariant();

        if (confrontationBackingOff)
        {
            confrontationSucceeded = false;
            confrontationHeadingText.text = "YOU WITHDRAW INTO THE NIGHT";
            confrontationBodyText.text = "Lucien chooses not to force the encounter." +
                "\nThe stranger leaves. No additional Suspicion is raised.";
            gameRef.ReportConfrontationBackOff(person);
        }
        else
        {
            // Roll against the displayed odds, before Mesmerism spends Soul.
            float chance = ConfrontationChance(choice, person);
            if (choice == ConfrontChoice.Mesmerize &&
                !gameRef.SpendSoulForMesmerize(MesmerizeSoulCost)) return;
            confrontationSucceeded = UnityEngine.Random.value * 100f < chance;
            if (confrontationSucceeded)
            {
                confrontationHeadingText.text = "THE STRANGER YIELDS";
                confrontationBodyText.text = choice == ConfrontChoice.Mesmerize
                    ? "Mesmerism succeeds. The stranger's gaze becomes distant." +
                      "\nFeeding will be quieter and turning receives +6% chance."
                    : confrontationMethod + " succeeds. The stranger is subdued." +
                      "\nYou may now choose how Lucien feeds or whether to turn them.";
            }
            else
            {
                float penalty = choice == ConfrontChoice.Overpower ? 8f
                    : choice == ConfrontChoice.Intimidate ? 6f : 11f;
                confrontationHeadingText.text = "THEY BREAK FREE";
                confrontationBodyText.text = confrontationMethod + " failed." +
                    "\nThe stranger breaks away and will flee toward the park exit." +
                    "\nSuspicion rises now, with more risk if they escape.";
                gameRef.ReportConfrontationFailure(person, confrontationMethod, penalty);
            }
        }

        confrontationResultPending = true;
        for (int i = 0; i < confrontationChoiceButtons.Length; i++)
            confrontationChoiceButtons[i].gameObject.SetActive(false);
        confrontationContinueButton.GetComponentInChildren<TextMeshProUGUI>(true).text =
            confrontationSucceeded ? "CONTINUE TO HUNT" : "RETURN TO PARK";
        confrontationContinueButton.gameObject.SetActive(true);
        Refresh(gameRef);
    }

    private void ContinueConfrontation()
    {
        if (!confrontationResultPending || gameRef == null) return;
        MourneveilParkWalker target = confrontationTarget;
        bool success = confrontationSucceeded;
        bool mesmerized = confrontationMesmerized;
        bool backedOff = confrontationBackingOff;
        string method = confrontationMethod;
        confrontationOverlay.gameObject.SetActive(false);
        confrontationTarget = null;
        confrontationResultPending = false;
        if (target == null) { Refresh(gameRef); return; }
        if (success && !gameRef.HuntersAlerted)
        {
            target.ResolveConfrontation();
            markedWalker = -1;
            gameRef.BeginConfrontedHunt(target.Human, method, mesmerized);
        }
        else
        {
            // NPC will run visibly toward a park exit AFTER the player has read
            // the result. BACK OFF carries no additional witness-escape penalty.
            target.BeginFlightAfterConfrontation(!backedOff);
            pinnedOutcomeMessage = null;
            Refresh(gameRef);
        }
    }

    // --------- v0.5: Dynasty management screen ---------
    private void BuildDynastyRoster(RectTransform root)
    {
        rosterOverlay = NewRect("Dynasty Management Overlay", root);
        Stretch(rosterOverlay);
        Image shade = AddImage("Modal Backdrop", rosterOverlay, new Color(0.015f, 0.004f, 0.016f, 0.97f));
        Stretch(shade.rectTransform);
        shade.raycastTarget = true; // Block clicks on the hunting UI behind the modal.

        RectTransform surface = Frame("Dynasty Roster Frame", rosterOverlay, 265, 98, 1390, 866);
        TMP_Text heading = AddText("Dynasty Header", surface,
            "THE VAMPIRE DYNASTY", 35, ivory, TextAlignmentOptions.Left);
        Place(heading.rectTransform, 34, 19, 740, 50);
        rosterCounter = AddText("Roster Count", surface, "", 21, muted, TextAlignmentOptions.Left);
        Place(rosterCounter.rectTransform, 37, 69, 810, 33);
        MakeButton(surface, "CLOSE   X", 1134, 22, 222, 55, CloseRoster);

        RectTransform listPanel = Frame("Vampire Roster", surface, 30, 117, 610, 708);
        TMP_Text leftLabel = AddText("Roster Label", listPanel, "YOUR VAMPIRES", 23, ivory,
            TextAlignmentOptions.Left);
        Place(leftLabel.rectTransform, 15, 12, 570, 35);

        RectTransform scrollHost = NewRect("Roster ScrollRect", listPanel);
        Place(scrollHost, 12, 58, 586, 632);
        ScrollRect scroller = scrollHost.gameObject.AddComponent<ScrollRect>();
        scroller.horizontal = false;
        scroller.vertical = true;
        scroller.movementType = ScrollRect.MovementType.Clamped;
        scroller.scrollSensitivity = 38f;

        RectTransform viewport = NewRect("Viewport", scrollHost);
        Stretch(viewport);
        Image viewportImage = AddImage("Viewport Click Target", viewport, new Color(0.09f, 0.04f, 0.08f, 0.02f));
        Stretch(viewportImage.rectTransform);
        viewportImage.raycastTarget = true;
        viewport.gameObject.AddComponent<RectMask2D>();

        rosterListContent = NewRect("Roster Items", viewport);
        rosterListContent.anchorMin = new Vector2(0f, 1f);
        rosterListContent.anchorMax = new Vector2(1f, 1f);
        rosterListContent.pivot = new Vector2(0.5f, 1f);
        rosterListContent.anchoredPosition = Vector2.zero;
        rosterListContent.sizeDelta = Vector2.zero;
        VerticalLayoutGroup layout = rosterListContent.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(8, 8, 10, 10);
        layout.spacing = 9f;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlHeight = true;
        layout.childControlWidth = true;
        layout.childForceExpandHeight = false;
        layout.childForceExpandWidth = true;
        ContentSizeFitter fitter = rosterListContent.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroller.viewport = viewport;
        scroller.content = rosterListContent;

        RectTransform details = Frame("Selected Vampire", surface, 662, 117, 697, 708);
        rosterName = AddText("Selected Name", details, "", 31, ivory, TextAlignmentOptions.Left);
        Place(rosterName.rectTransform, 20, 12, 648, 49);
        Image portraitBackground = AddImage("Portrait Background", details, new Color(0.22f, 0.09f, 0.14f));
        Place(portraitBackground.rectTransform, 20, 80, 192, 290);
        rosterPortrait = AddImage("Vampire Portrait", details, Color.white);
        Place(rosterPortrait.rectTransform, 25, 85, 182, 280);
        rosterPortrait.preserveAspect = true;
        rosterStats = AddText("Vampire Attributes", details, "", 21, ivory,
            TextAlignmentOptions.TopLeft);
        Place(rosterStats.rectTransform, 236, 83, 432, 285);
        rosterEmptyHint = AddText("Empty Portrait Hint", details, "", 19, muted,
            TextAlignmentOptions.Center);
        Place(rosterEmptyHint.rectTransform, 34, 154, 163, 100);

        TMP_Text rolesHeader = AddText("Role Assignment Header", details,
            "ASSIGN A ROLE", 26, ivory, TextAlignmentOptions.Left);
        Place(rolesHeader.rectTransform, 20, 393, 625, 43);
        string[] names = { "HUNTER   /   BLOOD", "SPY   /   SECRECY",
                           "SCHOLAR   /   RESEARCH", "GUARDIAN   /   PROTECTION" };
        for (int i = 0; i < roleButtons.Length; i++)
        {
            ParkFollowerRole choice = (ParkFollowerRole)i;
            float x = i % 2 == 0 ? 20f : 356f;
            float y = i < 2 ? 448f : 526f;
            roleButtons[i] = MakeButton(details, names[i], x, y, 319f, 64f,
                () => AssignSelectedRole(choice));
        }
        rosterRoleInfo = AddText("Role Description", details, "", 19, muted,
            TextAlignmentOptions.TopLeft);
        Place(rosterRoleInfo.rectTransform, 20, 619, 648, 82);
        rosterOverlay.gameObject.SetActive(false);
    }

    private void OpenRoster()
    {
        if (gameRef == null || gameRef.State.currentHuman != null || IsOutcomeVisible ||
            IsConfrontationVisible || IsHunterEncounterVisible ||
            gameRef.State.followers == null || gameRef.State.followers.Count == 0) return;
        if (selectedFollowerId < 0 || gameRef.GetFollower(selectedFollowerId) == null)
            selectedFollowerId = gameRef.State.followers[0].id;
        rosterDirty = true;
        rosterOverlay.gameObject.SetActive(true);
        Refresh(gameRef);
    }

    private void CloseRoster()
    {
        if (rosterOverlay != null) rosterOverlay.gameObject.SetActive(false);
        if (gameRef != null) Refresh(gameRef);
    }

    private void SelectFollower(int id)
    {
        selectedFollowerId = id;
        rosterDirty = true;
        if (gameRef != null) RefreshRoster(gameRef);
    }

    private void AssignSelectedRole(ParkFollowerRole role)
    {
        if (gameRef == null) return;
        if (gameRef.AssignFollowerRole(selectedFollowerId, role))
        {
            rosterDirty = true;
            RefreshRoster(gameRef);
        }
    }

    private void RefreshRoster(MourneveilParkGame game)
    {
        List<ParkFollower> followers = game.State.followers;
        int count = followers == null ? 0 : followers.Count;
        if (rosterCounter != null) rosterCounter.text = count + " VAMPIRE" + (count == 1 ? "" : "S") +
            "  /  Train a new role for " + game.RoleCost + " Blood.";
        if (count == 0)
        {
            rosterName.text = "NO VAMPIRES YET";
            rosterStats.text = "Turn a human in the park to start your dynasty.";
            rosterRoleInfo.text = "";
            rosterPortrait.enabled = false;
            rosterEmptyHint.text = "?";
            foreach (Button roleButton in roleButtons) roleButton.interactable = false;
            return;
        }
        if (game.GetFollower(selectedFollowerId) == null)
        {
            selectedFollowerId = followers[0].id;
            rosterDirty = true;
        }
        if (rosterDirty || count != rosterCachedCount)
        {
            RebuildRosterRows(followers);
            rosterCachedCount = count;
            rosterDirty = false;
        }
        ParkFollower chosen = game.GetFollower(selectedFollowerId);
        if (chosen == null) return;
        rosterName.text = "#" + chosen.id + "   " + chosen.title.ToUpperInvariant();
        rosterStats.text =
            "CURRENT ROLE: " + chosen.role.ToString().ToUpperInvariant() + "\n\n" +
            "Strength       " + chosen.strength + "\n" +
            "Intelligence   " + chosen.intelligence + "\n" +
            "Stealth          " + chosen.stealth + "\n" +
            "Willpower      " + chosen.willpower + "\n" +
            "Fear              " + chosen.fear + "\n\n" +
            "Hunter base: +" + chosen.bloodPerSecond.ToString("0.00") + " Blood/sec";
        Sprite portrait = SpriteForAppearance(chosen.appearanceIndex);
        rosterPortrait.sprite = portrait;
        rosterPortrait.enabled = portrait != null;
        rosterEmptyHint.text = portrait != null ? "" : "VAMPIRE\n#" + chosen.id;
        for (int i = 0; i < roleButtons.Length; i++)
        {
            ParkFollowerRole role = (ParkFollowerRole)i;
            roleButtons[i].interactable = game.CanAssignRole(selectedFollowerId, role);
            Image img = roleButtons[i].GetComponent<Image>();
            if (img != null)
                img.color = chosen.role == role
                    ? new Color(0.48f, 0.18f, 0.21f, 1f)
                    : new Color(0.32f, 0.065f, 0.13f, 0.97f);
        }
        rosterRoleInfo.text = chosen.role == ParkFollowerRole.Hunter
            ? "HUNTER: Produces +" + chosen.bloodPerSecond.ToString("0.00") +
              " Blood/sec, boosted by Scholars."
            : chosen.role == ParkFollowerRole.Spy
                ? "SPY: Speeds up passive Suspicion decay. Extra decay: " +
                  game.SpySuspicionDecay.ToString("0.00") + "/sec (all Spies)."
                : chosen.role == ParkFollowerRole.Scholar
                    ? "SCHOLAR: Boosts all Blood/sec (+" +
                      (game.ScholarBonus * 100f).ToString("0") +
                      "% total) and improves Turning Chance."
                    : "GUARDIAN: Reduces Suspicion gains by " +
                      (game.GuardianProtection * 100f).ToString("0") + "% (all Guardians).";
        rosterRoleInfo.text += "\nRole changes cost " + game.RoleCost + " Blood. The current role is highlighted.";
    }

    private Sprite SpriteForAppearance(int index)
    {
        if (index == 0) return studentSprite;
        if (index == 1) return guardSprite;
        return wandererSprite;
    }

    private void RebuildRosterRows(List<ParkFollower> followers)
    {
        for (int i = rosterListContent.childCount - 1; i >= 0; i--)
            Destroy(rosterListContent.GetChild(i).gameObject);
        foreach (ParkFollower ally in followers)
        {
            if (ally == null) continue;
            int id = ally.id; // Stable identity, not a list index.
            RectTransform row = NewRect("Vampire #" + id, rosterListContent);
            LayoutElement size = row.gameObject.AddComponent<LayoutElement>();
            size.preferredHeight = 78f;
            Image background = row.gameObject.AddComponent<Image>();
            background.color = id == selectedFollowerId
                ? new Color(0.41f, 0.13f, 0.20f, 1f)
                : new Color(0.16f, 0.075f, 0.12f, 1f);
            Button button = row.gameObject.AddComponent<Button>();
            button.onClick.AddListener(() => SelectFollower(id));
            TMP_Text label = AddText("Name and Role", row,
                "#" + id + "  " + ally.title + "\n" + ally.role.ToString().ToUpperInvariant(),
                20, ivory, TextAlignmentOptions.Left);
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = new Vector2(16f, 5f);
            label.rectTransform.offsetMax = new Vector2(-12f, -5f);
        }
    }

    private MourneveilParkWalker CreateWalker(RectTransform parent, Sprite sprite, int index,
        ParkHuman human, float centerX, float bottomY, float speed,
        Action onClick, MourneveilParkPlayer controller)
    {
        RectTransform rect = NewRect("Passerby_" + (index + 1), parent);
        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(centerX, bottomY);
        rect.sizeDelta = new Vector2(98, 175);
        Image graphic = rect.gameObject.AddComponent<Image>();
        graphic.sprite = sprite;
        graphic.preserveAspect = sprite != null;
        graphic.color = sprite == null ? new Color(0.18f, 0.09f, 0.15f, 0.94f) : Color.white;
        Button button = rect.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(() => onClick());
        if (sprite == null)
        {
            TMP_Text fallback = AddText("PLACEHOLDER", rect, "?", 50, ivory, TextAlignmentOptions.Center);
            Stretch(fallback.rectTransform);
        }
        TMP_Text hover = AddText("Hover Label", rect, "STALK", 17, ivory, TextAlignmentOptions.Center);
        RectTransform hoverRect = hover.rectTransform;
        hoverRect.anchorMin = new Vector2(0.5f, 0f);
        hoverRect.anchorMax = new Vector2(0.5f, 0f);
        hoverRect.pivot = new Vector2(0.5f, 0f);
        hoverRect.anchoredPosition = new Vector2(0, 175);
        hoverRect.sizeDelta = new Vector2(122, 22);
        // NPC's per-person awareness meter (appears only when Lucien is noticed).
        Image meterBg = AddImage("Awareness Track", rect, new Color(0.10f, 0.035f, 0.065f, 0.88f));
        meterBg.rectTransform.anchorMin = new Vector2(0.5f, 0f);
        meterBg.rectTransform.anchorMax = new Vector2(0.5f, 0f);
        meterBg.rectTransform.pivot = new Vector2(0.5f, 0f);
        meterBg.rectTransform.anchoredPosition = new Vector2(0f, 206f);
        meterBg.rectTransform.sizeDelta = new Vector2(112f, 10f);
        Image meter = AddImage("Awareness Fill", meterBg.rectTransform, new Color(0.95f, 0.65f, 0.35f));
        meter.rectTransform.anchorMin = new Vector2(0f, 0f);
        meter.rectTransform.anchorMax = new Vector2(0f, 1f);
        meter.rectTransform.offsetMin = Vector2.zero;
        meter.rectTransform.offsetMax = Vector2.zero;
        TMP_Text meterLabel = AddText("Awareness Label", rect, "AWARENESS", 13, ivory, TextAlignmentOptions.Center);
        meterLabel.rectTransform.anchorMin = new Vector2(0.5f, 0f);
        meterLabel.rectTransform.anchorMax = new Vector2(0.5f, 0f);
        meterLabel.rectTransform.pivot = new Vector2(0.5f, 0f);
        meterLabel.rectTransform.anchoredPosition = new Vector2(0f, 218f);
        meterLabel.rectTransform.sizeDelta = new Vector2(132f, 22f);
        MourneveilParkWalker motion = rect.gameObject.AddComponent<MourneveilParkWalker>();
        motion.Initialize(graphic, button, hover, meterBg, meter, meterLabel,
            human, new Vector2(centerX, bottomY), speed, index, controller,
            OnPasserbyDetected, OnPasserbyEscaped,
            detectionDifficulty, sneakDetectionMultiplier);
        return motion;
    }

    private void Update()
    {
        if (!built || gameRef == null || player == null) return;
        UpdateDynastyHoverClose();
        AnimateReflowPanels();
        if (gameRef.FirstNightActive)
        {
            if (tutorial != null && !IsOutcomeVisible && !IsConfrontationVisible && !IsHunterEncounterVisible)
                tutorial.Guide(player, walkers[0], interactionRange);
            return; // Normal input, awareness and confrontation resume after the farewell.
        }
        if (tutorial != null)
        {
            int nearby = FindNearestAvailableWalker(out float tutorialDistance);
            tutorial.Observe(player, nearby >= 0 ? walkers[nearby] : null,
                tutorialDistance, interactionRange,
                IsOutcomeVisible || IsConfrontationVisible || IsHunterEncounterVisible ||
                (rosterOverlay != null && rosterOverlay.gameObject.activeSelf), true);
        }
        if ((rosterOverlay != null && rosterOverlay.gameObject.activeSelf) ||
            IsOutcomeVisible || IsConfrontationVisible || IsHunterEncounterVisible) return;
        if (!MourneveilParkPlayer.InteractJustPressed()) return;
        if (gameRef.State.currentHuman != null || gameRef.HuntersAlerted) return;

        int nearest = FindNearestAvailableWalker(out float distance);
        if (nearest >= 0 && distance <= interactionRange)
        {
            MourneveilParkWalker target = walkers[nearest];
            if (player.IsSprinting) target.ForceSpot(); // Running catches faster, but is conspicuous.
            if (gameRef.HuntersAlerted) return;
            markedWalker = -1;
            if (target.IsConfronting)
            {
                OpenConfrontation(target); // Strong / brave NPCs demand a real decision.
                return;
            }
            bool ambush = player.IsSneaking && target.CanAmbush;
            gameRef.FindHuman(target.Human, ambush); // Same NPC and pre-rolled stats.
        }
    }

    private void OnDisable()
    {
        if (tutorial != null) tutorial.gameObject.SetActive(false);
    }

    private void OnPasserbyDetected(MourneveilParkWalker witness)
    {
        if (witness != null && gameRef != null)
        {
            gameRef.ReportDetection(witness.Human);
            MourneveilHunter hunter = gameRef.GetComponent<MourneveilHunter>();
            if (hunter != null) hunter.ReportWitness(witness.ParkPosition);
        }
    }

    private void OnPasserbyEscaped(MourneveilParkWalker escaping)
    {
        if (escaping == null || gameRef == null) return;
        int i = Array.IndexOf(walkers, escaping);
        if (i < 0) return;
        ParkHuman person = escaping.Human;
        bool shouldReport = escaping.EscapeWillRaiseAlarm;
        escaping.BeginRespawn();
        escaping.AssignHuman(gameRef.CreateHumanPreview(i));
        if (markedWalker == i) markedWalker = -1;
        pinnedOutcomeMessage = null; // Escapes should also be visible in NIGHT LOG.
        gameRef.ReportWitnessEscape(person, shouldReport);
    }

    // Optional manual Play Mode check: makes the guard a guaranteed confronter
    // without modifying the game's save schema, economy or other NPC types.
    [ContextMenu("DEV: Prepare guard for confrontation test")]
    private void PrepareGuardForConfrontationTest()
    {
        if (!Application.isPlaying || !built || gameRef == null ||
            gameRef.State.currentHuman != null || IsOutcomeVisible ||
            IsConfrontationVisible || IsHunterEncounterVisible || gameRef.HuntersAlerted ||
            walkers[1] == null || !walkers[1].IsAvailable)
        {
            Debug.LogWarning("[Mourneveil Park] DEV test unavailable. Enter Play Mode, " +
                "finish any current hunt, reduce Suspicion below 100, and wait for the guard to respawn.");
            return;
        }
        ParkHuman person = gameRef.CreateHumanPreview(1);
        person.strength = 94;
        person.fear = 12;
        person.willpower = 62;
        walkers[1].AssignHuman(person);
        walkers[1].ForceSpot(); // Reports detection once, like ordinary gameplay.
        Debug.Log("[Mourneveil Park] Guard now confronts Lucien. Walk to them and press E.");
    }

    // Clicking a passerby just marks them: no ranged hunting shortcut.
    private void MarkWalker(int index)
    {
        if (gameRef == null || gameRef.State.currentHuman != null || gameRef.HuntersAlerted || IsOutcomeVisible || IsHunterEncounterVisible || IsConfrontationVisible) return;
        markedWalker = index;
    }

    private int FindNearestAvailableWalker(out float distance)
    {
        int bestIndex = -1;
        distance = float.PositiveInfinity;
        if (player == null) return -1;
        for (int i = 0; i < walkers.Length; i++)
        {
            MourneveilParkWalker npc = walkers[i];
            if (npc == null || !npc.IsAvailable) continue;
            float d = Vector2.Distance(player.ParkPosition, npc.ParkPosition);
            if (d < distance)
            {
                distance = d;
                bestIndex = i;
            }
        }
        return bestIndex;
    }

    private void UpdateNearbyHint(MourneveilParkGame game, bool engaged)
    {
        if (nearbyHintText == null) return;
        if (IsHunterEncounterVisible)
        {
            nearbyHintText.text = "HUNTER ENCOUNTER  /  Choose how Lucien escapes.";
            return;
        }
        if (engaged)
        {
            nearbyHintText.text = "THE HUNT  /  Choose what Lucien will do below.";
            return;
        }
        if (game.HuntersAlerted)
        {
            nearbyHintText.text = "HUNTERS ARE ALERT. Lay low before hunting again.";
            return;
        }
        int closest = FindNearestAvailableWalker(out float distance);
        if (closest < 0)
        {
            nearbyHintText.text = "The path is empty. Wait for another passerby.";
            return;
        }
        if (distance <= interactionRange)
        {
            MourneveilParkWalker npc = walkers[closest];
            nearbyHintText.text = npc.IsConfronting
                ? "[ E ]  CONFRONT THIS PERSON  /  THEY WILL RESIST"
                : npc.IsFleeing
                    ? "[ E ]  CATCH THE FLEEING WITNESS BEFORE THEY ESCAPE"
                    : player.IsSneaking && npc.CanAmbush
                        ? "[ E ]  SILENT AMBUSH  /  BONUS BLOOD + TURN CHANCE"
                        : npc.HasSpottedLucien
                            ? "[ E ]  CATCH THE WITNESS  /  THEY HAVE SPOTTED YOU"
                            : "[ E ]  INTERACT  /  HOLD CTRL FOR STEALTH BONUS";
            return;
        }
        if (markedWalker >= 0 && walkers[markedWalker] != null && walkers[markedWalker].IsAvailable)
        {
            nearbyHintText.text = "TARGET MARKED  /  Follow them and press E when close.";
            return;
        }
        nearbyHintText.text = player.IsSneaking
            ? "SNEAKING  /  Keep approaching quietly."
            : "MOVE CLOSE TO A PASSERBY  /  CTRL TO SNEAK";
    }

    private MourneveilParkPlayer CreatePlayer(RectTransform parent)
    {
        RectTransform root = NewRect("Lucien_Player", parent);
        root.anchorMin = new Vector2(0.5f, 0f);
        root.anchorMax = new Vector2(0.5f, 0f);
        root.pivot = new Vector2(0.5f, 0f);
        root.sizeDelta = new Vector2(100f, 164f);
        root.anchoredPosition = new Vector2(0f, 65f);

        Image shadow = AddImage("Player Ground Shadow", root, new Color(0.08f, 0.0f, 0.04f, 0.56f));
        shadow.rectTransform.anchorMin = new Vector2(0.5f, 0f);
        shadow.rectTransform.anchorMax = new Vector2(0.5f, 0f);
        shadow.rectTransform.pivot = new Vector2(0.5f, 0f);
        shadow.rectTransform.anchoredPosition = Vector2.zero;
        shadow.rectTransform.sizeDelta = new Vector2(90f, 13f);

        Image spriteImage = AddImage("Lucien Sprite", root, Color.white);
        spriteImage.sprite = lucienSprite;
        spriteImage.preserveAspect = true;
        spriteImage.rectTransform.anchorMin = new Vector2(0.5f, 0f);
        spriteImage.rectTransform.anchorMax = new Vector2(0.5f, 0f);
        spriteImage.rectTransform.pivot = new Vector2(0.5f, 0f);
        spriteImage.rectTransform.anchoredPosition = Vector2.zero;
        spriteImage.rectTransform.sizeDelta = new Vector2(95f, 162f);
        if (lucienSprite == null) spriteImage.color = new Color(0.16f, 0.09f, 0.18f, 1f);

        TMP_Text name = AddText("Player Label", root, "LUCIEN", 18, ivory, TextAlignmentOptions.Center);
        name.rectTransform.anchorMin = new Vector2(0.5f, 0f);
        name.rectTransform.anchorMax = new Vector2(0.5f, 0f);
        name.rectTransform.pivot = new Vector2(0.5f, 0f);
        name.rectTransform.anchoredPosition = new Vector2(0f, 163f);
        name.rectTransform.sizeDelta = new Vector2(120f, 30f);
        MourneveilParkPlayer controller = root.gameObject.AddComponent<MourneveilParkPlayer>();
        controller.Initialize(spriteImage, new Vector2(0f, 65f));
        return controller;
    }

    // -------- v0.8 UI reflow: no Editor tools, no new GameObjects in the scene. --------
    // v1.5a — hover preview and click-to-pin, without blocking the park when closed.
    private void AddDynastyHoverEvents(GameObject target, bool isTab)
    {
        EventTrigger trigger = target.AddComponent<EventTrigger>();
        EventTrigger.Entry enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        enter.callback.AddListener(data => OnDynastyPointer(true, isTab));
        trigger.triggers.Add(enter);
        EventTrigger.Entry exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
        exit.callback.AddListener(data => OnDynastyPointer(false, isTab));
        trigger.triggers.Add(exit);
    }

    private bool CanShowDynastyStatus()
    {
        return built && gameRef != null && !gameRef.FirstNightActive && gameRef.State.currentHuman == null &&
            !IsOutcomeVisible && !IsConfrontationVisible && !IsHunterEncounterVisible;
    }

    private void OnDynastyPointer(bool entered, bool isTab)
    {
        if (isTab)
        {
            dynastyPointerOverTab = entered;
            if (!entered) dynastySuppressTabHoverUntilExit = false;
        }
        else dynastyPointerOverDrawer = entered;

        if (entered)
        {
            dynastyCloseAt = -1f;
            if (isTab && dynastySuppressTabHoverUntilExit) return;
            if (CanShowDynastyStatus() && !dynastyDrawerPinned)
            {
                dynastyDrawerRequested = true;
                UpdateDynastyToggleLabel();
            }
        }
        else if (!dynastyDrawerPinned)
        {
            dynastyCloseAt = Time.unscaledTime + 0.55f;
        }
    }

    private void UpdateDynastyHoverClose()
    {
        if (dynastyDrawerPinned || !dynastyDrawerRequested || dynastyCloseAt < 0f ||
            Time.unscaledTime < dynastyCloseAt ||
            dynastyPointerOverTab || dynastyPointerOverDrawer) return;
        dynastyDrawerRequested = false;
        dynastyCloseAt = -1f;
        UpdateDynastyToggleLabel();
    }

    private void CloseDynastyStatus()
    {
        dynastyDrawerPinned = false;
        dynastyDrawerRequested = false;
        dynastyCloseAt = -1f;
        dynastySuppressTabHoverUntilExit = dynastyPointerOverTab;
        UpdateDynastyToggleLabel();
    }

    private void OpenCastleFromDynasty()
    {
        if (!CanShowDynastyStatus()) return;
        GameObject shortcut = GameObject.Find("Open Castle Shortcut");
        Button castleButton = shortcut != null ? shortcut.GetComponent<Button>() : null;
        if (castleButton == null || !castleButton.isActiveAndEnabled || !castleButton.interactable)
        {
            Debug.LogWarning("[Mourneveil Park] Castle shortcut is unavailable. " +
                "Install MourneveilCastleHub on _ParkSystems, or use H to enter the castle.");
            return;
        }
        CloseDynastyStatus();
        castleButton.onClick.Invoke(); // Reuse CastleHub's validated navigation + save.
    }

    private static string FormatDynastyTime(long remainingTicks)
    {
        int seconds = (int)Math.Min(int.MaxValue,
            Math.Max(0L, (remainingTicks + TimeSpan.TicksPerSecond - 1) /
                TimeSpan.TicksPerSecond));
        int minutes = seconds / 60;
        return minutes.ToString("00") + ":" + (seconds % 60).ToString("00");
    }

    private void ToggleDynastyDrawer()
    {
        if (!CanShowDynastyStatus()) return;
        if (dynastyDrawerPinned)
        {
            CloseDynastyStatus();
            return;
        }
        dynastyDrawerPinned = true;
        dynastyDrawerRequested = true;
        dynastyCloseAt = -1f;
        UpdateDynastyToggleLabel();
    }

    private void UpdateDynastyToggleLabel()
    {
        if (dynastyToggleLabel == null) return;
        dynastyToggleLabel.text = dynastyDrawerPinned
            ? "CLOSE STATUS   X"
            : dynastyDrawerRequested ? "PIN STATUS" : "DYNASTY STATUS   <";
    }
    private void AnimateReflowPanels()
    {
        float speed = panelSlideSpeed * Time.unscaledDeltaTime;
        float opacityStep = Mathf.Clamp01(Time.unscaledDeltaTime * 8f);

        if (huntPanelRect != null && huntPanelGroup != null)
        {
            Vector2 target = new Vector2(HuntX, -(huntPanelRequested ? HuntOpenY : HuntHiddenY));
            huntPanelRect.anchoredPosition = Vector2.MoveTowards(
                huntPanelRect.anchoredPosition, target, speed);
            huntPanelGroup.alpha = Mathf.MoveTowards(huntPanelGroup.alpha,
                huntPanelRequested ? 1f : 0f, opacityStep);
            huntPanelGroup.interactable = huntPanelRequested;
            huntPanelGroup.blocksRaycasts = huntPanelRequested;
        }

        if (dynastyDrawerRect != null && dynastyDrawerGroup != null)
        {
            Vector2 target = new Vector2(
                dynastyDrawerRequested ? DynastyOpenX : DynastyHiddenX, -DynastyY);
            dynastyDrawerRect.anchoredPosition = Vector2.MoveTowards(
                dynastyDrawerRect.anchoredPosition, target, speed);
            dynastyDrawerGroup.alpha = Mathf.MoveTowards(dynastyDrawerGroup.alpha,
                dynastyDrawerRequested ? 1f : 0f, opacityStep);
            dynastyDrawerGroup.interactable = dynastyDrawerRequested;
            dynastyDrawerGroup.blocksRaycasts = dynastyDrawerRequested;
        }
    }

    private TMP_Text StatBox(Transform parent, string name, float x)
    {
        RectTransform frame = Frame(name + " Box", parent, x, 73, 425, 67);
        TMP_Text text = AddText(name + " Text", frame, name, 20, ivory, TextAlignmentOptions.TopLeft);
        Place(text.rectTransform, 14, 5, 400, 62);
        return text;
    }

    private RectTransform Frame(string name, Transform parent, float x, float y, float w, float h)
    {
        RectTransform frame = NewRect(name, parent);
        Place(frame, x, y, w, h);
        Image background = AddImage("Frame Background", frame, panel);
        Stretch(background.rectTransform);
        Image top = AddImage("Crimson Top Line", frame, border);
        Place(top.rectTransform, 0, 0, w, 3);
        return frame;
    }

    private Button MakeButton(Transform parent, string caption, float x, float y,
        float w, float h, UnityEngine.Events.UnityAction action)
    {
        RectTransform rect = NewRect(caption, parent);
        Place(rect, x, y, w, h);
        Image img = rect.gameObject.AddComponent<Image>();
        img.color = new Color(0.32f, 0.065f, 0.13f, 0.97f);
        Button button = rect.gameObject.AddComponent<Button>();
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.20f, 1.10f, 1.10f);
        colors.pressedColor = new Color(0.68f, 0.52f, 0.58f);
        colors.disabledColor = new Color(0.28f, 0.27f, 0.27f, 0.55f);
        colors.fadeDuration = 0.12f;
        button.colors = colors;
        button.onClick.AddListener(action);
        TMP_Text captionText = AddText("Caption", rect, caption, 21, ivory, TextAlignmentOptions.Center);
        Stretch(captionText.rectTransform);
        return button;
    }

    private TMP_Text AddText(string name, Transform parent, string value, int size,
        Color color, TextAlignmentOptions alignment)
    {
        RectTransform rect = NewRect(name, parent);
        TextMeshProUGUI tmp = rect.gameObject.AddComponent<TextMeshProUGUI>();
        if (TMP_Settings.defaultFontAsset != null) tmp.font = TMP_Settings.defaultFontAsset;
        tmp.text = value;
        tmp.fontSize = size;
        tmp.color = color;
        tmp.alignment = alignment;
        tmp.textWrappingMode = TextWrappingModes.Normal; // Current TMPro API.
        tmp.overflowMode = TextOverflowModes.Truncate;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static Image AddImage(string name, Transform parent, Color color)
    {
        RectTransform rect = NewRect(name, parent);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void Place(RectTransform rect, float x, float y, float w, float h)
    {
        rect.anchorMin = new Vector2(0, 1);
        rect.anchorMax = new Vector2(0, 1);
        rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(w, h);
    }
}
