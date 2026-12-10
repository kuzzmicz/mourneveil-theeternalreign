using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Mourneveil v0.4: every passerby has stable traits for the entire spawn.
// Notice -> suspicion -> either flee, retreat or confront (depending on traits).
// v1.9.2: directional sight and movement-dependent hearing in UI space.
// No physical occlusion: the park background is currently artwork.
[DisallowMultipleComponent]
public sealed class MourneveilParkWalker : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private Image artwork;
    private Button button;
    private TMP_Text hoverLabel;
    private TMP_Text awarenessLabel;
    private Image awarenessBackground;
    private Image awarenessFill;
    private RectTransform awarenessFillRect;
    private RectTransform rect;
    private MourneveilParkPlayer player;
    private Action<MourneveilParkWalker> onDetected;
    private Action<MourneveilParkWalker> onEscaped;
    private ParkHuman human;
    private Vector2 home;
    private Vector2 position;
    private float speed;
    private float phase;
    private float cooldown;
    private float awareness;
    private float detectionDifficulty;
    private float sneakMultiplier;
    private int index;
    private bool hovered;
    private bool selected;
    private bool marked;
    private bool locked;
    private bool initialized;
    private bool usesSprite;
    private bool spotted;
    private bool confronting;
    private bool fleeing;
    private bool alarmOnEscape;
    private float fleeDirection;
    private bool approachCompromised;
    private Vector2 facing = Vector2.right;

    public Vector2 ParkPosition { get { return position; } }
    public ParkHuman Human { get { return human; } }
    public float Awareness { get { return awareness; } }
    public bool HasSpottedLucien { get { return spotted; } }
    public bool IsConfronting { get { return IsAvailable && spotted && confronting; } }
    public bool IsFleeing { get { return initialized && cooldown <= 0f && fleeing; } }
    public bool EscapeWillRaiseAlarm { get { return alarmOnEscape && spotted; } }
    public bool CanAmbush { get { return IsAvailable && !spotted && !approachCompromised && awareness < 45f; } }
    public bool IsAvailable { get { return initialized && cooldown <= 0f && !locked; } }

    public void Initialize(Image image, Button targetButton, TMP_Text label,
        Image meterBackground, Image meterFill, TMP_Text meterText,
        ParkHuman generatedHuman, Vector2 homePosition, float walkSpeed,
        int id, MourneveilParkPlayer controller,
        Action<MourneveilParkWalker> detectedCallback,
        Action<MourneveilParkWalker> escapedCallback,
        float difficulty, float sneakingMultiplier)
    {
        artwork = image;
        usesSprite = image != null && image.sprite != null;
        button = targetButton;
        hoverLabel = label;
        awarenessBackground = meterBackground;
        awarenessFill = meterFill;
        awarenessFillRect = meterFill != null ? meterFill.rectTransform : null;
        awarenessLabel = meterText;
        rect = GetComponent<RectTransform>();
        home = homePosition;
        position = home;
        speed = walkSpeed;
        phase = id * 2.25f;
        index = id;
        facing = Vector2.right;
        player = controller;
        onDetected = detectedCallback;
        onEscaped = escapedCallback;
        detectionDifficulty = Mathf.Max(0.1f, difficulty);
        sneakMultiplier = Mathf.Clamp(sneakingMultiplier, 0.05f, 1f);
        human = generatedHuman;
        rect.anchoredPosition = position;
        initialized = true;
        hoverLabel.text = "MARK";
        hoverLabel.color = new Color(0.95f, 0.86f, 0.81f, 0f);
        UpdateAwarenessVisuals();
    }

    // Sprinting straight into a target always leaves a witness, even if their
    // awareness meter hasn't filled yet. An event is reported only once.
    public void ForceSpot()
    {
        if (!IsAvailable || spotted || human == null) return;
        awareness = 100f;
        TriggerAlert();
    }

    public void AssignHuman(ParkHuman replacement)
    {
        human = replacement;
        awareness = 0f;
        spotted = false;
        confronting = false;
        fleeing = false;
        alarmOnEscape = false;
        fleeDirection = 0f;
        approachCompromised = false;
        marked = false;
        hovered = false;
        UpdateAwarenessVisuals();
    }

    // Called after a confrontation is resolved. Successful attacks then use the
    // existing hunt screen, while failures let this same NPC escape normally.
    public void ResolveConfrontation()
    {
        confronting = false;
        fleeing = false;
    }

    public void BeginFlightAfterConfrontation(bool reportIfEscaped)
    {
        if (!initialized || cooldown > 0f) return;
        confronting = false;
        fleeing = true;
        spotted = true;
        approachCompromised = true;
        alarmOnEscape = reportIfEscaped;
        ChooseFleeDirection();
    }

    public void SetState(bool isSelected, bool isLocked)
    {
        selected = isSelected;
        locked = isLocked;
        if (button != null) button.interactable = !locked && cooldown <= 0f;
        if (locked) hovered = false;
    }

    public void SetMarked(bool isMarked)
    {
        marked = isMarked;
    }

    public void BeginRespawn()
    {
        cooldown = UnityEngine.Random.Range(4.5f, 8f);
        position = new Vector2(Mathf.Clamp(home.x + UnityEngine.Random.Range(-95f, 95f), -495f, 495f),
            Mathf.Clamp(home.y + UnityEngine.Random.Range(-25f, 25f), 75f, 165f));
        home = position;
        awareness = 0f;
        spotted = false;
        confronting = false;
        fleeing = false;
        alarmOnEscape = false;
        fleeDirection = 0f;
        approachCompromised = false;
        marked = false;
        hovered = false;
        // Immediately hide a visitor who has left the camera, rather than
        // fading their old sprite across the path during the respawn delay.
        if (artwork != null)
        {
            Color color = artwork.color;
            color.a = 0f;
            artwork.color = color;
        }
        if (hoverLabel != null)
        {
            Color labelColor = hoverLabel.color;
            labelColor.a = 0f;
            hoverLabel.color = labelColor;
        }
        if (button != null) button.interactable = false;
        UpdateAwarenessVisuals();
    }

    private void Update()
    {
        if (!initialized || player == null || human == null) return;
        float dt = Time.deltaTime;
        if (cooldown > 0f) cooldown = Mathf.Max(0f, cooldown - dt);
        bool visible = cooldown <= 0f;

        if (!locked && visible)
        {
            Vector2 away = position - player.ParkPosition;
            float distance = away.magnitude;
            UpdateDetection(distance, dt);

            // A very nervous person can bolt before fully identifying Lucien.
            if (!spotted && !fleeing && awareness >= 85f && !player.IsSneaking)
                StartFlight(false);

            if (fleeing)
            {
                // Run HORIZONTALLY through the edge of the masked park, never
                // clamp at its boundary. Keep feet on the cobblestone path.
                float fleeSpeed = 140f + human.fear * 0.42f + human.stealth * 0.36f;
                position.x += fleeDirection * fleeSpeed * dt;
                position.y = Mathf.MoveTowards(position.y, Mathf.Clamp(home.y, 75f, 165f), 35f * dt);
                RectTransform world = rect.parent as RectTransform;
                float halfWidth = world != null ? world.rect.width * 0.5f : 582.5f;
                float despawnAt = halfWidth + rect.rect.width * 0.5f + 3f;
                if (Mathf.Abs(position.x) >= despawnAt)
                {
                    // Callback immediately schedules the next visitor; run ONCE.
                    if (onEscaped != null) onEscaped(this);
                    else BeginRespawn();
                    return;
                }
            }
            else if (spotted && confronting)
            {
                // Holds ground, awaiting E -> actual confrontation choices.
            }
            else
            {
                float time = Time.time * speed + phase;
                Vector2 destination = home + new Vector2(Mathf.Sin(time * 0.53f) * 78f,
                    Mathf.Sin(time * 0.33f + phase) * 20f);
                Vector2 before = position;
                position = Vector2.MoveTowards(position, destination, (53f + index * 7f) * dt);
                position.x = Mathf.Clamp(position.x, -520f, 520f);
                position.y = Mathf.Clamp(position.y, 75f, 165f);
                float dx = position.x - before.x;
                if (Mathf.Abs(dx) > 0.03f) facing = dx > 0f ? Vector2.right : Vector2.left;
            }
        }

        rect.anchoredPosition = position;
        if (button != null) button.interactable = visible && !locked;
        if (artwork != null)
        {
            Color targetColor = !visible ? new Color(1f, 1f, 1f, 0f)
                : selected ? new Color(1f, 0.68f, 0.73f, 1f)
                : locked ? new Color(0.55f, 0.48f, 0.52f, 1f)
                : spotted ? new Color(1f, 0.54f, 0.60f, 1f)
                : (hovered || marked) ? new Color(1f, 0.85f, 0.9f, 1f)
                : Color.white;
            if (!usesSprite)
                targetColor = new Color(0.2f, 0.09f, 0.16f, targetColor.a);
            artwork.color = Color.Lerp(artwork.color, targetColor, dt * 11f);
        }
        if (hoverLabel != null)
        {
            Color c = hoverLabel.color;
            bool show = visible && !locked && (hovered || marked || spotted || awareness >= 45f);
            c.a = Mathf.MoveTowards(c.a, show ? 1f : 0f, dt * 8f);
            hoverLabel.color = c;
            hoverLabel.text = confronting ? "CONFRONTING" : fleeing ? "FLEEING"
                : awareness >= 45f ? "SUSPICIOUS" : marked ? "MARKED" : "MARK";
        }
        Vector3 desiredScale = Vector3.one * (selected ? 1.08f : hovered || marked ? 1.05f : 1f);
        rect.localScale = Vector3.Lerp(rect.localScale, desiredScale, dt * 10f);
        UpdateAwarenessVisuals();
    }

    private void UpdateDetection(float distance, float dt)
    {
        if (spotted || human == null) return;

        float intelligence = Mathf.Clamp01(human.intelligence / 100f);
        float sightRadius = Mathf.Lerp(148f, 215f, intelligence);
        Vector2 towardPlayer = player.ParkPosition - position;
        float alignment = distance > 0.01f ? Vector2.Dot(facing, towardPlayer / distance) : 1f;
        // 130–160 degree forward cone; close proximity is sensed in every direction.
        float coneThreshold = Mathf.Cos(Mathf.Lerp(65f, 80f, intelligence) * Mathf.Deg2Rad);
        bool close = distance < 55f;
        bool inSight = distance < sightRadius && (close || alignment >= coneThreshold);
        float visual = 0f;
        if (inSight)
        {
            float proximity = 1f - Mathf.Clamp01(distance / sightRadius);
            visual = (12f + 48f * proximity + 30f * intelligence);
            if (player.IsSneaking && !close) visual *= sneakMultiplier;
            if (!player.IsMoving && !close) visual *= 0.65f;
        }

        // Sound has no direction requirement. Standing still is silent.
        float hearingRadius = player.IsSneaking ? 32f : player.IsSprinting ? 235f : 95f;
        hearingRadius *= Mathf.Lerp(0.85f, 1.15f, intelligence);
        float hearing = 0f;
        if (player.IsMoving && distance < hearingRadius)
        {
            float proximity = 1f - Mathf.Clamp01(distance / hearingRadius);
            float loudness = player.IsSneaking ? 8f : player.IsSprinting ? 72f : 28f;
            hearing = loudness * proximity;
        }

        // Preserve the existing ambush safeguard after a conspicuous approach.
        if (distance > Mathf.Max(sightRadius, hearingRadius) + 80f && awareness <= 2f)
            approachCompromised = false;
        if (distance < 115f && player.IsMoving && !player.IsSneaking && (inSight || hearing > 0f))
            approachCompromised = true;
        if (distance < 110f && player.IsMoving && !player.IsSneaking && inSight)
            awareness = Mathf.Max(awareness, Mathf.Lerp(32f, 69f, intelligence));

        float rate = (visual + hearing) * detectionDifficulty;
        awareness = rate > 0f
            ? Mathf.Min(100f, awareness + rate * dt)
            : Mathf.Max(0f, awareness - 26f * dt);

        if (awareness >= 100f) TriggerAlert();
    }

    private void TriggerAlert()
    {
        if (spotted || human == null) return;
        spotted = true; // Once per spawn: detection itself is charged just once.
        confronting = human.strength >= 72 && human.fear <= 48;
        if (!confronting) StartFlight(true);
        else fleeing = false;
        approachCompromised = true;
        if (onDetected != null) onDetected(this);
        UpdateAwarenessVisuals();
    }

    private void StartFlight(bool raiseAlarm)
    {
        fleeing = true;
        confronting = false;
        alarmOnEscape = raiseAlarm;
        ChooseFleeDirection();
    }

    private void ChooseFleeDirection()
    {
        if (player == null)
            fleeDirection = position.x >= 0f ? 1f : -1f;
        else
        {
            float delta = position.x - player.ParkPosition.x;
            fleeDirection = Mathf.Abs(delta) > 1f ? Mathf.Sign(delta)
                : (position.x >= 0f ? 1f : -1f);
        }
    }

    private void UpdateAwarenessVisuals()
    {
        bool show = initialized && cooldown <= 0f && !locked && awareness > 1f;
        if (awarenessBackground != null) awarenessBackground.enabled = show;
        if (awarenessFill != null) awarenessFill.enabled = show;
        if (awarenessLabel != null)
        {
            awarenessLabel.enabled = show;
            awarenessLabel.text = spotted ? "ALERT!" : "AWARENESS  " + Mathf.CeilToInt(awareness) + "%";
        }
        if (awarenessFillRect != null)
        {
            // Anchors allow a smooth fill without changing the height.
            awarenessFillRect.anchorMax = new Vector2(Mathf.Clamp01(awareness / 100f), 1f);
            awarenessFillRect.offsetMin = Vector2.zero;
            awarenessFillRect.offsetMax = Vector2.zero;
        }
        if (awarenessFill != null)
            awarenessFill.color = spotted || awareness >= 75f
                ? new Color(0.97f, 0.24f, 0.34f)
                : awareness >= 40f ? new Color(0.96f, 0.63f, 0.34f)
                : new Color(0.78f, 0.70f, 0.62f);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (IsAvailable) hovered = true;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        hovered = false;
    }
}
