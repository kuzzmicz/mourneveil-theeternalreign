using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Mourneveil v1.5 - Dynasty Management 2.0.
// This is an additive UI replacement for the CONTENT of Castle Hub's SERVANTS tab.
// Keeps the Castle Hub's existing slide/hover/pin behavior and uses the SAME ParkProgress.
// Requires v1.4b: ParkFollower.nightOrderExperience/bloodlineTalent and ParkProgress.nightOrders.
// Add only ONCE to _ParkSystems alongside MourneveilCastleHub and MourneveilParkGame.
[DisallowMultipleComponent]
public sealed class MourneveilDynastyRoster : MonoBehaviour
{
    [Header("Existing game state")]
    [SerializeField] private MourneveilParkGame parkGame;

    [Header("Optional portraits - ORIGINAL passerby type, not recruitment order")]
    [SerializeField] private Sprite studentPortrait;
    [SerializeField] private Sprite guardPortrait;
    [SerializeField] private Sprite wandererPortrait;

    [Header("Refresh")]
    [SerializeField, Range(0.1f, 1f)] private float refreshInterval = 0.25f;

    private static readonly Color Ink = new Color(0.10f, 0.045f, 0.075f, 0.94f);
    private static readonly Color InkAlternate = new Color(0.16f, 0.075f, 0.11f, 0.93f);
    private static readonly Color Selected = new Color(0.37f, 0.13f, 0.22f, 0.98f);
    private static readonly Color Burgundy = new Color(0.43f, 0.12f, 0.23f, 0.97f);
    private static readonly Color Gold = new Color(0.95f, 0.84f, 0.77f, 1f);
    private static readonly Color Muted = new Color(0.79f, 0.65f, 0.69f, 1f);
    private static readonly Color Calm = new Color(0.70f, 0.88f, 0.74f, 1f);
    private static readonly Color Busy = new Color(0.98f, 0.72f, 0.57f, 1f);
    private static readonly int[] LevelThresholds = { 0, 60, 150, 280, 450 };
    private const int RowsPerPage = 4;

    private enum RosterFilter { All, Available, OnMission }
    private RosterFilter filter = RosterFilter.All;

    private sealed class RosterRow
    {
        public Button button;
        public Image background;
        public Image portrait;
        public TMP_Text title;
        public TMP_Text stats;
        public TMP_Text status;
        public int followerId = -1;
    }

    private Transform servantsPage;
    private RectTransform rosterRoot;
    private readonly List<GameObject> originalChildren = new List<GameObject>();
    private readonly List<RosterRow> rows = new List<RosterRow>();
    private TMP_Text counter;
    private TMP_Text pageCaption;
    private TMP_Text selectedCaption;
    private TMP_Text roleHint;
    private Button[] filterButtons;
    private Button[] roleButtons;
    private Image[] filterImages;
    private Button previousPage;
    private Button nextPage;
    private int selectedFollowerId = -1;
    private int pageIndex;
    private bool ready;
    private float nextRefresh;
    private string feedbackMessage = "";
    private float feedbackUntil;

    private void Awake()
    {
        if (parkGame == null) parkGame = GetComponent<MourneveilParkGame>();
        if (parkGame == null)
        {
            Debug.LogError("[Mourneveil Roster] Add this component to _ParkSystems with MourneveilParkGame.");
            enabled = false;
        }
    }

    private IEnumerator Start()
    {
        if (parkGame == null) yield break;
        // Castle Hub generates the Canvas during Start. Its root can be inactive in the park.
        for (int attempt = 0; attempt < 240 && servantsPage == null; attempt++)
        {
            GameObject canvas = GameObject.Find("CastleHub_RuntimeCanvas");
            if (canvas != null)
            {
                Transform castle = canvas.transform.Find("CastleHub_Root");
                if (castle != null)
                    servantsPage = castle.Find("Castle Content Drawer/Drawer Content/Servants Page");
            }
            if (servantsPage == null) yield return null;
        }
        if (servantsPage == null)
        {
            Debug.LogError("[Mourneveil Roster] SERVANTS page missing. Enable MourneveilCastleHub v1.0b+.");
            enabled = false;
            yield break;
        }

        // Keep the original controls alive for CastleHub.RefreshData(), but hide them.
        // Nothing is removed from the scene or save.
        foreach (Transform child in servantsPage)
        {
            originalChildren.Add(child.gameObject);
            child.gameObject.SetActive(false);
        }
        BuildRoster();
        ready = true;
        RefreshRoster();
    }

