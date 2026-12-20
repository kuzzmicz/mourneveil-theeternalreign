using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Mourneveil;

// v1.9.1: optional, non-modal mentor. ParkUI supplies actual world observations.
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
        game.CompleteFirstHuntTutorial();
        panel.gameObject.SetActive(false);
    }

    private void OnDestroy() { if (portraits != null) portraits.Dispose(); }
}
