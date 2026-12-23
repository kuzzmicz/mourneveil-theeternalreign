using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Mourneveil;

// New saves use Guide. Observe preserves optional hints on older saves.
[DisallowMultipleComponent]
public sealed class MourneveilParkTutorial : MonoBehaviour
{
    private MourneveilParkGame game;
    private ParkProgress progress;
    private RectTransform panel;
    private TMP_Text heading, body;
    private Image portrait;
    private Button skip;
    private DialoguePortraitLibrary portraits;
    private int step, baseline;
    private Vector2 lastPosition;
    private bool hasPosition;
    private float travelled, sneaked;
    private bool sawNearby;
    private int rendered = -1;
    private TMP_Text cue;
    private Button listen, spare, drink, finish;
    private FirstNightStep shown;
    private float unlockAt;
    private bool readyToInteract;

    public void Initialize(MourneveilParkGame owner, RectTransform view, TMP_Text title,
        TMP_Text message, Image art, Button skipButton)
    {
        game = owner; panel = view; heading = title; body = message;
        portrait = art; skip = skipButton;
        portraits = new DialoguePortraitLibrary();
        ResetSession();
    }

    private void ResetSession()
    {
        progress = game.State;
        baseline = progress.encountersResolved;
        step = 0; rendered = -1; travelled = 0; sneaked = 0;
        hasPosition = false; sawNearby = false;
        panel.gameObject.SetActive(!progress.firstHuntTutorialCompleted);
        if (skip != null) skip.gameObject.SetActive(!game.FirstNightActive);
        if (listen != null && !game.FirstNightActive)
        {
            listen.gameObject.SetActive(false); spare.gameObject.SetActive(false);
            drink.gameObject.SetActive(false); finish.gameObject.SetActive(false);
        }
    }

    public void BindFirstNight(TMP_Text status, Button hear, Button release, Button feed, Button done)
    {
        cue = status; listen = hear; spare = release; drink = feed; finish = done;
        skip.gameObject.SetActive(false);
        RenderLesson();
    }

    // Only the distance covered in this step counts. Never consume a held E on entry.
    public void Guide(MourneveilParkPlayer player, MourneveilParkWalker stranger, float range)
    {
        if (game == null || !game.FirstNightActive || stranger == null || cue == null) return;
        if (progress != game.State) ResetSession();
        panel.gameObject.SetActive(true);
        if (shown != progress.firstNight) RenderLesson();
        Vector2 position = player.ParkPosition;
        float delta = hasPosition ? Vector2.Distance(position, lastPosition) : 0f;
        lastPosition = position;
        hasPosition = true;
        if (shown == FirstNightStep.Walk || shown == FirstNightStep.Sneak)
        {
            if (Time.unscaledTime >= unlockAt && delta > 0f && player.IsMoving && (shown == FirstNightStep.Walk || player.IsSneaking))
            {
                travelled += delta;
                game.RecordLessonMovement(travelled, player.IsSneaking);
                if (shown != progress.firstNight) RenderLesson();
            }
            return;
        }
        if (shown == FirstNightStep.Approach)
        {
            float distance = Vector2.Distance(position, stranger.ParkPosition);
            bool ready = MourneveilFirstNight.CanReach(shown, distance, range, player.IsSneaking);
            if (distance > range)
                cue.text = position.x > stranger.ParkPosition.x ?
                    "HOLD CTRL   /   Move left toward the stranger" : "HOLD CTRL   /   Move right toward the stranger";
            else cue.text = ready ? "PRESS E   /   Focus on the heartbeat" : "HOLD CTRL   /   Stay quiet";
            if (ready && readyToInteract && MourneveilParkPlayer.InteractJustPressed())
            {
                game.ReachFirstStranger(stranger.Human, distance, range, player.IsSneaking);
                if (shown != progress.firstNight) RenderLesson();
            }
            readyToInteract = ready;
            return;
        }
        // A short input guard prevents a double click from selecting the next answer.
        bool unlocked = Time.unscaledTime >= unlockAt;
        if (shown == FirstNightStep.Choose)
        {
            MourneveilChimes music = GetComponent<MourneveilChimes>();
            if (music != null && music.Playing) unlocked = false;
        }
        listen.interactable = spare.interactable = drink.interactable = finish.interactable = unlocked;
        if (shown == FirstNightStep.Listen)
        {
            float beat = Mathf.Repeat(Time.unscaledTime, 1.15f);
            float pulse = Mathf.Max(0f, 1f - 6f * Mathf.Min(beat, Mathf.Abs(beat - 0.24f)));
            cue.color = Color.Lerp(new Color(0.82f, 0.57f, 0.58f), Color.white, pulse);
        }
    }