    private void Update()
    {
        if (!ready || parkGame == null || parkGame.State == null) return;
        if (!servantsPage.gameObject.activeInHierarchy) return;
        if (Time.unscaledTime < nextRefresh) return;
        nextRefresh = Time.unscaledTime + refreshInterval;
        RefreshRoster();
    }

    private void OnDestroy()
    {
        // Useful when removing this component while testing in Play Mode.
        if (rosterRoot != null && Application.isPlaying)
            Destroy(rosterRoot.gameObject);
        foreach (GameObject child in originalChildren)
            if (child != null) child.SetActive(true);
    }

    private static int Level(ParkFollower follower)
    {
        if (follower == null) return 1;
        int xp = Mathf.Max(0, follower.nightOrderExperience);
        int level = 1;
        for (int i = 1; i < LevelThresholds.Length; i++)
        {
            if (xp < LevelThresholds[i]) break;
            level = i + 1;
        }
        return level;
    }

    private static string Experience(ParkFollower follower)
    {
        int level = Level(follower);
        if (level >= 5) return "XP MAX";
        return "XP " + Mathf.Max(0, follower.nightOrderExperience) + "/" + LevelThresholds[level];
    }

    private static string TalentName(int talent)
    {
        switch (talent)
        {
            case 1: return "Blood Harvester";
            case 2: return "Night Stalker";
            case 3: return "Master of Shadows";
            case 4: return "Silent Operative";
            default: return "None";
        }
    }

    private static bool TalentActive(ParkFollower follower)
    {
        if (follower == null) return false;
        return follower.role == ParkFollowerRole.Hunter
            ? follower.bloodlineTalent == 1 || follower.bloodlineTalent == 2
            : follower.role == ParkFollowerRole.Spy &&
              (follower.bloodlineTalent == 3 || follower.bloodlineTalent == 4);
    }

    private static string Origin(int appearanceIndex)
    {
        switch (appearanceIndex)
        {
            case 0: return "Student";
            case 1: return "Guard";
            case 2: return "Wanderer";
            default: return "Unknown";
        }
    }

    private Sprite OriginalPortrait(int appearanceIndex)
    {
        switch (appearanceIndex)
        {
            case 0: return studentPortrait;
            case 1: return guardPortrait;
            case 2: return wandererPortrait;
            default: return null;
        }
    }

    private static string DisplayName(ParkFollower follower)
    {
        if (follower == null) return "Unknown vampire";
        if (string.IsNullOrEmpty(follower.title)) return "Vampire #" + follower.id;
        return follower.title.Replace('\n', ' ').Replace('\r', ' ').Trim();
    }

    private MourneveilNightOrder OrderFor(int followerId)
    {
        if (parkGame.State.nightOrders == null) return null;
        foreach (MourneveilNightOrder order in parkGame.State.nightOrders)
            if (order != null && order.followerId == followerId) return order;
        return null;
    }

    private static string TimeLeft(long finishTicks)
    {
        long ticks = Math.Max(0L, finishTicks - DateTime.UtcNow.Ticks);
        int seconds = (int)Math.Min(int.MaxValue,
            Math.Ceiling(ticks / (double)TimeSpan.TicksPerSecond));
        if (seconds == 0) return "RETURNING";
        return (seconds / 60) + ":" + (seconds % 60).ToString("00");
    }

    private static string MissionName(MourneveilNightOrder order)
    {
        if (order == null) return "Available";
        return order.kind == 0 ? "Blood Expedition" :
               order.kind == 1 ? "Silent Network" : "Night Order";
    }

    private List<ParkFollower> VisibleFollowers()
    {
        List<ParkFollower> list = new List<ParkFollower>();
        if (parkGame.State.followers == null) return list;
        foreach (ParkFollower follower in parkGame.State.followers)
        {
            if (follower == null) continue;
            bool onMission = OrderFor(follower.id) != null;
            if (filter == RosterFilter.Available && onMission) continue;
            if (filter == RosterFilter.OnMission && !onMission) continue;
            list.Add(follower);
        }
        // Recruitment order stays stable even when a vampire levels up or changes role.
        list.Sort((a, b) => a.id.CompareTo(b.id));
        return list;
    }

