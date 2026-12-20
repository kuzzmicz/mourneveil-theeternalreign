using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Mourneveil Park v0.9b — stealth-friendly hunter in the v0.8 UI park.
// Attach to _ParkSystems. Do NOT attach a SpriteRenderer or create Hunter_NPC manually.
// Requires the existing MourneveilParkGame, MourneveilParkUI, MourneveilParkPlayer scripts.
[DisallowMultipleComponent]
public sealed class MourneveilHunter : MonoBehaviour
{
    public enum HunterState { Patrol, Investigate, Chase, Search, Confrontation }
    public enum EscapeChoice { BreakAway, Mesmerize, Yield }
    public const float MesmerismCost = 12f;
    public const float BreakAwaySuspicion = 4f;
    public const float BreakAwayExtraBloodLoss = 15f;
    public const float MesmerismSuspicion = -8f;

    // Integer percentages: a uniform roll in [0, 100) exactly matches the UI.
    public static int EscapeChance(EscapeChoice choice, float suspicion, float soul)
    {
        suspicion = Mathf.Clamp(suspicion, 0f, 100f);
        soul = Mathf.Clamp(soul, 0f, 100f);
        switch (choice)
        {
            case EscapeChoice.BreakAway:
                return Mathf.Clamp(Mathf.RoundToInt(92f - 0.55f * suspicion), 15, 85);
            case EscapeChoice.Mesmerize:
                return Mathf.Clamp(Mathf.RoundToInt(35f + 0.55f * soul - 0.20f * suspicion), 10, 90);
            default: return 0; // Yield guarantees capture rather than rolling for escape.
        }
    }

    public float CaptureBloodPenalty { get { return Mathf.Max(0f, bloodPenalty); } }
    public float CaptureSuspicionPenalty { get { return Mathf.Max(0f, suspicionPenalty); } }
    private int breakAwayChance;
    private int mesmerizeChance;

    [Header("References")]
    [SerializeField] private MourneveilParkGame parkGame;

    [Header("Hunter sprites — optional single-frame fallbacks")]
    [SerializeField] private Sprite idleRight;
    [SerializeField] private Sprite idleLeft;
    [SerializeField] private Sprite runRight;
    [SerializeField] private Sprite runLeft;

    [Header("Animation frames — four sprites per direction")]
    [SerializeField] private Sprite[] walkRightFrames = new Sprite[4];
    [SerializeField] private Sprite[] walkLeftFrames = new Sprite[4];
    [SerializeField] private Sprite[] runRightFrames = new Sprite[4];
    [SerializeField] private Sprite[] runLeftFrames = new Sprite[4];
    [SerializeField, Range(0.06f, 0.4f)] private float walkFrameTime = 0.18f;
    [SerializeField, Range(0.06f, 0.4f)] private float runFrameTime = 0.12f;

    [Header("Spawn / patrol — local park UI coordinates")]
    [SerializeField, Range(0f, 100f)] private float suspicionToAppear = 50f;
    [SerializeField, Range(0f, 100f)] private float suspicionToLeave = 25f;
    [SerializeField] private float leftEdge = -500f;
    [SerializeField] private float rightEdge = 500f;
    [SerializeField] private float pathY = 100f;
    [SerializeField, Min(10f)] private float patrolSpeed = 110f;
    [SerializeField, Min(10f)] private float chaseSpeed = 205f;

    [Header("Stealth — directional vision, not a 360-degree circle")]
    [SerializeField, Min(30f)] private float visionRange = 190f;
    [SerializeField, Min(20f)] private float verticalVisionRange = 115f;
    [SerializeField, Range(0.1f, 1f)] private float sneakVisionMultiplier = 0.42f;
    [SerializeField, Range(1f, 2f)] private float sprintVisionMultiplier = 1.15f;
    [SerializeField, Min(0f)] private float sprintHearingRange = 85f;
    [SerializeField, Range(0.1f, 2f)] private float walkDetectionPerSecond = 0.62f;
    [SerializeField, Range(0.05f, 1f)] private float sneakDetectionPerSecond = 0.17f;
    [SerializeField, Range(0.3f, 3f)] private float sprintDetectionPerSecond = 1.3f;
    [SerializeField, Range(0.1f, 2f)] private float awarenessDecayPerSecond = 0.75f;
    [SerializeField, Range(0.1f, 0.9f)] private float investigateThreshold = 0.30f;
    [SerializeField, Min(0.5f)] private float investigateDuration = 2.2f;
    [SerializeField, Min(0.5f)] private float loseSightDuration = 2.0f;

