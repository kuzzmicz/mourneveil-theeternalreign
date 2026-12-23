using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// v1.4b — Bloodline Talents: one role-specific specialization at LV 3.
// v1.4 — The Vampire's Legacy: automatic XP, visible levels and rank rewards.
// v1.3 — Whispers in the Dark: optional timed events on stat-based Night Orders.
// Attached to _ParkSystems, alongside MourneveilParkGame and MourneveilCastleHub.
// No new save file. Missions live in ParkProgress.nightOrders, stored in the same JSON.
[Serializable]
public sealed class MourneveilNightOrder
{
    public int followerId;
    public int kind;             // 0 = Blood Expedition, 1 = Silent Network.
    public int rewardAmount;     // Snapshot at dispatch; changing Inspector values is safe.
    public int experienceReward; // v1.4 XP snapshot; zero in older saves (use default by kind).
    public long finishUtcTicks;  // UTC so the timer can finish while the game is closed.

    // v1.3. JsonUtility leaves these fields at zero in old saves, meaning NO EVENT.
    public int whisperEventKind; // 0 none; 1-2 Hunter; 3-4 Spy.
    public long whisperReadyUtcTicks;
    public long whisperDeadlineUtcTicks;
    public int whisperDecision;  // 0 pending, 1 cautious, 2 risk.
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

    [Header("The Vampire's Legacy (v1.4)")]
    [SerializeField, Min(1)] private int hunterExperiencePerOrder = 30;
    [SerializeField, Min(1)] private int spyExperiencePerOrder = 35;
    [SerializeField, Min(0)] private int riskyWhisperBonusExperience = 10;

    [Header("Whispers in the Dark (v1.3)")]
    [SerializeField, Range(0f, 1f)] private float whisperEventChance = 0.65f;
    [SerializeField, Range(20f, 90f)] private float whisperChoiceWindowSeconds = 60f;

    [Header("UI — hover to preview, click to pin")]
    [SerializeField, Range(0.25f, 1.5f)] private float hoverCloseDelay = 0.65f;
    [SerializeField, Range(500f, 2500f)] private float drawerSlideSpeed = 1650f;

    private static readonly Color Ink = new Color(0.065f, 0.025f, 0.043f, 0.93f);
    private static readonly Color InkFaint = new Color(0.060f, 0.022f, 0.040f, 0.73f);
    private static readonly Color Burgundy = new Color(0.42f, 0.12f, 0.22f, 0.96f);
    private static readonly Color Gold = new Color(0.94f, 0.83f, 0.76f, 1f);
    private static readonly Color Muted = new Color(0.77f, 0.63f, 0.66f, 1f);
    // XP needed to REACH levels 1, 2, 3, 4 and 5.
    // This is a soft progression loop: levels are calculated, never separately saved.
    private static readonly int[] LegacyThresholds = { 0, 60, 150, 280, 450 };
    private const int LegacyMaxLevel = 5;

    // Persisted on ParkFollower (not on the mission): 0 = none;
    // 1/2 Hunter talents; 3/4 Spy talents. Values are STABLE across role changes.
    private const int TalentNone = 0;
    private const int TalentBloodHarvester = 1;
    private const int TalentNightStalker = 2;
    private const int TalentMasterOfShadows = 3;
    private const int TalentSilentOperative = 4;
    private const float TalentBonusMultiplier = 1.25f;
    private const float TalentDurationMultiplier = 0.80f;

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
    private TMP_Text hunterSectionLabel;
    private Button hunterTalentButton;
    private TMP_Text hunterTalentCaption;
    private TMP_Text spyChoiceCaption;
    private TMP_Text spySectionLabel;
    private Button spyTalentButton;
    private TMP_Text spyTalentCaption;
    private Button hunterPrevButton;
    private Button hunterNextButton;
    private Button spyPrevButton;
    private Button spyNextButton;
    private int selectedHunterId = -1;
    private int selectedSpyId = -1;
    private TMP_Text activeMissionText;
    private TMP_Text noteText;
    private MourneveilForgottenLibrary library;
    private GameObject whisperCard;
    private TMP_Text whisperTitle;
    private TMP_Text whisperBody;
    private TMP_Text whisperCautiousLabel;
    private TMP_Text whisperRiskLabel;
    private TMP_Text whisperTimeLeft;
    private Button whisperCautiousButton;
    private Button whisperRiskButton;
    private MourneveilNightOrder displayedWhisper;
    private GameObject talentCard;
    private TMP_Text talentCardTitle;
    private TMP_Text talentCardDescription;
    private Button talentOptionA;
    private Button talentOptionB;
    private TMP_Text talentOptionALabel;
    private TMP_Text talentOptionBLabel;
    private int talentTargetFollowerId = -1;
    private ParkFollowerRole talentTargetRole = ParkFollowerRole.Hunter;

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
                      !parkGame.HallStoryVisible && AshenHallRules.ShowOrders(parkGame.State) &&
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