    private void RenderLesson()
    {
        shown = progress.firstNight;
        travelled = 0f;
        readyToInteract = false;
        // Give the sneak cue a moment to appear even when Ctrl was already held.
        unlockAt = Time.unscaledTime + (shown == FirstNightStep.Walk ? 0f : 0.65f);
        listen.interactable = spare.interactable = drink.interactable = finish.interactable = false;
        listen.gameObject.SetActive(shown == FirstNightStep.Listen);
        spare.gameObject.SetActive(shown == FirstNightStep.Choose);
        drink.gameObject.SetActive(shown == FirstNightStep.Choose);
        finish.gameObject.SetActive(MourneveilFirstNight.FinishedChoice(shown));
        heading.text = "ROWEN   /   THE FIRST NIGHT";
        cue.color = new Color(0.94f, 0.85f, 0.80f);
        DialogueEmotion emotion = DialogueEmotion.Neutral;
        switch (shown)
        {
            case FirstNightStep.Walk:
                cue.text = "WASD OR ARROW KEYS   /   Take a few steps";
                body.text = "Easy, Lucien. It's been a long time since you stood on your own.\nTake a few steps. I'm right here.";
                break;
            case FirstNightStep.Sneak:
                cue.text = "HOLD CTRL + MOVE   /   Take a few quiet steps";
                body.text = "Hear the gravel under your boots? So can they.\nHold Ctrl as you walk. Slowly now.";
                break;
            case FirstNightStep.Approach:
                cue.text = "HOLD CTRL   /   Approach the stranger";
                body.text = "Someone's stopped by the path. I'll keep watch.\nStay quiet and get close. You can still let them go.";
                break;
            case FirstNightStep.Listen:
                cue.text = "A HEARTBEAT   /   Two quick beats. A pause.";
                body.text = "I know. You can hear their heart from here.\nListen again, Lucien. What else can you hear?";
                emotion = DialogueEmotion.Worried;
                break;
            case FirstNightStep.Choose:
                MourneveilChimes music = GetComponent<MourneveilChimes>();
                if (music == null) music = gameObject.AddComponent<MourneveilChimes>();
                music.Demonstrate(null);
                cue.text = "THREE NOTES   /   The stranger hums a tune. You know the next note.";
                body.text = "You used to hum that, too.\nWe can find blood elsewhere. If you feed, take just enough to walk away.";
                emotion = DialogueEmotion.Worried;
                drink.GetComponentInChildren<TMP_Text>(true).text = "TAKE +" +
                    MourneveilFirstNight.SmallYield(progress.currentHuman, true) + " BLOOD   /   -1 HUMANITY";
                break;
            case FirstNightStep.Spared:
                cue.text = "The tune fades down the path.   /   No blood taken.";
                body.text = "You let them go. I'll cover half of Silas's journey.\nWhen you're ready, hunt alone or press H for animal blood in the hall.";
                emotion = DialogueEmotion.Relieved;
                break;
            case FirstNightStep.Fed:
                cue.text = "The stranger walks away.   /   Blood " + progress.blood.ToString("0.#") +
                    "     Humanity -1     Suspicion rose slightly";
                body.text = "You stopped in time. I wasn't sure you could.\nWhen you're ready, hunt alone or press H for animal blood in the hall.";
                emotion = DialogueEmotion.Relieved;
                break;
        }
        portrait.sprite = portraits.Get("Rowen", emotion);
        portrait.enabled = portrait.sprite != null;
    }

    public void Observe(MourneveilParkPlayer player, MourneveilParkWalker nearest,
        float distance, float range, bool modal, bool parkActive)
    {
        if (game == null || panel == null || player == null) return;
        if (!ReferenceEquals(progress, game.State)) ResetSession();
        if (progress.firstHuntTutorialCompleted || !parkActive)
        {
            panel.gameObject.SetActive(false); hasPosition = false; return;
        }
        Vector2 position = player.ParkPosition;
        float delta = hasPosition ? Vector2.Distance(position, lastPosition) : 0f;
        lastPosition = position; hasPosition = true;
        bool engaged = progress.currentHuman != null;
        if (!modal && !engaged && !player.EncounterActive)
        {
            if (player.IsMoving && delta < 100f)
            {
                travelled += delta;
                if (player.IsSneaking) sneaked += delta;
            }
            if (nearest != null && distance <= range) sawNearby = true;
        }
        if (progress.encountersResolved > baseline) step = 5;
        else if (engaged) step = 4;
        else if (step == 4) step = 3;
        else if (step == 0 && travelled >= 80f) step = 1;
        else if (step == 1 && sneaked >= 40f) step = 2;
        else if (step == 2 && sawNearby) step = 3;

        // The outcome/confrontation modal always has priority over the mentor.
        panel.gameObject.SetActive(!modal);
        panel.anchoredPosition = new Vector2(55f, engaged ? -150f : -914f);
        if (modal) return;
        if (rendered != step) Render();
    }

    private void Render()
    {
        rendered = step;
        heading.text = "ROWEN  /  LESSONS OF THE NIGHT   " + (step + 1) + " / 6";
        DialogueEmotion emotion = DialogueEmotion.Neutral;
        switch (step)
        {
            case 0: body.text = "Stay close, Lucien. Press H for shelter in the hall beneath the chapel.\nMove with WASD or the arrow keys. Shift lets you run."; break;
            case 1: body.text = "Running draws attention. Hold Ctrl and move to approach quietly."; break;
            case 2: body.text = "Watch their awareness. Some notice you sooner than others. Approach a stranger without rushing."; break;
            case 3: body.text = "When you are close enough, press E. Be careful: some strangers will resist."; emotion = DialogueEmotion.Worried; break;
            case 4: body.text = "You can feed, attempt a turning, or let them go. If you reached them unseen with Ctrl, sparing them may help us shelter another vampire."; emotion = DialogueEmotion.Worried; break;
            default: body.text = "Two vampires have written to us. Press H and read LETTERS in the Ashen Hall. You can gather animal blood there and open a supply route in UPGRADES."; break;
        }
        portrait.sprite = portraits.Get("Rowen", emotion);
        portrait.enabled = portrait.sprite != null;
        skip.GetComponentInChildren<TMP_Text>(true).text = step == 5 ? "FINISH" : "SKIP TUTORIAL";
    }

    public void Complete()
    {
        if (game == null || progress == null || progress != game.State) return;
        if (game.FirstNightActive && (!MourneveilFirstNight.FinishedChoice(progress.firstNight) ||
            shown != progress.firstNight || Time.unscaledTime < unlockAt)) return;
        game.CompleteFirstHuntTutorial();
        panel.gameObject.SetActive(false);
    }

    private void OnDestroy() { if (portraits != null) portraits.Dispose(); }
}