    [Header("v1.9.3 — memory and search")]
    [SerializeField, Min(10f)] private float investigateSpeed = 145f;
    [SerializeField, Min(10f)] private float searchRadius = 95f;
    [SerializeField, Min(0.5f)] private float searchDuration = 5f;
    [SerializeField, Min(0f)] private float witnessReportRange = 260f;
    private float searchTimer;
    private int searchSide;
    private bool pendingReport;
    private Vector2 reportPosition;
    private float reportExpiresAt;

    [Header("Only an alerted hunter can capture Lucien")]
    [SerializeField, Min(15f)] private float catchRange = 48f;
    [SerializeField, Min(0f)] private float bloodPenalty = 30f;
    [SerializeField, Min(0f)] private float suspicionPenalty = 10f;
    [SerializeField, Min(1f)] private float afterCatchCooldown = 7f;
    [SerializeField, Min(0f)] private float spawnGraceSeconds = 2.5f;

    [Header("Visuals")]
    [SerializeField] private bool showAwarenessIcon = true;

    private RectTransform hunterRect;
    private Image hunterImage;
    private TextMeshProUGUI awarenessLabel;
    private MourneveilParkPlayer lucien;
    private MourneveilParkUI parkUI;
    private HunterState currentState = HunterState.Patrol;
    private int direction = 1;
    private float awareness;
    private float investigateTimer;
    private float lostSightTimer;
    private float catchCooldown;
    private float spawnGrace;
    private float animationTimer;
    private Vector2 lastKnownPosition;
    private bool isActive;
    private bool setupComplete;

    public HunterState CurrentState { get { return currentState; } }
    public bool IsVisible { get { return isActive; } }
    public float Awareness { get { return awareness; } }

    private IEnumerator Start()
    {
        if (parkGame == null) parkGame = GetComponent<MourneveilParkGame>();
        if (parkGame == null)
        {
            Debug.LogError("[Mourneveil Hunter] Assign Park Game on _ParkSystems.");
            yield break;
        }
        parkUI = parkGame.GetComponent<MourneveilParkUI>();

        // The entire park UI is generated at runtime. Wait for Lucien to exist.
        RectTransform parkArea = null;
        for (int attempt = 0; attempt < 180; attempt++)
        {
            GameObject parkObject = GameObject.Find("Moonlit Park");
            if (parkObject != null)
            {
                parkArea = parkObject.GetComponent<RectTransform>();
                Transform playerObject = parkObject.transform.Find("Lucien_Player");
                if (parkArea != null && playerObject != null)
                    lucien = playerObject.GetComponent<MourneveilParkPlayer>();
            }
            if (parkArea != null && lucien != null) break;
            yield return null;
        }
        if (parkArea == null || lucien == null)
        {
            Debug.LogError("[Mourneveil Hunter] Moonlit Park / Lucien_Player not found.");
            yield break;
        }

        GameObject hunterObject = new GameObject("Hunter_NPC", typeof(RectTransform), typeof(Image));
        hunterRect = hunterObject.GetComponent<RectTransform>();
        hunterRect.SetParent(parkArea, false);
        // Keep Lucien visually in front of the hunter if their sprites overlap.
        hunterRect.SetSiblingIndex(lucien.transform.GetSiblingIndex());
        hunterRect.anchorMin = new Vector2(0.5f, 0f);
        hunterRect.anchorMax = new Vector2(0.5f, 0f);
        hunterRect.pivot = new Vector2(0.5f, 0f);
        hunterRect.sizeDelta = new Vector2(98f, 175f);
        hunterRect.anchoredPosition = new Vector2(leftEdge, pathY);
        hunterImage = hunterObject.GetComponent<Image>();
        hunterImage.sprite = idleRight != null ? idleRight : idleLeft;
        hunterImage.preserveAspect = true;
        hunterImage.raycastTarget = false;

        // An unobtrusive awareness symbol over the hunter's hat.
        GameObject statusObject = new GameObject("Hunter Awareness Icon", typeof(RectTransform), typeof(TextMeshProUGUI));
        RectTransform statusRect = statusObject.GetComponent<RectTransform>();
        statusRect.SetParent(hunterRect, false);
        statusRect.anchorMin = new Vector2(0.5f, 1f);
        statusRect.anchorMax = new Vector2(0.5f, 1f);
        statusRect.pivot = new Vector2(0.5f, 0.5f);
        statusRect.sizeDelta = new Vector2(100f, 30f);
        statusRect.anchoredPosition = new Vector2(0f, 15f);
        awarenessLabel = statusObject.GetComponent<TextMeshProUGUI>();
        awarenessLabel.fontSize = 25;
        awarenessLabel.fontStyle = FontStyles.Bold;
        awarenessLabel.alignment = TextAlignmentOptions.Center;
        awarenessLabel.raycastTarget = false;
        awarenessLabel.text = "";

        hunterObject.SetActive(false);
        setupComplete = true;
        Debug.Log("[Mourneveil Hunter] v0.9b ready: stealth vision / awareness enabled.");
    }