    // Each follower stores their total XP in ParkFollower.nightOrderExperience.
    // Existing saves default to zero XP; their identity and stats remain intact.
    private static int GetLegacyLevel(ParkFollower follower)
    {
        if (follower == null) return 1;
        int xp = Mathf.Max(0, follower.nightOrderExperience);
        int result = 1;
        for (int i = 1; i < LegacyThresholds.Length; i++)
        {
            if (xp < LegacyThresholds[i]) break;
            result = i + 1;
        }
        return result;
    }

    private static string LegacyProgress(ParkFollower follower)
    {
        if (follower == null) return "LV 1";
        int level = GetLegacyLevel(follower);
        int xp = Mathf.Clamp(follower.nightOrderExperience, 0, LegacyThresholds[LegacyMaxLevel - 1]);
        if (level >= LegacyMaxLevel) return "LV 5  /  XP MAX";
        return "LV " + level + "  /  XP " + xp + "/" + LegacyThresholds[level];
    }

    private static bool TalentMatchesRole(int talent, ParkFollowerRole role)
    {
        return role == ParkFollowerRole.Hunter
            ? (talent == TalentBloodHarvester || talent == TalentNightStalker)
            : role == ParkFollowerRole.Spy &&
              (talent == TalentMasterOfShadows || talent == TalentSilentOperative);
    }

    private static string TalentName(int talent)
    {
        switch (talent)
        {
            case TalentBloodHarvester: return "BLOOD HARVESTER";
            case TalentNightStalker: return "NIGHT STALKER";
            case TalentMasterOfShadows: return "MASTER OF SHADOWS";
            case TalentSilentOperative: return "SILENT OPERATIVE";
            default: return "NONE";
        }
    }

    private static string TalentButtonText(ParkFollower follower, ParkFollowerRole role)
    {
        if (follower == null) return "NO SERVANT";
        if (GetLegacyLevel(follower) < 3) return "TALENT AT LV 3";
        if (TalentMatchesRole(follower.bloodlineTalent, role))
            return TalentName(follower.bloodlineTalent);
        return "CHOOSE TALENT";
    }

    private bool CanChooseTalent(ParkFollower follower, ParkFollowerRole role)
    {
        return follower != null && follower.role == role &&
            GetLegacyLevel(follower) >= 3 &&
            !TalentMatchesRole(follower.bloodlineTalent, role) &&
            !IsBusy(follower.id) && parkGame.State.currentHuman == null;
    }

    private float CalculateDurationSeconds(int kind, ParkFollower follower)
    {
        float baseDuration = kind == 0 ? hunterDurationSeconds : spyDurationSeconds;
        if (follower != null &&
            ((kind == 0 && follower.bloodlineTalent == TalentNightStalker) ||
             (kind == 1 && follower.bloodlineTalent == TalentSilentOperative)))
            baseDuration *= TalentDurationMultiplier;
        return Mathf.Max(10f, baseDuration);
    }

    private static string DurationLabel(float seconds)
    {
        int rounded = Mathf.CeilToInt(seconds);
        return (rounded / 60) + ":" + (rounded % 60).ToString("00");
    }

    private void OpenTalentCard(ParkFollowerRole role)
    {
        ParkFollower follower = GetSelected(role);
        if (!CanChooseTalent(follower, role))
        {
            ShowNote("Select an available LV 3+ servant without a talent for this role.");
            RefreshUI();
            return;
        }
        talentTargetFollowerId = follower.id;
        talentTargetRole = role;
        talentCardTitle.text = role == ParkFollowerRole.Hunter
            ? "HUNTER BLOODLINE TALENT" : "SPY BLOODLINE TALENT";
        talentCardDescription.text =
            "Choose one specialization for " + follower.title +
            ". The choice is saved. Your vampire keeps their identity and level.";
        if (role == ParkFollowerRole.Hunter)
        {
            talentOptionALabel.text = "BLOOD HARVESTER\n+25% Blood from future expeditions";
            talentOptionBLabel.text = "NIGHT STALKER\n20% faster future expeditions";
        }
        else
        {
            talentOptionALabel.text = "MASTER OF SHADOWS\n+25% Suspicion reduction";
            talentOptionBLabel.text = "SILENT OPERATIVE\n20% faster future spy missions";
        }
        talentCard.SetActive(true);
    }

