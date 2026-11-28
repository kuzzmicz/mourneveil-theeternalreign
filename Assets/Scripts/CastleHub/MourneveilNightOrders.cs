using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// v1.2b — Orders of the Night: choose a specific servant, with stat-based rewards.
// Attached to _ParkSystems, alongside MourneveilParkGame and MourneveilCastleHub.
// No new save file. Missions live in ParkProgress.nightOrders, stored in the same JSON.
[Serializable]
public sealed class MourneveilNightOrder
{
    public int followerId;
    public int kind;             // 0 = Blood Expedition, 1 = Silent Network.
    public int rewardAmount;     // Snapshot at dispatch; changing Inspector values is safe.
    public long finishUtcTicks;  // UTC so the timer can finish while the game is closed.
}

[DisallowMultipleComponent]
public sealed class MourneveilNightOrders : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private MourneveilParkGame parkGame;

    [Header("Mission balance (prototype)")]
    [SerializeField, Min(10f)] private float hunterDurationSeconds = 180f;
    [SerializeField, Min(10f)] private float spyDurationSeconds = 240f;
    [SerializeField, Min(1)] private int bloodReward = 60;
    [SerializeField, Min(1)] private int suspicionReduction = 15;

    [Header("UI — hover to preview, click to pin")]
    [SerializeField, Range(0.25f, 1.5f)] private float hoverCloseDelay = 0.65f;
    [SerializeField, Range(500f, 2500f)] private float drawerSlideSpeed = 1650f;

    private static readonly Color Ink = new Color(0.065f, 0.025f, 0.043f, 0.93f);
    private static readonly Color InkFaint = new Color(0.060f, 0.022f, 0.040f, 0.73f);
    private static readonly Color Burgundy = new Color(0.42f, 0.12f, 0.22f, 0.96f);
    private static readonly Color Gold = new Color(0.94f, 0.83f, 0.76f, 1f);
    private static readonly Color Muted = new Color(0.77f, 0.63f, 0.66f, 1f);

    private RectTransform castleRoot;
    private RectTransform drawer;
    private CanvasGroup drawerGroup;
    private Button deskButton;
    private TMP_Text deskCaption;
    private Button hunterButton;
    private Button spyButton;
    private TMP_Text hunterCaption;
    private TMP_Text spyCaption;
    private TMP_Text hunterChoiceCaption;
    private TMP_Text spyChoiceCaption;
    private Button hunterPrevButton;
    private Button hunterNextButton;
    private Button spyPrevButton;
    private Button spyNextButton;
    private int selectedHunterId = -1;
    private int selectedSpyId = -1;
    private TMP_Text activeMissionText;
    private TMP_Text noteText;
    private MourneveilForgottenLibrary library;

    private bool ready;
    private bool visible;
    private bool pinned;
    private bool overDesk;
    private bool overDrawer;
    private float closeAt = -1f;
    private float nextProcess;
    private float nextRefresh;
    private float noteUntil;
    private string note = "";

    private void Awake()
    {
        if (parkGame == null) parkGame = GetComponent<MourneveilParkGame>();
        library = GetComponent<MourneveilForgottenLibrary>();
        if (parkGame == null)
        {
            Debug.LogError("[Mourneveil Orders] Add this component to _ParkSystems with MourneveilParkGame.");
            enabled = false;
        }
    }

    private IEnumerator Start()
    {
        if (parkGame == null) yield break;
        EnsureOrderList();
        // CastleHub builds the Canvas in Start after a frame. Wait without altering it.
        for (int attempt = 0; attempt < 240 && castleRoot == null; attempt++)
        {
            GameObject host = GameObject.Find("CastleHub_RuntimeCanvas");
            if (host != null) castleRoot = host.transform.Find("CastleHub_Root") as RectTransform;
            if (castleRoot == null) yield return null;
        }
        if (castleRoot == null)
        {
            Debug.LogError("[Mourneveil Orders] CastleHub_Root missing. Install / enable MourneveilCastleHub.");
            enabled = false;
            yield break;
        }
        BuildUI();
        ready = true;
        ProcessCompletedMissions(); // Awards an expired mission once after a relaunch.
        RefreshUI();
    }

    private void Update()
    {
        if (parkGame == null || parkGame.State == null) return;

        // Must run in the park, in the castle, and while the library is open.
        if (Time.unscaledTime >= nextProcess)
        {
            nextProcess = Time.unscaledTime + 0.35f;
            ProcessCompletedMissions();
        }
        if (!ready) return;

        bool inHall = castleRoot != null && castleRoot.gameObject.activeInHierarchy &&
                      (library == null || !library.IsOpen);
        if (deskButton != null && deskButton.gameObject.activeSelf != inHall)
            deskButton.gameObject.SetActive(inHall);
        if (!inHall && visible) HidePanel();
        if (!inHall) return;

        if (visible && !pinned && !overDesk && !overDrawer && closeAt >= 0f &&
            Time.unscaledTime >= closeAt) HidePanel();

        if (drawer != null && drawerGroup != null)
        {
            drawer.anchoredPosition = Vector2.MoveTowards(drawer.anchoredPosition,
                new Vector2(visible ? 1315f : 1965f, -218f),
                drawerSlideSpeed * Time.unscaledDeltaTime);
            drawerGroup.alpha = Mathf.MoveTowards(drawerGroup.alpha,
                visible ? 1f : 0f, 8f * Time.unscaledDeltaTime);
            drawerGroup.blocksRaycasts = visible;
            drawerGroup.interactable = visible;
        }
        if (Time.unscaledTime >= nextRefresh)
        {
            nextRefresh = Time.unscaledTime + 0.25f;
            RefreshUI();
        }
    }

    private List<MourneveilNightOrder> EnsureOrderList()
    {
        if (parkGame.State.nightOrders == null)
            parkGame.State.nightOrders = new List<MourneveilNightOrder>();
        return parkGame.State.nightOrders;
    }

    private bool IsBusy(int followerId)
    {
        foreach (MourneveilNightOrder order in EnsureOrderList())
            if (order != null && order.followerId == followerId) return true;
        return false;
    }

    // Only followers with the appropriate role and no active order can be selected.
    // The returned list is always built from the current save data.
    private List<ParkFollower> AvailableFollowers(ParkFollowerRole role)
    {
        List<ParkFollower> result = new List<ParkFollower>();
        if (parkGame.State.followers == null) return result;
        foreach (ParkFollower ally in parkGame.State.followers)
            if (ally != null && ally.role == role && !IsBusy(ally.id))
                result.Add(ally);
        return result;
    }

    private ParkFollower GetSelected(ParkFollowerRole role)
    {
        List<ParkFollower> candidates = AvailableFollowers(role);
        bool hunter = role == ParkFollowerRole.Hunter;
        if (candidates.Count == 0)
        {
            if (hunter) selectedHunterId = -1;
            else selectedSpyId = -1;
            return null;
        }
        int targetId = hunter ? selectedHunterId : selectedSpyId;
        foreach (ParkFollower ally in candidates)
            if (ally.id == targetId) return ally;

        ParkFollower first = candidates[0];
        if (hunter) selectedHunterId = first.id;
        else selectedSpyId = first.id;
        return first;
    }

    private void CycleServant(ParkFollowerRole role, int direction)
    {
        List<ParkFollower> candidates = AvailableFollowers(role);
        if (candidates.Count == 0) { RefreshUI(); return; }
        int id = role == ParkFollowerRole.Hunter ? selectedHunterId : selectedSpyId;
        int index = candidates.FindIndex(ally => ally.id == id);
        if (index < 0) index = 0;
        else index = (index + direction + candidates.Count) % candidates.Count;
        if (role == ParkFollowerRole.Hunter) selectedHunterId = candidates[index].id;
        else selectedSpyId = candidates[index].id;
        RefreshUI();
    }

    // Preview and actual reward deliberately use the same calculation.
    // Stats are clamped because older saves may contain unusual values.
    private int CalculateReward(int kind, ParkFollower ally)
    {
        if (ally == null) return 0;
        int strength = Mathf.Clamp(ally.strength, 0, 100);
        int stealth = Mathf.Clamp(ally.stealth, 0, 100);
        int intelligence = Mathf.Clamp(ally.intelligence, 0, 100);
        return kind == 0
            ? bloodReward + (strength + stealth) / 10
            : suspicionReduction + (stealth + intelligence) / 25;
    }

    private void Dispatch(int kind)
    {
        // Clear elapsed orders before checking who is available.
        ProcessCompletedMissions();
        if (parkGame.State.currentHuman != null)
        {
            ShowNote("Finish your encounter before issuing orders.");
            return;
        }
        ParkFollowerRole role = kind == 0 ? ParkFollowerRole.Hunter : ParkFollowerRole.Spy;
        ParkFollower ally = GetSelected(role);
        if (ally == null)
        {
            ShowNote("No available " + role + ". Train one in SERVANTS or wait for a mission.");
            RefreshUI();
            return;
        }

        // The reward is frozen when the order begins. Updating traits, role or
        // Inspector settings later won't change the reward of an active mission.
        int reward = CalculateReward(kind, ally);
        double duration = kind == 0 ? hunterDurationSeconds : spyDurationSeconds;
        long ticks = DateTime.UtcNow.Ticks + (long)(duration * TimeSpan.TicksPerSecond);
        EnsureOrderList().Add(new MourneveilNightOrder
        {
            followerId = ally.id,
            kind = kind,
            rewardAmount = reward,
            finishUtcTicks = ticks
        });
        string name = string.IsNullOrEmpty(ally.title) ? "A vampire" : ally.title;
        string mission = kind == 0 ? "Blood Expedition" : "Silent Network";
        string prize = kind == 0 ? "+" + reward + " Blood" : "-" + reward + " Suspicion";
        string message = name + " departed on " + mission + " (" + prize + ").";
        parkGame.CommitNightOrderChange(message);
        ShowNote(message);
        RefreshUI();
    }

    private void ProcessCompletedMissions()
    {
        List<MourneveilNightOrder> orders = EnsureOrderList();
        long now = DateTime.UtcNow.Ticks;
        int bloodGained = 0;
        int suspicionRemoved = 0;
        int finished = 0;
        for (int i = orders.Count - 1; i >= 0; i--)
        {
            MourneveilNightOrder order = orders[i];
            if (order == null) { orders.RemoveAt(i); continue; }
            if (order.finishUtcTicks > now) continue;
            int reward = Mathf.Max(0, order.rewardAmount);
            if (order.kind == 0)
            {
                parkGame.State.blood += reward;
                bloodGained += reward;
            }
            else if (order.kind == 1)
            {
                float before = parkGame.State.suspicion;
                parkGame.State.suspicion = Mathf.Max(0f, before - reward);
                suspicionRemoved += Mathf.RoundToInt(before - parkGame.State.suspicion);
            }
            orders.RemoveAt(i);
            finished++;
        }
        if (finished == 0) return;
        string message = finished + " night order" + (finished == 1 ? "" : "s") +
            " completed. +" + bloodGained + " Blood; -" + suspicionRemoved + " Suspicion.";
        // Persist the result separately from lastMessage: the Castle may overwrite
        // lastMessage when SaveNow() is called while switching rooms.
        parkGame.State.lastNightOrderReport = message;
        // Saves the removed orders and the rewards together; no manual collecting.
        parkGame.CommitNightOrderChange(message);
        ShowNote(message);
        if (ready) RefreshUI();
    }