    private void Update()
    {
        if (!setupComplete || parkGame == null || lucien == null) return;

        // A modal is a separate state; no movement, despawn or AI timers here.
        if (currentState == HunterState.Confrontation) return;

        float dt = Time.deltaTime;
        catchCooldown = Mathf.Max(0f, catchCooldown - dt);
        spawnGrace = Mathf.Max(0f, spawnGrace - dt);

        if (!isActive)
        {
            if (parkGame.State.suspicion >= suspicionToAppear) Spawn();
            else return;
        }
        else if (suspicionToLeave < suspicionToAppear && parkGame.State.suspicion <= suspicionToLeave)
        {
            Despawn();
            return;
        }

        // Do not attack during dialog or an active human encounter.
        if (lucien.EncounterActive)
        {
            UpdateVisual(dt);
            return;
        }

        Vector2 playerPosition = lucien.ParkPosition;
        bool canSee = spawnGrace <= 0f && CanSee(playerPosition);
        bool hearsSprinting = spawnGrace <= 0f && lucien.IsSprinting && lucien.IsMoving &&
                              Vector2.Distance(hunterRect.anchoredPosition, playerPosition) <= sprintHearingRange;

        if (canSee)
        {
            lastKnownPosition = playerPosition;
            float rate = lucien.IsSneaking ? sneakDetectionPerSecond :
                         (lucien.IsSprinting ? sprintDetectionPerSecond : walkDetectionPerSecond);
            awareness = Mathf.Clamp01(awareness + dt * rate);
        }
        else if (hearsSprinting)
        {
            lastKnownPosition = playerPosition;
            awareness = Mathf.Max(awareness, investigateThreshold);
        }
        else awareness = Mathf.Clamp01(awareness - dt * awarenessDecayPerSecond);

        // Witnesses report the place of the incident, never live player coordinates.
        if (pendingReport && Time.time > reportExpiresAt) pendingReport = false;
        if (pendingReport && spawnGrace <= 0f)
        {
            pendingReport = false;
            if (!canSee && currentState != HunterState.Chase &&
                Vector2.Distance(hunterRect.anchoredPosition, reportPosition) <= witnessReportRange)
            {
                lastKnownPosition = reportPosition;
                BeginInvestigation("The hunter investigates a witness report.");
            }
        }

        switch (currentState)
        {
            case HunterState.Patrol:
                if (awareness >= investigateThreshold || hearsSprinting)
                    BeginInvestigation("The hunter noticed suspicious activity...");
                else
                {
                    MoveX(direction * patrolSpeed * dt);
                    if (hunterRect.anchoredPosition.x >= rightEdge) direction = -1;
                    else if (hunterRect.anchoredPosition.x <= leftEdge) direction = 1;
                }
                break;
            case HunterState.Investigate:
                if (canSee && awareness >= 1f) { BeginChase(); break; }
                if (canSee || hearsSprinting) investigateTimer = investigateDuration;
                if (MoveTowardX(lastKnownPosition.x, investigateSpeed, dt) && !canSee && !hearsSprinting)
                {
                    investigateTimer -= dt;
                    if (investigateTimer <= 0f) BeginSearch();
                }
                break;
            case HunterState.Chase:
                if (canSee) lostSightTimer = loseSightDuration;
                else lostSightTimer -= dt;
                MoveTowardX(lastKnownPosition.x, chaseSpeed, dt);
                if (spawnGrace <= 0f && catchCooldown <= 0f && canSee &&
                    Vector2.Distance(hunterRect.anchoredPosition, playerPosition) <= catchRange)
                { CatchLucien(); break; }
                if (lostSightTimer <= 0f) BeginSearch();
                break;
            case HunterState.Search:
                if (canSee && awareness >= 1f) { BeginChase(); break; }
                if (hearsSprinting || (canSee && awareness >= investigateThreshold))
                { BeginInvestigation("The hunter found a new clue."); break; }
                searchTimer -= dt;
                if (searchTimer <= 0f)
                {
                    currentState = HunterState.Patrol;
                    awareness = 0f;
                    Log("The hunter lost the trail and resumes patrol.");
                    break;
                }
                float target = Mathf.Clamp(lastKnownPosition.x + searchSide * searchRadius, leftEdge, rightEdge);
                if (MoveTowardX(target, investigateSpeed, dt)) searchSide = -searchSide;
                break;
        }

        UpdateVisual(dt);
    }