    private void CloseTalentCard()
    {
        if (talentCard != null) talentCard.SetActive(false);
        talentTargetFollowerId = -1;
    }

    private void ChooseTalent(int option)
    {
        // Re-read the current follower and role. UI selections may have changed.
        ParkFollower follower = parkGame.GetFollower(talentTargetFollowerId);
        ParkFollowerRole role = talentTargetRole;
        if (!CanChooseTalent(follower, role) || (option != 1 && option != 2))
        {
            CloseTalentCard();
            ShowNote("Talent choice is no longer available. Try again.");
            RefreshUI();
            return;
        }
        int talent = role == ParkFollowerRole.Hunter
            ? (option == 1 ? TalentBloodHarvester : TalentNightStalker)
            : (option == 1 ? TalentMasterOfShadows : TalentSilentOperative);
        follower.bloodlineTalent = talent;
        string name = string.IsNullOrEmpty(follower.title)
            ? "Vampire #" + follower.id : follower.title;
        string message = name + " learned " + TalentName(talent) + ".";
        // Same persistent ParkProgress JSON; old saves have bloodlineTalent = 0.
        parkGame.CommitNightOrderChange(message);
        CloseTalentCard();
        ShowNote(message);
        RefreshUI();
    }

    // Mission rewards grow with experience, in addition to the existing stat bonuses.
    // The value is calculated once at dispatch and frozen in rewardAmount.
    private static int LegacyMissionBonus(int kind, ParkFollower follower)
    {
        int extraLevels = GetLegacyLevel(follower) - 1;
        return kind == 0 ? extraLevels * 5 : extraLevels * 2;
    }

    // One finished order = one XP award. Called BEFORE removing the order,
    // then both changes are saved together by CommitNightOrderChange.
    // This prevents double XP after reopening an old save.
    private string AwardLegacyExperience(MourneveilNightOrder order)
    {
        ParkFollower follower = parkGame.GetFollower(order.followerId);
        if (follower == null) return ""; // A removed follower cannot earn XP.

        int previousLevel = GetLegacyLevel(follower);
        int xp = order.experienceReward > 0 ? order.experienceReward :
            (order.kind == 0 ? hunterExperiencePerOrder : spyExperiencePerOrder);
        if (order.whisperEventKind != 0 && order.whisperDecision == 2)
            xp += riskyWhisperBonusExperience;
        xp = Mathf.Max(0, xp);
        long totalXp = (long)Mathf.Max(0, follower.nightOrderExperience) + xp;
        follower.nightOrderExperience = (int)Math.Min(totalXp,
            (long)LegacyThresholds[LegacyMaxLevel - 1]);

        int newLevel = GetLegacyLevel(follower);
        if (newLevel == previousLevel) return "";

        // The small stat increase is permanent and uses the ORIGINAL mission kind,
        // even if the player changes the servant's current role during the order.
        for (int level = previousLevel + 1; level <= newLevel; level++)
        {
            if (order.kind == 0)
            {
                follower.strength = Mathf.Clamp(follower.strength + 3, 0, 100);
                follower.stealth = Mathf.Clamp(follower.stealth + 2, 0, 100);
            }
            else
            {
                follower.stealth = Mathf.Clamp(follower.stealth + 3, 0, 100);
                follower.intelligence = Mathf.Clamp(follower.intelligence + 2, 0, 100);
            }
        }
        string name = string.IsNullOrEmpty(follower.title)
            ? "Vampire #" + follower.id : follower.title;
        string report = name + " reached LV " + newLevel + "!";
        if (previousLevel < 3 && newLevel >= 3)
            report += " BLOODLINE TALENT UNLOCKED.";
        Debug.Log("[Mourneveil Legacy] " + report);
        return report;
    }