    private void SetFilter(RosterFilter next)
    {
        filter = next;
        pageIndex = 0;
        selectedFollowerId = -1;
        RefreshRoster();
    }

    private void ChangePage(int direction)
    {
        List<ParkFollower> filtered = VisibleFollowers();
        int maxPage = Mathf.Max(0, (filtered.Count - 1) / RowsPerPage);
        pageIndex = Mathf.Clamp(pageIndex + direction, 0, maxPage);
        int firstIndex = pageIndex * RowsPerPage;
        selectedFollowerId = firstIndex < filtered.Count ? filtered[firstIndex].id : -1;
        RefreshRoster();
    }

    private void SelectFollower(int id)
    {
        selectedFollowerId = id;
        RefreshRoster();
    }

    private void AssignRole(ParkFollowerRole role)
    {
        ParkFollower follower = parkGame.GetFollower(selectedFollowerId);
        if (follower == null) return;
        if (OrderFor(follower.id) != null)
        {
            ShowFeedback("Wait for this servant to return before changing roles.");
            return;
        }
        if (follower.role == role) return;
        if (!parkGame.CanAssignRole(follower.id, role))
        {
            ShowFeedback("Role training requires 15 Blood and no active encounter.");
            return;
        }
        if (parkGame.AssignFollowerRole(follower.id, role))
        {
            ShowFeedback(DisplayName(follower) + " is now " + role + ".");
            RefreshRoster();
        }
    }

    private void ShowFeedback(string message)
    {
        feedbackMessage = message;
        feedbackUntil = Time.unscaledTime + 3.5f;
        RefreshRoster();
    }