    public void ReportWitness(Vector2 incidentPosition)
    {
        reportPosition = incidentPosition;
        reportExpiresAt = Time.time + 8f;
        pendingReport = true;
    }

    private void BeginInvestigation(string message)
    {
        currentState = HunterState.Investigate;
        investigateTimer = investigateDuration;
        Log(message);
    }

    private void BeginChase()
    {
        currentState = HunterState.Chase;
        lostSightTimer = loseSightDuration;
        Log("The hunter spotted Lucien! Run or break line of sight!");
    }

    private void BeginSearch()
    {
        currentState = HunterState.Search;
        searchTimer = searchDuration;
        searchSide = direction;
        awareness = Mathf.Min(awareness, investigateThreshold);
        Log("The hunter searches the last known area...");
    }

    private bool MoveTowardX(float targetX, float speed, float dt)
    {
        targetX = Mathf.Clamp(targetX, leftEdge, rightEdge);
        Face(targetX);
        Vector2 position = hunterRect.anchoredPosition;
        position.x = Mathf.MoveTowards(position.x, targetX, speed * dt);
        hunterRect.anchoredPosition = position;
        return Mathf.Abs(position.x - targetX) <= 0.01f;
    }

    private bool CanSee(Vector2 playerPosition)
    {
        Vector2 offset = playerPosition - hunterRect.anchoredPosition;

        // Rear blind spot: sneaking behind a patrol is now a real tactic.
        if (offset.x * direction < -6f) return false;

        // Being above/below the patrol path can avoid his line of sight.
        float verticalDistance = Mathf.Abs(offset.y);
        if (verticalDistance > verticalVisionRange) return false;

        float multiplier = lucien.IsSneaking ? sneakVisionMultiplier :
                           (lucien.IsSprinting ? sprintVisionMultiplier : 1f);
        float verticalFactor = Mathf.Lerp(1f, 0.65f, verticalDistance / verticalVisionRange);
        float effectiveRange = visionRange * multiplier * verticalFactor;
        return offset.sqrMagnitude <= effectiveRange * effectiveRange;
    }