    // Preview and actual reward deliberately use the same calculation.
    // Stats are clamped because older saves may contain unusual values.
    private int CalculateReward(int kind, ParkFollower ally)
    {
        if (ally == null) return 0;
        int strength = Mathf.Clamp(ally.strength, 0, 100);
        int stealth = Mathf.Clamp(ally.stealth, 0, 100);
        int intelligence = Mathf.Clamp(ally.intelligence, 0, 100);
        int baseReward = kind == 0
            ? bloodReward + (strength + stealth) / 10 + LegacyMissionBonus(kind, ally)
            : suspicionReduction + (stealth + intelligence) / 25 + LegacyMissionBonus(kind, ally);
        // Role-specific bonuses are applied to the preview AND the snapshotted reward.
        if ((kind == 0 && ally.bloodlineTalent == TalentBloodHarvester) ||
            (kind == 1 && ally.bloodlineTalent == TalentMasterOfShadows))
            return Mathf.RoundToInt(baseReward * TalentBonusMultiplier);
        return baseReward;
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
        double duration = CalculateDurationSeconds(kind, ally);
        long startUtcTicks = DateTime.UtcNow.Ticks;
        long ticks = startUtcTicks + (long)(duration * TimeSpan.TicksPerSecond);
        int eventKind = 0;
        if (UnityEngine.Random.value < whisperEventChance)
            eventKind = kind == 0 ? (UnityEngine.Random.value < 0.5f ? 1 : 2)
                                  : (UnityEngine.Random.value < 0.5f ? 3 : 4);
        long readyTicks = startUtcTicks + (long)(duration * 0.40 * TimeSpan.TicksPerSecond);
        long deadlineTicks = Math.Min(ticks, readyTicks +
            (long)(whisperChoiceWindowSeconds * TimeSpan.TicksPerSecond));
        EnsureOrderList().Add(new MourneveilNightOrder
        {
            followerId = ally.id,
            kind = kind,
            rewardAmount = reward,
            experienceReward = kind == 0 ? hunterExperiencePerOrder : spyExperiencePerOrder,
            finishUtcTicks = ticks,
            whisperEventKind = eventKind,
            whisperReadyUtcTicks = eventKind == 0 ? 0L : readyTicks,
            whisperDeadlineUtcTicks = eventKind == 0 ? 0L : deadlineTicks,
            whisperDecision = 0
        });
        string name = string.IsNullOrEmpty(ally.title) ? "A vampire" : ally.title;
        string mission = kind == 0 ? "Blood Expedition" : "Silent Network";
        string prize = kind == 0 ? "+" + reward + " Blood" : "-" + reward + " Suspicion";
        string message = name + " departed on " + mission + " (" + prize + ").";
        parkGame.CommitNightOrderChange(message);
        ShowNote(message);
        RefreshUI();
    }

    // Whispers are OPTIONAL. A missed window (including an offline one) picks
    // the cautious choice. This never pauses the timer or blocks progress.
    private void ProcessCompletedMissions()
    {
        List<MourneveilNightOrder> orders = EnsureOrderList();
        long now = DateTime.UtcNow.Ticks;
        bool autoResolved = false;
        int bloodDeltaTotal = 0;
        int suspicionDeltaTotal = 0;
        int finished = 0;
        List<string> levelUps = new List<string>();
        for (int i = orders.Count - 1; i >= 0; i--)
        {
            MourneveilNightOrder order = orders[i];
            if (order == null) { orders.RemoveAt(i); autoResolved = true; continue; }

            // A legacy v1.2 or v1.2b order has eventKind == 0 and works unchanged.
            if (order.whisperEventKind != 0 && order.whisperDecision == 0 &&
                (now >= order.whisperDeadlineUtcTicks || now >= order.finishUtcTicks))
            {
                order.whisperDecision = 1;
                autoResolved = true;
            }
            if (order.finishUtcTicks > now) continue;

            int amount = Mathf.Max(0, order.rewardAmount);
            int extraBlood = 0;
            int extraSuspicion = 0;
            GetWhisperModifiers(order, out extraBlood, out extraSuspicion);
            float oldBlood = parkGame.State.blood;
            float oldSuspicion = parkGame.State.suspicion;
            if (order.kind == 0) parkGame.State.blood += amount;
            else if (order.kind == 1)
                parkGame.State.suspicion = Mathf.Max(0f, oldSuspicion - amount);

            // Apply all effects ONCE, at mission completion, together with removing
            // the order from the persistent list. No mid-mission double rewards.
            parkGame.State.blood = Mathf.Max(0f, parkGame.State.blood + extraBlood);
            parkGame.State.suspicion = Mathf.Clamp(
                parkGame.State.suspicion + extraSuspicion, 0f, 100f);
            bloodDeltaTotal += Mathf.RoundToInt(parkGame.State.blood - oldBlood);
            suspicionDeltaTotal += Mathf.RoundToInt(parkGame.State.suspicion - oldSuspicion);
            string levelUp = AwardLegacyExperience(order);
            if (!string.IsNullOrEmpty(levelUp)) levelUps.Add(levelUp);
            orders.RemoveAt(i);
            finished++;
        }
        if (finished > 0)
        {
            string message = finished + " night order" + (finished == 1 ? "" : "s") +
                " completed. Blood " + Signed(bloodDeltaTotal) +
                "; Suspicion " + Signed(suspicionDeltaTotal) + ".";
            if (levelUps.Count > 0)
                message += " LEVEL UP: " + string.Join(" ", levelUps.ToArray());
            parkGame.State.lastNightOrderReport = message;
            parkGame.CommitNightOrderChange(message);
            ShowNote(message);
            if (ready) RefreshUI();
        }
        else if (autoResolved)
        {
            // Persist cautious choices without touching current Blood / Suspicion.
            parkGame.CommitNightOrderChange("");
            if (ready) RefreshUI();
        }
    }