#if UNITY_EDITOR
    // Test without waiting 3–4 real minutes. Affects ONLY active missions.
    [ContextMenu("DEV: Finish active Night Orders now")]
    private void DebugCompleteOrders()
    {
        if (parkGame == null || parkGame.State == null) return;
        foreach (MourneveilNightOrder order in EnsureOrderList())
            if (order != null) order.finishUtcTicks = DateTime.UtcNow.Ticks;
        ProcessCompletedMissions();
    }
#endif

    private void PreviewPanel()
    {
        if (!ready || pinned) return;
        visible = true;
        closeAt = -1f;
    }

    private void TogglePinnedPanel()
    {
        if (visible && pinned) { HidePanel(); return; }
        visible = true;
        pinned = true;
        closeAt = -1f;
        RefreshUI();
    }

    private void HidePanel()
    {
        visible = false;
        pinned = false;
        overDesk = false;
        overDrawer = false;
        closeAt = -1f;
    }

    private void ScheduleClose()
    {
        if (!pinned) closeAt = Time.unscaledTime + hoverCloseDelay;
    }

    private void ShowNote(string message)
    {
        note = message;
        noteUntil = Time.unscaledTime + 5.5f;
    }

    private void RefreshUI()
    {
        if (!ready || parkGame == null || parkGame.State == null) return;
        ParkFollower hunter = GetSelected(ParkFollowerRole.Hunter);
        ParkFollower spy = GetSelected(ParkFollowerRole.Spy);
        int hunterCount = AvailableFollowers(ParkFollowerRole.Hunter).Count;
        int spyCount = AvailableFollowers(ParkFollowerRole.Spy).Count;
        int active = EnsureOrderList().Count;
        deskCaption.text = active > 0 ? "NIGHT ORDERS  (" + active + " ACTIVE)" : "NIGHT ORDERS";

        hunterChoiceCaption.text = hunter == null
            ? "NO FREE HUNTER  /  ASSIGN ONE IN SERVANTS"
            : (string.IsNullOrEmpty(hunter.title) ? "Vampire #" + hunter.id : hunter.title) +
              "  /  STR " + hunter.strength + "   STE " + hunter.stealth;
        spyChoiceCaption.text = spy == null
            ? "NO FREE SPY  /  ASSIGN ONE IN SERVANTS"
            : (string.IsNullOrEmpty(spy.title) ? "Vampire #" + spy.id : spy.title) +
              "  /  STE " + spy.stealth + "   INT " + spy.intelligence;
        hunterCaption.text = hunter == null ? "SEND HUNTER"
            : "SEND SELECTED HUNTER   /   +" + CalculateReward(0, hunter) + " BLOOD";
        spyCaption.text = spy == null ? "SEND SPY"
            : "SEND SELECTED SPY   /   -" + CalculateReward(1, spy) + " SUSPICION";

        bool canSend = parkGame.State.currentHuman == null;
        hunterButton.interactable = hunter != null && canSend;
        spyButton.interactable = spy != null && canSend;
        hunterPrevButton.interactable = hunterCount > 1;
        hunterNextButton.interactable = hunterCount > 1;
        spyPrevButton.interactable = spyCount > 1;
        spyNextButton.interactable = spyCount > 1;

        StringBuilder builder = new StringBuilder();
        builder.Append("ACTIVE MISSIONS: ").Append(active).Append("\n");
        if (active == 0) builder.Append("None. Your servants await your orders.");
        int shown = 0;
        foreach (MourneveilNightOrder order in EnsureOrderList())
        {
            if (order == null) continue;
            if (shown >= 3) { builder.Append("\n...and more"); break; }
            ParkFollower ally = parkGame.GetFollower(order.followerId);
            string name = ally == null ? "Vampire #" + order.followerId : ally.title;
            long leftTicks = Math.Max(0L, order.finishUtcTicks - DateTime.UtcNow.Ticks);
            int seconds = (int)Math.Ceiling(leftTicks / (double)TimeSpan.TicksPerSecond);
            builder.Append("\n").Append(name).Append("  /  ")
                .Append(order.kind == 0 ? "Blood" : "Spy")
                .Append("  ").Append(seconds / 60).Append(":")
                .Append((seconds % 60).ToString("00"))
                .Append("  /  ").Append(order.kind == 0 ? "+" : "-").Append(order.rewardAmount);
            shown++;
        }
        activeMissionText.text = builder.ToString();
        if (Time.unscaledTime < noteUntil) noteText.text = note;
        else if (hunter == null && spy == null)
            noteText.text = "No free Hunter or Spy. Reassign roles in SERVANTS, or wait.";
        else if (!string.IsNullOrEmpty(parkGame.State.lastNightOrderReport))
            noteText.text = "LAST RESULT: " + parkGame.State.lastNightOrderReport;
        else noteText.text = "Select a servant. Missions continue while hunting or offline.";
    }

    private void BuildUI()
    {
        // An unobtrusive scene trigger — nothing covers the artwork by default.
        deskButton = ButtonAt(castleRoot, "Night Orders Desk", "NIGHT ORDERS",
            1075f, 916f, 280f, 52f, TogglePinnedPanel, InkFaint);
        deskCaption = deskButton.GetComponentInChildren<TMP_Text>();
        MourneveilCastleHoverZone triggerHover =
            deskButton.gameObject.AddComponent<MourneveilCastleHoverZone>();
        triggerHover.enter = () => { overDesk = true; closeAt = -1f; PreviewPanel(); };
        triggerHover.exit = () => { overDesk = false; ScheduleClose(); };

        drawer = RectAt(castleRoot, "Night Orders Drawer", 1965f, 218f, 548f, 650f);
        Image bg = drawer.gameObject.AddComponent<Image>();
        bg.color = Ink;
        bg.raycastTarget = true;
        drawerGroup = drawer.gameObject.AddComponent<CanvasGroup>();
        drawerGroup.alpha = 0f;
        drawerGroup.blocksRaycasts = false;
        drawerGroup.interactable = false;
        MourneveilCastleHoverZone drawerHover = drawer.gameObject.AddComponent<MourneveilCastleHoverZone>();
        drawerHover.enter = () => { overDrawer = true; closeAt = -1f; };
        drawerHover.exit = () => { overDrawer = false; ScheduleClose(); };

        Label(drawer, "Order Title", "ORDERS OF THE NIGHT", 26, Gold,
            TextAlignmentOptions.Left, 22f, 19f, 450f, 40f);
        Label(drawer, "Order Explanation", "Choose a servant. Their traits improve the reward.",
            17, Muted, TextAlignmentOptions.Left, 22f, 67f, 492f, 44f);
        ButtonAt(drawer, "Close Orders", "X", 486f, 21f, 42f, 39f, HidePanel, Burgundy);

        Label(drawer, "Hunter Section", "BLOOD EXPEDITION   /   " +
            Mathf.CeilToInt(hunterDurationSeconds / 60f) + " MIN  /  STR + STE",
            18, Gold, TextAlignmentOptions.Left, 22f, 122f, 495f, 43f);
        hunterPrevButton = ButtonAt(drawer, "Previous Hunter", "PREV", 22f, 166f,
            58f, 43f, () => CycleServant(ParkFollowerRole.Hunter, -1), InkFaint);
        hunterChoiceCaption = Label(drawer, "Selected Hunter", "", 15, Gold,
            TextAlignmentOptions.Center, 85f, 166f, 378f, 43f);
        hunterNextButton = ButtonAt(drawer, "Next Hunter", "NEXT", 468f, 166f,
            58f, 43f, () => CycleServant(ParkFollowerRole.Hunter, +1), InkFaint);
        hunterButton = ButtonAt(drawer, "Send Selected Hunter", "SEND HUNTER", 22f, 219f,
            504f, 49f, () => Dispatch(0), Burgundy);
        hunterCaption = hunterButton.GetComponentInChildren<TMP_Text>();

        Label(drawer, "Spy Section", "SILENT NETWORK   /   " +
            Mathf.CeilToInt(spyDurationSeconds / 60f) + " MIN  /  STE + INT",
            18, Gold, TextAlignmentOptions.Left, 22f, 284f, 495f, 43f);
        spyPrevButton = ButtonAt(drawer, "Previous Spy", "PREV", 22f, 327f,
            58f, 43f, () => CycleServant(ParkFollowerRole.Spy, -1), InkFaint);
        spyChoiceCaption = Label(drawer, "Selected Spy", "", 15, Gold,
            TextAlignmentOptions.Center, 85f, 327f, 378f, 43f);
        spyNextButton = ButtonAt(drawer, "Next Spy", "NEXT", 468f, 327f,
            58f, 43f, () => CycleServant(ParkFollowerRole.Spy, +1), InkFaint);
        spyButton = ButtonAt(drawer, "Send Selected Spy", "SEND SPY", 22f, 380f,
            504f, 49f, () => Dispatch(1), Burgundy);
        spyCaption = spyButton.GetComponentInChildren<TMP_Text>();

        activeMissionText = Label(drawer, "Active Night Orders", "", 16, Gold,
            TextAlignmentOptions.Left, 24f, 448f, 496f, 114f);
        noteText = Label(drawer, "Night Order Hint", "", 15, Muted,
            TextAlignmentOptions.Left, 24f, 579f, 495f, 56f);

        Transform castleArtwork = castleRoot.Find("Castle Scene Artwork");
        if (castleArtwork != null)
        {
            Button artworkButton = castleArtwork.GetComponent<Button>();
            if (artworkButton != null) artworkButton.onClick.AddListener(HidePanel);
        }
        deskButton.gameObject.SetActive(false);
    }

    private static RectTransform RectAt(Transform parent, string name, float x, float y,
        float width, float height)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform r = (RectTransform)go.transform;
        r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
        r.pivot = new Vector2(0f, 1f);
        r.anchoredPosition = new Vector2(x, -y);
        r.sizeDelta = new Vector2(width, height);
        return r;
    }

    private static TMP_Text Label(Transform parent, string name, string content, int fontSize,
        Color color, TextAlignmentOptions alignment, float x, float y, float w, float h)
    {
        RectTransform r = RectAt(parent, name, x, y, w, h);
        TextMeshProUGUI t = r.gameObject.AddComponent<TextMeshProUGUI>();
        t.text = content;
        t.color = color;
        t.fontSize = fontSize;
        t.alignment = alignment;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.overflowMode = TextOverflowModes.Ellipsis;
        t.raycastTarget = false;
        return t;
    }

    private static Button ButtonAt(Transform parent, string name, string title, float x, float y,
        float w, float h, UnityEngine.Events.UnityAction onClick, Color color)
    {
        RectTransform r = RectAt(parent, name, x, y, w, h);
        Image bg = r.gameObject.AddComponent<Image>();
        bg.color = color;
        Button button = r.gameObject.AddComponent<Button>();
        button.onClick.AddListener(onClick);
        ColorBlock colors = button.colors;
        colors.disabledColor = new Color(0.40f, 0.32f, 0.35f, 0.58f);
        colors.highlightedColor = new Color(1.15f, 1.08f, 1.10f, 1f);
        button.colors = colors;
        Label(r, "Caption", title, 17, Gold, TextAlignmentOptions.Center, 0f, 0f, w, h);
        return button;
    }
}