    private void Spawn()
    {
        isActive = true;
        currentState = HunterState.Patrol;
        awareness = 0f;
        animationTimer = 0f;
        // Spawn at the edge farther from Lucien to avoid surprise instant captures.
        bool playerOnLeft = lucien.ParkPosition.x < 0f;
        hunterRect.anchoredPosition = new Vector2(playerOnLeft ? rightEdge : leftEdge, pathY);
        direction = playerOnLeft ? -1 : 1; // Face into the park.
        lastKnownPosition = hunterRect.anchoredPosition;
        spawnGrace = spawnGraceSeconds;
        catchCooldown = Mathf.Max(catchCooldown, spawnGraceSeconds);
        hunterRect.gameObject.SetActive(true);
        UpdateVisual(0f);
        Log("A hunter patrol enters the park. Stay out of his sight.");
    }

    private void Despawn()
    {
        isActive = false;
        pendingReport = false;
        awareness = 0f;
        hunterRect.gameObject.SetActive(false);
        Log("The hunter patrol leaves the area.");
    }

    private void MoveX(float dx)
    {
        Vector2 position = hunterRect.anchoredPosition;
        position.x = Mathf.Clamp(position.x + dx, leftEdge, rightEdge);
        hunterRect.anchoredPosition = position;
    }

    private void Face(float targetX)
    {
        if (targetX > hunterRect.anchoredPosition.x + 1f) direction = 1;
        else if (targetX < hunterRect.anchoredPosition.x - 1f) direction = -1;
    }

    private void CatchLucien()
    {
        if (currentState == HunterState.Confrontation) return;
        ParkProgress progress = parkGame.State;
        breakAwayChance = EscapeChance(EscapeChoice.BreakAway, progress.suspicion, progress.soulIntegrity);
        mesmerizeChance = EscapeChance(EscapeChoice.Mesmerize, progress.suspicion, progress.soulIntegrity);
        currentState = HunterState.Confrontation;
        UpdateVisual(0f);

        if (parkUI != null && parkUI.TryOpenHunterEncounter(this, breakAwayChance, mesmerizeChance))
            return;

        // Preserve the original capture consequence if UI is unavailable.
        ResolveEncounter(EscapeChoice.Yield, out _, out _);
        FinishEncounter();
    }

    // Only one resolution per confrontation; UI displays a separate result screen.
    private bool encounterResolved;
    public bool ResolveEncounter(EscapeChoice choice, out bool escaped, out string message)
    {
        escaped = false;
        message = "";
        if (currentState != HunterState.Confrontation || encounterResolved || parkGame == null)
            return false;
        if (choice != EscapeChoice.BreakAway && choice != EscapeChoice.Mesmerize &&
            choice != EscapeChoice.Yield) return false;

        ParkProgress progress = parkGame.State;
        float soulCost = choice == EscapeChoice.Mesmerize ? MesmerismCost : 0f;
        if (progress.soulIntegrity < soulCost) return false;
        encounterResolved = true;
        int chance = choice == EscapeChoice.BreakAway ? breakAwayChance : mesmerizeChance;
        escaped = choice != EscapeChoice.Yield && Random.Range(0, 100) < chance;
        float bloodLoss = escaped ? 0f : CaptureBloodPenalty +
            (choice == EscapeChoice.BreakAway ? BreakAwayExtraBloodLoss : 0f);
        float suspicionChange = !escaped ? CaptureSuspicionPenalty :
            choice == EscapeChoice.BreakAway ? BreakAwaySuspicion : MesmerismSuspicion;
        string narrative = choice == EscapeChoice.Yield
            ? "Lucien refuses to risk his remaining strength. The hunter wounds him, but he escapes."
            : choice == EscapeChoice.BreakAway
                ? (escaped ? "Lucien slips from the hunter's grasp and disappears into the fog."
                           : "The hunter anticipates Lucien's escape and wounds him.")
                : (escaped ? "The hunter's gaze grows distant. Lucien vanishes into the night."
                           : "The hunter resists Lucien's mind magic and wounds him.");
        message = parkGame.ApplyHunterEncounterResult(bloodLoss, soulCost, suspicionChange, narrative);
        Debug.Log("[Mourneveil Hunter] " + message);
        return true;
    }