    private void RefreshRoster()
    {
        if (!ready && rosterRoot == null) return;
        if (parkGame == null || parkGame.State == null) return;
        List<ParkFollower> filtered = VisibleFollowers();
        int total = 0, busyCount = 0;
        if (parkGame.State.followers != null)
        {
            foreach (ParkFollower ally in parkGame.State.followers)
            {
                if (ally == null) continue;
                total++;
                if (OrderFor(ally.id) != null) busyCount++;
            }
        }
        counter.text = "VAMPIRES " + total + "   READY " + (total - busyCount) +
            "   ON ORDERS " + busyCount;

        int maxPage = Mathf.Max(0, (filtered.Count - 1) / RowsPerPage);
        pageIndex = Mathf.Clamp(pageIndex, 0, maxPage);
        bool selectedExists = false;
        foreach (ParkFollower follower in filtered)
            if (follower.id == selectedFollowerId) { selectedExists = true; break; }
        if (!selectedExists)
            selectedFollowerId = filtered.Count == 0 ? -1 :
                filtered[Mathf.Min(filtered.Count - 1, pageIndex * RowsPerPage)].id;

        for (int i = 0; i < filterButtons.Length; i++)
            filterImages[i].color = (int)filter == i ? Selected : Ink;

        for (int i = 0; i < RowsPerPage; i++)
        {
            RosterRow ui = rows[i];
            int listIndex = pageIndex * RowsPerPage + i;
            bool exists = listIndex < filtered.Count;
            ui.button.gameObject.SetActive(exists);
            if (!exists) { ui.followerId = -1; continue; }
            ParkFollower ally = filtered[listIndex];
            MourneveilNightOrder order = OrderFor(ally.id);
            ui.followerId = ally.id;
            ui.background.color = ally.id == selectedFollowerId ? Selected :
                (i % 2 == 0 ? Ink : InkAlternate);
            ui.title.text = DisplayName(ally) + "  |  " + ally.role.ToString().ToUpperInvariant() +
                            "  LV " + Level(ally);
            ui.stats.text = "STR " + ally.strength + "   INT " + ally.intelligence +
                            "   STE " + ally.stealth + "   |  " + Experience(ally);
            ui.status.text = order == null
                ? "READY  |  TALENT: " + TalentName(ally.bloodlineTalent).ToUpperInvariant()
                : "ON ORDER: " + MissionName(order).ToUpperInvariant() +
                  "  " + TimeLeft(order.finishUtcTicks);
            ui.status.color = order == null ? Calm : Busy;
            Sprite portrait = OriginalPortrait(ally.appearanceIndex);
            ui.portrait.gameObject.SetActive(portrait != null);
            if (portrait != null) ui.portrait.sprite = portrait;
            float offset = portrait != null ? 63f : 10f;
            SetHorizontalInset(ui.title.rectTransform, offset);
            SetHorizontalInset(ui.stats.rectTransform, offset);
            SetHorizontalInset(ui.status.rectTransform, offset);
        }
        previousPage.interactable = pageIndex > 0;
        nextPage.interactable = pageIndex < maxPage;
        pageCaption.text = filtered.Count == 0 ? "NO MATCHES" :
            "PAGE " + (pageIndex + 1) + "/" + (maxPage + 1);

        ParkFollower selected = parkGame.GetFollower(selectedFollowerId);
        MourneveilNightOrder selectedOrder = selected == null ? null : OrderFor(selected.id);
        if (selected == null)
        {
            selectedCaption.text = "No vampire selected. Check LETTERS or change your filter.";
        }
        else
        {
            string talent = TalentName(selected.bloodlineTalent);
            if (selected.bloodlineTalent != 0 && !TalentActive(selected)) talent += " (inactive)";
            selectedCaption.text = "SELECTED: " + DisplayName(selected) +
                "   |  ORIGIN: " + (selected.sanctuaryKey != 0 ? "VOLUNTEER" : Origin(selected.appearanceIndex).ToUpperInvariant()) +
                "\nACTIVE BLOOD/SEC +" + (selected.role == ParkFollowerRole.Hunter
                    ? Mathf.Max(0f, selected.bloodPerSecond) : 0f).ToString("0.00") + "/s" +
                "   |  TALENT: " + talent.ToUpperInvariant();
        }
        if (selectedOrder != null)
            roleHint.text = "ON MISSION - cannot change role until return";
        else
            roleHint.text = "CHANGE ROLE - 15 BLOOD (talent may become inactive)";
        if (Time.unscaledTime < feedbackUntil)
        {
            roleHint.text = feedbackMessage;
            roleHint.color = Gold;
        }
        else roleHint.color = Muted;

        ParkFollowerRole[] roles = { ParkFollowerRole.Hunter, ParkFollowerRole.Spy,
                                     ParkFollowerRole.Scholar, ParkFollowerRole.Guardian };
        for (int i = 0; i < roleButtons.Length; i++)
        {
            bool can = selected != null && selectedOrder == null &&
                       parkGame.CanAssignRole(selected.id, roles[i]);
            roleButtons[i].interactable = can;
            Image img = roleButtons[i].GetComponent<Image>();
            if (img != null) img.color = selected != null && selected.role == roles[i] ?
                Selected : Burgundy;
        }
    }

    // Only the horizontal inset changes when optional sprite portraits are assigned.
    private static void SetHorizontalInset(RectTransform rect, float left)
    {
        Vector2 pos = rect.anchoredPosition;
        rect.anchoredPosition = new Vector2(left, pos.y);
        Vector2 size = rect.sizeDelta;
        rect.sizeDelta = new Vector2(480f - left, size.y);
    }

