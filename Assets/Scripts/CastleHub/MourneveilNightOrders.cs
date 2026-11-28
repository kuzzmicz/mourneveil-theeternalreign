using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// v1.2 — Orders of the Night.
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
                new Vector2(visible ? 1315f : 1965f, -237f),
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

    private int CountAvailable(ParkFollowerRole role)
    {
        int result = 0;
        List<ParkFollower> followers = parkGame.State.followers;
        if (followers == null) return 0;
        foreach (ParkFollower ally in followers)
            if (ally != null && ally.role == role && !IsBusy(ally.id)) result++;
        return result;
    }

    private ParkFollower FirstAvailable(ParkFollowerRole role)
    {
        if (parkGame.State.followers == null) return null;
        foreach (ParkFollower ally in parkGame.State.followers)
            if (ally != null && ally.role == role && !IsBusy(ally.id)) return ally;
        return null;
    }

    private void Dispatch(int kind)
    {
        if (parkGame.State.currentHuman != null)
        {
            ShowNote("Finish your encounter before issuing orders.");
            return;
        }
        ParkFollowerRole role = kind == 0 ? ParkFollowerRole.Hunter : ParkFollowerRole.Spy;
        ParkFollower ally = FirstAvailable(role);
        if (ally == null)
        {
            ShowNote("No available " + role + ". Train one in SERVANTS or wait for a mission.");
            return;
        }

        double duration = kind == 0 ? hunterDurationSeconds : spyDurationSeconds;
        long ticks = DateTime.UtcNow.Ticks + (long)(duration * TimeSpan.TicksPerSecond);
        EnsureOrderList().Add(new MourneveilNightOrder
        {
            followerId = ally.id,
            kind = kind,
            rewardAmount = kind == 0 ? bloodReward : suspicionReduction,
            finishUtcTicks = ticks
        });
        string name = string.IsNullOrEmpty(ally.title) ? "A vampire" : ally.title;
        string mission = kind == 0 ? "Blood Expedition" : "Silent Network";
        string message = name + " departed on " + mission + ".";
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
        int availableHunters = CountAvailable(ParkFollowerRole.Hunter);
        int availableSpies = CountAvailable(ParkFollowerRole.Spy);
        int active = EnsureOrderList().Count;
        deskCaption.text = active > 0 ? "NIGHT ORDERS  (" + active + " ACTIVE)" : "NIGHT ORDERS";
        hunterCaption.text = "SEND HUNTER   /   +" + bloodReward + " BLOOD";
        spyCaption.text = "SEND SPY   /   -" + suspicionReduction + " SUSPICION";
        hunterButton.interactable = availableHunters > 0 && parkGame.State.currentHuman == null;
        spyButton.interactable = availableSpies > 0 && parkGame.State.currentHuman == null;

        StringBuilder builder = new StringBuilder();
        builder.Append("ACTIVE MISSIONS: ").Append(active).Append("\n");
        if (active == 0) builder.Append("None. Your servants await your orders.");
        int shown = 0;
        foreach (MourneveilNightOrder order in EnsureOrderList())
        {
            if (order == null) continue;
            if (shown >= 4) { builder.Append("\n...and more"); break; }
            ParkFollower ally = parkGame.GetFollower(order.followerId);
            string name = ally == null ? "Vampire #" + order.followerId : ally.title;
            long leftTicks = Math.Max(0L, order.finishUtcTicks - DateTime.UtcNow.Ticks);
            int seconds = (int)Math.Ceiling(leftTicks / (double)TimeSpan.TicksPerSecond);
            builder.Append("\n").Append(name).Append("  /  ")
                .Append(order.kind == 0 ? "Blood" : "Spy")
                .Append("  ").Append(seconds / 60).Append(":")
                .Append((seconds % 60).ToString("00"));
            shown++;
        }
        activeMissionText.text = builder.ToString();
        if (Time.unscaledTime < noteUntil) noteText.text = note;
        else if (availableHunters == 0 && availableSpies == 0)
            noteText.text = "Need a free Hunter or Spy? Open SERVANTS to assign a role.";
        else if (!string.IsNullOrEmpty(parkGame.State.lastNightOrderReport))
            noteText.text = "LAST RESULT: " + parkGame.State.lastNightOrderReport;
        else noteText.text = "Orders run during hunts and finish after reopening the game.";
    }

    private void BuildUI()
    {
        // Small, discoverable trigger on the scenery; no always-open sidebar.
        deskButton = ButtonAt(castleRoot, "Night Orders Desk", "NIGHT ORDERS",
            1075f, 916f, 280f, 52f, TogglePinnedPanel, InkFaint);
        deskCaption = deskButton.GetComponentInChildren<TMP_Text>();
        MourneveilCastleHoverZone triggerHover =
            deskButton.gameObject.AddComponent<MourneveilCastleHoverZone>();
        triggerHover.enter = () => { overDesk = true; closeAt = -1f; PreviewPanel(); };
        triggerHover.exit = () => { overDesk = false; ScheduleClose(); };

        drawer = RectAt(castleRoot, "Night Orders Drawer", 1965f, 237f, 548f, 584f);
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
        Label(drawer, "Order Explanation", "Assign available vampires. Each servant can carry one order.",
            17, Muted, TextAlignmentOptions.Left, 22f, 66f, 496f, 57f);
        ButtonAt(drawer, "Close Orders", "X", 486f, 21f, 42f, 39f, HidePanel, Burgundy);

        Label(drawer, "Hunter Section", "BLOOD EXPEDITION   /   " +
            Mathf.CeilToInt(hunterDurationSeconds / 60f) + " MIN\nA Hunter returns with extra Blood.",
            18, Gold, TextAlignmentOptions.Left, 24f, 130f, 498f, 65f);
        hunterButton = ButtonAt(drawer, "Send Hunter", "SEND HUNTER", 22f, 208f,
            504f, 53f, () => Dispatch(0), Burgundy);
        hunterCaption = hunterButton.GetComponentInChildren<TMP_Text>();

        Label(drawer, "Spy Section", "SILENT NETWORK   /   " +
            Mathf.CeilToInt(spyDurationSeconds / 60f) + " MIN\nA Spy reduces the dynasty's Suspicion.",
            18, Gold, TextAlignmentOptions.Left, 24f, 276f, 498f, 65f);
        spyButton = ButtonAt(drawer, "Send Spy", "SEND SPY", 22f, 351f,
            504f, 53f, () => Dispatch(1), Burgundy);
        spyCaption = spyButton.GetComponentInChildren<TMP_Text>();

        activeMissionText = Label(drawer, "Active Night Orders", "", 17, Gold,
            TextAlignmentOptions.Left, 24f, 419f, 496f, 109f);
        noteText = Label(drawer, "Night Order Hint", "", 15, Muted,
            TextAlignmentOptions.Left, 24f, 538f, 495f, 40f);

        // Clicking the scenery closes an unneeded pinned drawer, as elsewhere in Castle Hub.
        Transform castleArtwork = castleRoot.Find("Castle Scene Artwork");
        if (castleArtwork != null)
        {
            Button artworkButton = castleArtwork.GetComponent<Button>();
            if (artworkButton != null) artworkButton.onClick.AddListener(HidePanel);
        }
        // The library creates its own full screen root and stays above this UI.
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