    private static string Signed(int value)
    {
        return value > 0 ? "+" + value : value.ToString();
    }

    // Every event has a cautious (no extra effect) and a meaningful risky option.
    private static void GetWhisperModifiers(MourneveilNightOrder order,
        out int blood, out int suspicion)
    {
        blood = 0;
        suspicion = 0;
        if (order == null || order.whisperDecision != 2) return;
        switch (order.whisperEventKind)
        {
            case 1: blood = 25; suspicion = 6; break;  // Sealed Carriage
            case 2: blood = 18; suspicion = 8; break;  // Hunter Patrol
            case 3: blood = -12; suspicion = -8; break; // Patrol Ledger
            case 4: blood = 15; suspicion = 4; break;  // Rumour Broker
        }
    }

    private static string WhisperTitleFor(int kind)
    {
        switch (kind)
        {
            case 1: return "THE SEALED CARRIAGE";
            case 2: return "A LANTERN IN THE FOG";
            case 3: return "THE PATROL LEDGER";
            case 4: return "THE RUMOUR BROKER";
            default: return "WHISPERS IN THE DARK";
        }
    }

    private static string WhisperDescriptionFor(int kind)
    {
        switch (kind)
        {
            case 1: return "Your Hunter found an unguarded carriage with a blood cache.";
            case 2: return "A patrol passes nearby. A richer haul lies beyond it.";
            case 3: return "Your Spy can destroy records of the House, at a price.";
            case 4: return "A broker offers payment for a dangerous secret.";
            default: return "A whisper fades in the corridors.";
        }
    }

    private static string WhisperRiskFor(int kind)
    {
        switch (kind)
        {
            case 1: return "SEARCH: +25 BLOOD / +6 SUSPICION";
            case 2: return "PRESS ON: +18 BLOOD / +8 SUSPICION";
            case 3: return "DESTROY: -12 BLOOD / -8 SUSPICION";
            case 4: return "TRADE: +15 BLOOD / +4 SUSPICION";
            default: return "TAKE THE RISK";
        }
    }

    private MourneveilNightOrder GetAwaitingWhisper()
    {
        long now = DateTime.UtcNow.Ticks;
        MourneveilNightOrder earliest = null;
        foreach (MourneveilNightOrder order in EnsureOrderList())
        {
            if (order == null || order.whisperEventKind == 0 ||
                order.whisperDecision != 0 || order.whisperReadyUtcTicks > now ||
                order.whisperDeadlineUtcTicks <= now || order.finishUtcTicks <= now)
                continue;
            if (earliest == null || order.whisperDeadlineUtcTicks < earliest.whisperDeadlineUtcTicks)
                earliest = order;
        }
        return earliest;
    }