    private void BuildRoster()
    {
        rosterRoot = RectAt(servantsPage, "Dynasty Roster 2.0", 0f, 0f, 506f, 582f);
        Label(rosterRoot, "Roster Title", "DYNASTY ROSTER", 22, Gold, 7f, 0f, 360f, 32f);
        counter = Label(rosterRoot, "Roster Summary", "", 13, Muted, 7f, 35f, 490f, 24f);

        filterButtons = new Button[3];
        filterImages = new Image[3];
        string[] names = { "ALL", "AVAILABLE", "ON MISSION" };
        for (int i = 0; i < 3; i++)
        {
            int index = i;
            filterButtons[i] = ButtonAt(rosterRoot, "Filter " + names[i], names[i],
                7f + i * 165f, 66f, 157f, 33f,
                () => SetFilter((RosterFilter)index), Ink);
            filterImages[i] = filterButtons[i].GetComponent<Image>();
            TMP_Text caption = filterButtons[i].GetComponentInChildren<TMP_Text>(true);
            caption.fontSize = 12f;
        }

        for (int i = 0; i < RowsPerPage; i++)
        {
            int index = i;
            float y = 104f + i * 75f;
            RectTransform row = RectAt(rosterRoot, "Vampire Row " + (i + 1), 7f, y, 490f, 70f);
            Image bg = row.gameObject.AddComponent<Image>();
            bg.color = Ink;
            Button b = row.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            // Read the ID of the row at click time, not the index of the filtered list.
            b.onClick.AddListener(() =>
            {
                int id = rows[index].followerId;
                if (id >= 0) SelectFollower(id);
            });
            RectTransform portraitRect = RectAt(row, "Original Portrait", 8f, 5f, 43f, 59f);
            Image portrait = portraitRect.gameObject.AddComponent<Image>();
            portrait.preserveAspect = true;
            portrait.raycastTarget = false;
            portrait.gameObject.SetActive(false);
            RosterRow entry = new RosterRow
            {
                button = b, background = bg, portrait = portrait,
                title = Label(row, "Name and Role", "", 15, Gold, 10f, 3f, 435f, 24f),
                stats = Label(row, "Stats and XP", "", 12, Muted, 10f, 25f, 435f, 21f),
                status = Label(row, "Availability", "", 12, Calm, 10f, 46f, 435f, 22f)
            };
            rows.Add(entry);
        }

        previousPage = ButtonAt(rosterRoot, "Previous Roster Page", "PREV", 8f, 409f,
            100f, 31f, () => ChangePage(-1), Ink);
        pageCaption = Label(rosterRoot, "Page Counter", "PAGE 1/1", 13, Muted,
            128f, 410f, 240f, 28f, TextAlignmentOptions.Center);
        nextPage = ButtonAt(rosterRoot, "Next Roster Page", "NEXT", 389f, 409f,
            106f, 31f, () => ChangePage(1), Ink);

        selectedCaption = Label(rosterRoot, "Selected Details", "", 13, Gold,
            8f, 443f, 489f, 40f);
        roleHint = Label(rosterRoot, "Role Change Hint", "", 12, Muted,
            8f, 487f, 489f, 21f);

        ParkFollowerRole[] roles = { ParkFollowerRole.Hunter, ParkFollowerRole.Spy,
                                     ParkFollowerRole.Scholar, ParkFollowerRole.Guardian };
        roleButtons = new Button[roles.Length];
        for (int i = 0; i < roles.Length; i++)
        {
            ParkFollowerRole role = roles[i];
            float x = i % 2 == 0 ? 8f : 256f;
            float y = i / 2 == 0 ? 511f : 549f;
            roleButtons[i] = ButtonAt(rosterRoot, "Assign " + role, role.ToString().ToUpperInvariant(),
                x, y, 238f, 33f, () => AssignRole(role), Burgundy);
            roleButtons[i].GetComponentInChildren<TMP_Text>(true).fontSize = 13f;
        }

    }

    private static RectTransform RectAt(Transform parent, string name, float x, float y,
        float width, float height)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }

    private static TMP_Text Label(Transform parent, string name, string value,
        int size, Color color, float x, float y, float width, float height,
        TextAlignmentOptions alignment = TextAlignmentOptions.Left)
    {
        RectTransform rect = RectAt(parent, name, x, y, width, height);
        TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.text = value;
        text.color = color;
        text.fontSize = size;
        text.alignment = alignment;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Ellipsis;
        text.raycastTarget = false;
        return text;
    }

    private static Button ButtonAt(Transform parent, string name, string title,
        float x, float y, float width, float height,
        UnityEngine.Events.UnityAction onClick, Color tint)
    {
        RectTransform rect = RectAt(parent, name, x, y, width, height);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = tint;
        Button button = rect.gameObject.AddComponent<Button>();
        button.onClick.AddListener(onClick);
        ColorBlock colors = button.colors;
        colors.disabledColor = new Color(0.33f, 0.27f, 0.30f, 0.50f);
        colors.highlightedColor = new Color(1.13f, 1.07f, 1.09f, 1f);
        button.colors = colors;
        TMP_Text caption = Label(rect, "Caption", title, 15, Gold,
            0f, 0f, width, height, TextAlignmentOptions.Center);
        caption.raycastTarget = false;
        return button;
    }
}