    public void FinishEncounter()
    {
        if (currentState != HunterState.Confrontation || !encounterResolved) return;
        encounterResolved = false;
        currentState = HunterState.Patrol;
        awareness = 0f;
        investigateTimer = 0f;
        lostSightTimer = 0f;
        searchTimer = 0f;
        pendingReport = false;
        catchCooldown = afterCatchCooldown;
        spawnGrace = spawnGraceSeconds;
        bool playerOnLeft = lucien.ParkPosition.x < 0f;
        hunterRect.anchoredPosition = new Vector2(playerOnLeft ? rightEdge : leftEdge, pathY);
        lastKnownPosition = hunterRect.anchoredPosition;
        direction = playerOnLeft ? -1 : 1;
        UpdateVisual(0f);
    }

    [ContextMenu("DEV: Open hunter confrontation")]
    private void TestEncounter()
    {
        if (!Application.isPlaying || !isActive || !setupComplete || lucien == null ||
            lucien.EncounterActive || currentState == HunterState.Confrontation || !isActiveAndEnabled)
        {
            Debug.LogWarning("[Mourneveil Hunter] Wait for the hunter to spawn and finish other encounters.");
            return;
        }
        CatchLucien();
    }

    private void UpdateVisual(float dt)
    {
        if (hunterImage == null || hunterRect == null) return;
        bool isRunning = currentState == HunterState.Chase;
        animationTimer += dt;
        Sprite[] frames = isRunning
            ? (direction > 0 ? runRightFrames : runLeftFrames)
            : (direction > 0 ? walkRightFrames : walkLeftFrames);
        float frameTime = isRunning ? runFrameTime : walkFrameTime;
        int frame = Mathf.FloorToInt(animationTimer / frameTime) % 4;
        Sprite sprite = GetFrame(frames, frame);
        bool flip = false;
        if (sprite == null)
        {
            Sprite[] opposite = isRunning
                ? (direction > 0 ? runLeftFrames : runRightFrames)
                : (direction > 0 ? walkLeftFrames : walkRightFrames);
            sprite = GetFrame(opposite, frame);
            flip = sprite != null;
        }
        if (sprite == null)
        {
            sprite = isRunning
                ? (direction > 0 ? runRight : runLeft)
                : (direction > 0 ? idleRight : idleLeft);
        }
        if (sprite == null)
        {
            sprite = isRunning
                ? (direction > 0 ? runLeft : runRight)
                : (direction > 0 ? idleLeft : idleRight);
            flip = sprite != null;
        }
        if (currentState == HunterState.Confrontation || (currentState == HunterState.Investigate && Mathf.Abs(hunterRect.anchoredPosition.x - Mathf.Clamp(lastKnownPosition.x, leftEdge, rightEdge)) <= 0.01f))
        {
            Sprite idle = direction > 0 ? idleRight : idleLeft;
            if (idle != null) { sprite = idle; flip = false; }
        }
        if (sprite != null) hunterImage.sprite = sprite;
        hunterRect.localScale = new Vector3(flip ? -1f : 1f, 1f, 1f);

        if (awarenessLabel != null)
        {
            awarenessLabel.text = !showAwarenessIcon ? "" :
                (currentState == HunterState.Chase || currentState == HunterState.Confrontation) ? "!" :
                currentState == HunterState.Search ? "..." :
                currentState == HunterState.Investigate ? "?" : "";
            awarenessLabel.color = (currentState == HunterState.Chase || currentState == HunterState.Confrontation)
                ? new Color(0.95f, 0.22f, 0.27f)
                : new Color(0.95f, 0.80f, 0.52f);
        }
    }

    private static Sprite GetFrame(Sprite[] frames, int frame)
    {
        if (frames == null || frames.Length == 0) return null;
        // A partially populated animation also works during setup.
        Sprite chosen = frames[frame % frames.Length];
        if (chosen != null) return chosen;
        for (int i = 0; i < frames.Length; i++)
            if (frames[i] != null) return frames[i];
        return null;
    }

    private void Log(string message)
    {
        if (parkGame != null) parkGame.State.lastMessage = message;
        Debug.Log("[Mourneveil Hunter] " + message);
    }
}