    private void DecideWhisper(int decision)
    {
        ProcessCompletedMissions(); // Never accept an expired choice.
        MourneveilNightOrder order = GetAwaitingWhisper();
        if (order == null) { RefreshUI(); return; }
        order.whisperDecision = decision;
        ParkFollower servant = parkGame.GetFollower(order.followerId);
        string name = servant == null ? "A servant" : servant.title;
        string message = name + " chose " + (decision == 2 ? "a risky path" : "a cautious path") +
            " during " + WhisperTitleFor(order.whisperEventKind) + ".";
        // Save the CHOICE. Actual effects are applied only once at completion.
        parkGame.CommitNightOrderChange(message);
        ShowNote(message + " Consequences apply when the mission ends.");
        RefreshUI();
    }

#if UNITY_EDITOR
    [ContextMenu("DEV: Trigger a Whispers event now")]
    private void DevTriggerWhisper()
    {
        if (parkGame == null || parkGame.State == null) return;
        ProcessCompletedMissions();
        MourneveilNightOrder order = null;
        foreach (MourneveilNightOrder item in EnsureOrderList())
            if (item != null && item.finishUtcTicks > DateTime.UtcNow.Ticks)
            { order = item; break; }
        if (order == null)
        {
            Debug.LogWarning("[Mourneveil Whispers] Dispatch a Night Order first.");
            return;
        }
        long now = DateTime.UtcNow.Ticks;
        order.whisperEventKind = order.kind == 0 ? 1 : 3;
        order.whisperReadyUtcTicks = now - TimeSpan.TicksPerSecond;
        order.whisperDeadlineUtcTicks = Math.Min(order.finishUtcTicks,
            now + 60L * TimeSpan.TicksPerSecond);
        order.whisperDecision = 0;
        parkGame.CommitNightOrderChange("");
        ShowNote("A Whisper is waiting. Open NIGHT ORDERS to choose.");
        RefreshUI();
    }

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
        CloseTalentCard();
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
        MourneveilNightOrder awaitingWhisper = GetAwaitingWhisper();
        deskCaption.text = awaitingWhisper != null ? "NIGHT ORDERS  [EVENT]"
            : (active > 0 ? "NIGHT ORDERS  (" + active + " ACTIVE)" : "NIGHT ORDERS");
        RefreshWhisperCard(awaitingWhisper);

        hunterChoiceCaption.text = hunter == null
            ? "NO FREE HUNTER  /  ASSIGN ONE IN SERVANTS"
            : (string.IsNullOrEmpty(hunter.title) ? "Vampire #" + hunter.id : hunter.title) +
              "  /  " + LegacyProgress(hunter) + "\nSTR " + hunter.strength +
              "   STE " + hunter.stealth;
        spyChoiceCaption.text = spy == null
            ? "NO FREE SPY  /  ASSIGN ONE IN SERVANTS"
            : (string.IsNullOrEmpty(spy.title) ? "Vampire #" + spy.id : spy.title) +
              "  /  " + LegacyProgress(spy) + "\nSTE " + spy.stealth +
              "   INT " + spy.intelligence;
        hunterCaption.text = hunter == null ? "SEND HUNTER"
            : "SEND HUNTER   /   +" + CalculateReward(0, hunter) + " BLOOD   +" +
              hunterExperiencePerOrder + " XP";
        spyCaption.text = spy == null ? "SEND SPY"
            : "SEND SPY   /   -" + CalculateReward(1, spy) + " SUSPICION   +" +
              spyExperiencePerOrder + " XP";

        hunterSectionLabel.text = "BLOOD EXPEDITION  /  " +
            DurationLabel(CalculateDurationSeconds(0, hunter)) + "  /  STR + STE";
        spySectionLabel.text = "SILENT NETWORK  /  " +
            DurationLabel(CalculateDurationSeconds(1, spy)) + "  /  STE + INT";
        hunterTalentCaption.text = TalentButtonText(hunter, ParkFollowerRole.Hunter);
        spyTalentCaption.text = TalentButtonText(spy, ParkFollowerRole.Spy);
        hunterTalentButton.interactable = CanChooseTalent(hunter, ParkFollowerRole.Hunter);
        spyTalentButton.interactable = CanChooseTalent(spy, ParkFollowerRole.Spy);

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
                .Append(ally == null ? "" : "LV " + GetLegacyLevel(ally) + "  /  ")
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

    private void RefreshWhisperCard(MourneveilNightOrder awaiting)
    {
        if (whisperCard == null) return;
        displayedWhisper = awaiting;
        whisperCard.SetActive(awaiting != null);
        if (awaiting == null) return;
        ParkFollower ally = parkGame.GetFollower(awaiting.followerId);
        string name = ally == null ? "A servant" : ally.title;
        whisperTitle.text = WhisperTitleFor(awaiting.whisperEventKind);
        whisperBody.text = name + ": " + WhisperDescriptionFor(awaiting.whisperEventKind);
        whisperCautiousLabel.text = "PLAY SAFE (NO EXTRA EFFECT)";
        whisperRiskLabel.text = WhisperRiskFor(awaiting.whisperEventKind);
        long left = Math.Max(0L, awaiting.whisperDeadlineUtcTicks - DateTime.UtcNow.Ticks);
        int secondsLeft = (int)Math.Ceiling(left / (double)TimeSpan.TicksPerSecond);
        whisperTimeLeft.text = "AUTO-SAFE IN " + (secondsLeft / 60) + ":" +
            (secondsLeft % 60).ToString("00") + "  /  Ignoring this event is OK.";
        whisperCautiousButton.interactable = true;
        whisperRiskButton.interactable = true;
    }

    private void BuildUI()
    {
        // An unobtrusive scene trigger — nothing covers the artwork by default.
        deskButton = ButtonAt(castleRoot, "Night Orders Desk", "NIGHT ORDERS",
            1075f, 916f, 280f, 52f, TogglePinnedPanel, InkFaint);
        deskCaption = deskButton.GetComponentInChildren<TMP_Text>(true);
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
        Label(drawer, "Order Explanation", "Choose a servant. Missions give XP and improve future rewards.",
            17, Muted, TextAlignmentOptions.Left, 22f, 67f, 492f, 44f);
        ButtonAt(drawer, "Close Orders", "X", 486f, 21f, 42f, 39f, HidePanel, Burgundy);

        hunterSectionLabel = Label(drawer, "Hunter Section", "BLOOD EXPEDITION",
            17, Gold, TextAlignmentOptions.Left, 22f, 122f, 377f, 43f);
        hunterTalentButton = ButtonAt(drawer, "Choose Hunter Talent", "TALENT AT LV 3",
            402f, 124f, 124f, 35f, () => OpenTalentCard(ParkFollowerRole.Hunter), InkFaint);
        hunterTalentCaption = hunterTalentButton.GetComponentInChildren<TMP_Text>(true);
        hunterTalentCaption.fontSize = 11f;
        hunterPrevButton = ButtonAt(drawer, "Previous Hunter", "PREV", 22f, 166f,
            58f, 43f, () => CycleServant(ParkFollowerRole.Hunter, -1), InkFaint);
        hunterChoiceCaption = Label(drawer, "Selected Hunter", "", 13, Gold,
            TextAlignmentOptions.Center, 85f, 166f, 378f, 43f);
        hunterNextButton = ButtonAt(drawer, "Next Hunter", "NEXT", 468f, 166f,
            58f, 43f, () => CycleServant(ParkFollowerRole.Hunter, +1), InkFaint);
        hunterButton = ButtonAt(drawer, "Send Selected Hunter", "SEND HUNTER", 22f, 219f,
            504f, 49f, () => Dispatch(0), Burgundy);
        hunterCaption = hunterButton.GetComponentInChildren<TMP_Text>(true);

        spySectionLabel = Label(drawer, "Spy Section", "SILENT NETWORK",
            17, Gold, TextAlignmentOptions.Left, 22f, 284f, 377f, 43f);
        spyTalentButton = ButtonAt(drawer, "Choose Spy Talent", "TALENT AT LV 3",
            402f, 286f, 124f, 35f, () => OpenTalentCard(ParkFollowerRole.Spy), InkFaint);
        spyTalentCaption = spyTalentButton.GetComponentInChildren<TMP_Text>(true);
        spyTalentCaption.fontSize = 11f;
        spyPrevButton = ButtonAt(drawer, "Previous Spy", "PREV", 22f, 327f,
            58f, 43f, () => CycleServant(ParkFollowerRole.Spy, -1), InkFaint);
        spyChoiceCaption = Label(drawer, "Selected Spy", "", 13, Gold,
            TextAlignmentOptions.Center, 85f, 327f, 378f, 43f);
        spyNextButton = ButtonAt(drawer, "Next Spy", "NEXT", 468f, 327f,
            58f, 43f, () => CycleServant(ParkFollowerRole.Spy, +1), InkFaint);
        spyButton = ButtonAt(drawer, "Send Selected Spy", "SEND SPY", 22f, 380f,
            504f, 49f, () => Dispatch(1), Burgundy);
        spyCaption = spyButton.GetComponentInChildren<TMP_Text>(true);

        activeMissionText = Label(drawer, "Active Night Orders", "", 16, Gold,
            TextAlignmentOptions.Left, 24f, 448f, 496f, 114f);
        noteText = Label(drawer, "Night Order Hint", "", 15, Muted,
            TextAlignmentOptions.Left, 24f, 579f, 495f, 56f);

        // The Whispers card only appears inside the already-open drawer.
        // It covers the lower mission summary only WHILE a real decision awaits.
        RectTransform cardRect = RectAt(drawer, "Whispers Event Card", 14f, 438f, 520f, 201f);
        Image cardBg = cardRect.gameObject.AddComponent<Image>();
        cardBg.color = new Color(0.24f, 0.08f, 0.14f, 1f);
        whisperCard = cardRect.gameObject;
        whisperTitle = Label(cardRect, "Whisper Title", "", 19, Gold,
            TextAlignmentOptions.Left, 12f, 8f, 492f, 30f);
        whisperBody = Label(cardRect, "Whisper Description", "", 15, Muted,
            TextAlignmentOptions.Left, 12f, 40f, 490f, 62f);
        whisperCautiousButton = ButtonAt(cardRect, "Choose Cautious", "PLAY SAFE", 12f, 112f,
            243f, 59f, () => DecideWhisper(1), InkFaint);
        whisperCautiousLabel = whisperCautiousButton.GetComponentInChildren<TMP_Text>(true);
        whisperCautiousLabel.fontSize = 13f;
        whisperRiskButton = ButtonAt(cardRect, "Choose Risk", "TAKE THE RISK", 265f, 112f,
            243f, 59f, () => DecideWhisper(2), Burgundy);
        whisperRiskLabel = whisperRiskButton.GetComponentInChildren<TMP_Text>(true);
        whisperRiskLabel.fontSize = 13f;
        whisperTimeLeft = Label(cardRect, "Whisper Timeout Note", "",
            12, Muted, TextAlignmentOptions.Center, 12f, 178f, 496f, 19f);
        whisperCard.SetActive(false);

        // LV 3 talent selection remains INSIDE the existing drawer. No new overlay
        // on the castle or park scene, and hover/click behavior stays unchanged.
        RectTransform talentRect = RectAt(drawer, "Bloodline Talent Choice", 12f, 100f,
            524f, 537f);
        Image talentBg = talentRect.gameObject.AddComponent<Image>();
        talentBg.color = new Color(0.13f, 0.045f, 0.085f, 1f);
        talentBg.raycastTarget = true;
        talentCard = talentRect.gameObject;
        talentCardTitle = Label(talentRect, "Talent Title", "BLOODLINE TALENT",
            22, Gold, TextAlignmentOptions.Left, 18f, 17f, 400f, 42f);
        ButtonAt(talentRect, "Close Talent Choice", "X", 464f, 16f,
            42f, 38f, CloseTalentCard, Burgundy);
        talentCardDescription = Label(talentRect, "Talent Explanation", "",
            17, Muted, TextAlignmentOptions.Left, 18f, 79f, 485f, 93f);
        talentOptionA = ButtonAt(talentRect, "Choose First Talent", "",
            20f, 184f, 484f, 100f, () => ChooseTalent(1), Burgundy);
        talentOptionALabel = talentOptionA.GetComponentInChildren<TMP_Text>(true);
        talentOptionALabel.fontSize = 17f;
        talentOptionB = ButtonAt(talentRect, "Choose Second Talent", "",
            20f, 298f, 484f, 100f, () => ChooseTalent(2), Burgundy);
        talentOptionBLabel = talentOptionB.GetComponentInChildren<TMP_Text>(true);
        talentOptionBLabel.fontSize = 17f;
        Label(talentRect, "Talent Permanence", 
            "A talent applies only to its matching role. Changing role can unlock a new choice.",
            14, Muted, TextAlignmentOptions.Left, 21f, 415f, 479f, 91f);
        talentCard.SetActive(false);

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
