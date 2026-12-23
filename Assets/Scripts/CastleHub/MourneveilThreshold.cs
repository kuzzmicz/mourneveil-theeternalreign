using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Mourneveil;
using static MourneveilCastleHub;

public enum ThresholdStep { None = 0, Knock = 1, Reply = 2, Result = 3, Done = 4 }
public enum ThresholdChoice { None = 0, Open = 1, Listen = 2, Hide = 3 }

public static class ThresholdRules
{
    public const int Flask = 8, SilasSaving = 12, IvaSaving = 18;

    public static bool Pending(ParkProgress s)
    {
        return s.thresholdStep == ThresholdStep.Knock || s.thresholdStep == ThresholdStep.Reply ||
            s.thresholdStep == ThresholdStep.Result;
    }

    public static bool Eligible(ParkProgress s)
    {
        return s.thresholdStep == ThresholdStep.None && s.supplyNetworkLevel >= 1 &&
            s.firstNight == FirstNightStep.Free && s.currentHuman == null &&
            (!s.guidedHall || s.hallCacheOpened) &&
            MourneveilSanctuary.Resident(s, MourneveilSanctuary.Silas) == null &&
            MourneveilSanctuary.Resident(s, MourneveilSanctuary.Iva) == null;
    }

    public static bool Begin(ParkProgress s)
    {
        if (!Eligible(s)) return false;
        s.thresholdStep = ThresholdStep.Knock;
        s.thresholdChoice = ThresholdChoice.None;
        return true;
    }

    public static bool Choose(ParkProgress s, ThresholdChoice choice)
    {
        if (s.thresholdStep != ThresholdStep.Knock || !Valid(choice)) return false;
        s.thresholdChoice = choice;
        s.thresholdStep = ThresholdStep.Reply;
        return true;
    }

    private static bool Valid(ThresholdChoice choice)
    {
        return choice == ThresholdChoice.Open || choice == ThresholdChoice.Listen || choice == ThresholdChoice.Hide;
    }

    public static bool Resolve(ParkProgress s)
    {
        if (s.thresholdStep != ThresholdStep.Reply || !Valid(s.thresholdChoice)) return false;
        s.thresholdStep = ThresholdStep.Result;
        if (s.thresholdChoice == ThresholdChoice.Open) s.blood += Flask;
        s.lastMessage = Memory(s);
        return true;
    }

    public static bool Finish(ParkProgress s)
    {
        if (s.thresholdStep != ThresholdStep.Result) return false;
        s.thresholdStep = ThresholdStep.Done;
        return true;
    }

    public static int Saving(ParkProgress s, MourneveilSanctuary.Letter letter)
    {
        if (s.thresholdStep != ThresholdStep.Result && s.thresholdStep != ThresholdStep.Done) return 0;
        if (s.thresholdChoice == ThresholdChoice.Listen && letter == MourneveilSanctuary.Silas) return SilasSaving;
        if (s.thresholdChoice == ThresholdChoice.Hide && letter == MourneveilSanctuary.Iva) return IvaSaving;
        return 0;
    }

    public static string Memory(ParkProgress s)
    {
        if (s.thresholdChoice == ThresholdChoice.Open) return "Lucien opened the door. Silas left a flask of deer blood (+" + Flask + ").";
        if (s.thresholdChoice == ThresholdChoice.Listen) return "Lucien listened. The mill path saves " + SilasSaving + " Blood on Silas's journey.";
        return "Lucien hid. The marks beneath the sill save " + IvaSaving + " Blood on Iva's journey.";
    }
}

[DisallowMultipleComponent]
public sealed class MourneveilThreshold : MonoBehaviour
{
    private MourneveilParkGame game;
    private ParkProgress S { get { return game.State; } }
    private Action<bool> close;
    private Image shade, face;
    private RawImage door;
    private AudioSource speaker;
    private AudioClip knock;
    private DialoguePortraitLibrary portraits;
    private TMP_Text title, words, cue;
    private Button open, listen, hide, next, letters, stay;
    private bool knocking;
    private float unlock;
    private static readonly Color Ink = new Color(.15f,.055f,.085f,.98f);
    private static readonly Color Red = new Color(.39f,.075f,.145f,.99f);
    private static readonly Color Parchment = new Color(1f,.91f,.82f);
    private static readonly Color Brass = new Color(.95f,.71f,.44f);

    public void Initialize(MourneveilParkGame owner, Action<bool> dismiss)
    {
        game = owner;
        close = dismiss;
        portraits = new DialoguePortraitLibrary();
        speaker = gameObject.AddComponent<AudioSource>();
        speaker.playOnAwake = false;
        speaker.spatialBlend = 0f;
        speaker.volume = .57f;
        RectTransform root = (RectTransform)transform;
        door = RectAt(root, "Chapel door", 0, 0, 1920, 1080).gameObject.AddComponent<RawImage>();
        door.rectTransform.pivot = new Vector2(.5f,.5f);
        door.rectTransform.anchorMin = door.rectTransform.anchorMax = new Vector2(.5f,.5f);
        door.rectTransform.anchoredPosition = Vector2.zero;
        door.raycastTarget = false;
        shade = FullImage(root, "Dusk", new Color(.02f,.005f,.03f,.25f));
        shade.raycastTarget = true;
        RectTransform panel = RectAt(root, "At the threshold", 0, 0, 1520, 300);
        panel.anchorMin = panel.anchorMax = new Vector2(.5f,0f);
        panel.pivot = new Vector2(.5f,0f);
        panel.anchoredPosition = new Vector2(0,49);
        FullImage(panel, "Velvet", new Color(.05f,.012f,.032f,.97f));
        FullImage(RectAt(panel,"Copper",0,0,1520,3),"Rule",new Color(.65f,.30f,.24f));
        face = FullImage(RectAt(panel,"Portrait",20,19,213,260),"Rowen",Color.white);
        face.preserveAspect = true;
        title = Label(panel,"Chapter","",22,Brass,TextAlignmentOptions.Left,253,17,1212,35);
        words = PageText(panel,"Dialogue","",25,Parchment,TextAlignmentOptions.TopLeft,253,61,1212,96);
        cue = PageText(panel,"Details","",19,Brass,TextAlignmentOptions.Left,253,159,1212,42);
        open = ButtonAt(panel,"Open","OPEN THE DOOR",253,215,385,61,()=>Pick(ThresholdChoice.Open),Red);
        listen = ButtonAt(panel,"Listen","LISTEN",660,215,385,61,()=>Pick(ThresholdChoice.Listen),Ink);
        hide = ButtonAt(panel,"Hide","HIDE IN THE SHADOWS",1067,215,385,61,()=>Pick(ThresholdChoice.Hide),Ink);
        next = ButtonAt(panel,"Answer","CONTINUE",1042,215,410,61,Continue,Red);
        letters = ButtonAt(panel,"Letters","READ LETTERS",253,215,393,61,()=>Finish(true),Red);
        stay = ButtonAt(panel,"Stay","RETURN TO THE HALL",668,215,393,61,()=>Finish(false),Ink);
        gameObject.SetActive(false);
    }

    public void Show()
    {
        transform.SetAsLastSibling();
        gameObject.SetActive(true);
        if (door.texture == null) door.texture = Resources.Load<Texture2D>("Mourneveil/ThresholdDoor");
        if (knock == null) knock = Resources.Load<AudioClip>("Mourneveil/ThresholdKnock");
        door.enabled = door.texture != null;
        FitDoor();
        knocking = S.thresholdStep == ThresholdStep.Knock;
        Render();
        if (knocking) StartCoroutine(Signal());
    }

    private void FitDoor()
    {
        Vector2 size = ((RectTransform)transform).rect.size;
        float scale = Mathf.Max(size.x / 1920f, size.y / 1080f) * 1.015f;
        door.rectTransform.sizeDelta = new Vector2(1920f,1080f) * scale;
    }

    private void OnRectTransformDimensionsChange()
    {
        if (door != null) FitDoor();
    }

    private IEnumerator Signal()
    {
        title.text = "THE CHAPEL DOOR";
        words.text = "The latch stirs.";
        cue.text = "";
        face.enabled = false;
        yield return new WaitForSecondsRealtime(.32f);
        for (int i = 0; i < 3; i++)
        {
            if (knock != null) speaker.PlayOneShot(knock, .72f + i*.12f);
            words.text = i == 0 ? "One knock." : i == 1 ? "A second." : "One. A pause. Two more. Just like the crypt.";
            cue.text = i == 0 ? "I" : i == 1 ? "I        I" : "I        I  I";
            float elapsed = 0f;
            while (elapsed < .15f)
            {
                door.rectTransform.anchoredPosition = new Vector2(4f*Mathf.Cos(elapsed*104f)*(1f-elapsed/.15f),0);
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
            door.rectTransform.anchoredPosition = Vector2.zero;
            yield return new WaitForSecondsRealtime(i == 0 ? 1.35f : i == 1 ? .18f : .89f);
        }
        knocking = false;
        Render();
    }

    private bool Ready() { return isActiveAndEnabled && !knocking && Time.unscaledTime >= unlock; }

    private void Update() { SetButtons(); }

    private void SetButtons()
    {
        bool ready = Ready();
        open.interactable = listen.interactable = hide.interactable = ready;
        next.interactable = letters.interactable = stay.interactable = ready;
    }

    private void Pick(ThresholdChoice choice)
    {
        if (!Ready() || !ThresholdRules.Choose(S,choice)) return;
        game.SaveCheckpoint();
        Render();
    }

    private void Continue()
    {
        if (!Ready() || !ThresholdRules.Resolve(S)) return;
        game.SaveCheckpoint();
        Render();
    }

    private void Finish(bool read)
    {
        if (!Ready() || !ThresholdRules.Finish(S)) return;
        game.SaveCheckpoint();
        close(read);
    }

    private void Render()
    {
        unlock = Time.unscaledTime + .58f;
        bool ask = S.thresholdStep == ThresholdStep.Knock;
        bool reply = S.thresholdStep == ThresholdStep.Reply;
        open.gameObject.SetActive(ask && !knocking);
        listen.gameObject.SetActive(ask && !knocking);
        hide.gameObject.SetActive(ask && !knocking);
        next.gameObject.SetActive(reply);
        letters.gameObject.SetActive(!ask && !reply);
        stay.gameObject.SetActive(!ask && !reply);
        SetButtons();
        bool opened = S.thresholdChoice == ThresholdChoice.Open;
        bool heard = S.thresholdChoice == ThresholdChoice.Listen;
        door.enabled = door.texture != null && (ask || (reply && !opened));
        shade.color = new Color(.025f,.008f,.035f,door.enabled ? .17f : .51f);
        face.sprite = portraits.Get("Rowen",ask ? DialogueEmotion.Worried :
            opened ? DialogueEmotion.Relieved : DialogueEmotion.Neutral);
        face.enabled = !reply && face.sprite != null;
        if (ask)
        {
            title.text = "ROWEN     /     THE KNOCK";
            words.text = "Lucien... I haven't told anyone where we are.\nThat was my knock. I only ever used it at the crypt.";
            cue.text = "A hooded figure waits in the rain. The latch is within reach.";
        }
        else if (reply)
        {
            title.text = opened ? "SILAS     /     A HUNTER'S GIFT" :
                heard ? "SILAS     /     THROUGH THE OAK" : "SILAS     /     A VOICE IN THE RAIN";
            words.text = opened ?
                "Silas. I hunt deer above the chapel. Your new courier left a trail straight to this door.\nI covered it. Take this flask. I can bring more." :
                heard ? "You hear him whisper to himself. \"From the mill, under the bridge, up the steps.\"\nThen, louder. \"My name is Silas. I followed your courier. I can help.\"" :
                "From the shadows you see a folded note slip under the door.\n\"I'm Silas. If Iva comes looking, tell her I left the trail marks where she asked.\"";
            cue.text = opened ? "He sets a warm flask on the step, then turns back toward the mill." :
                heard ? "Rowen traces a shorter path on his map." : "Three fresh cuts in the sill point to a hidden path.";
        }
        else
        {
            title.text = "ROWEN     /     A LETTER FROM THE MILL";
            words.text = opened ? "Deer blood. Enough to share. Silas wants to bring his camp here.\nHe left a letter with the flask. We can decide when we're ready." :
                heard ? "That path cuts a day off his journey. He left an offer under the door.\nWe could use a hunter who knows these woods." :
                "Those marks are for Iva. She can reach us through the old culvert.\nSilas left his own offer in the letter.";
            cue.text = ThresholdRules.Memory(S) + "   /   Silas has not joined yet.";
        }
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        if (speaker != null) speaker.Stop();
    }

    private void OnDestroy() { if (portraits != null) portraits.Dispose(); }
}

#if UNITY_EDITOR
internal static class MourneveilThresholdChecks
{
    private static void Check(bool ok, string step)
    {
        if (!ok) throw new InvalidOperationException("[Threshold] " + step);
    }

    [UnityEditor.MenuItem("Tools/Mourneveil/First Night/Check threshold rules")]
    private static void Run()
    {
        foreach (ThresholdChoice choice in new[] { ThresholdChoice.Open, ThresholdChoice.Listen, ThresholdChoice.Hide })
        {
            ParkProgress s = new ParkProgress { rowenPledgeMask = 3, blood = 150f };
            Check(!ThresholdRules.Begin(s), "Missing route");
            s.supplyNetworkLevel = 1;
            Check(ThresholdRules.Begin(s) && !ThresholdRules.Begin(s), "One knock");
            Check(!MourneveilSanctuary.CanWelcome(s, MourneveilSanctuary.Silas), "Early recruitment");
            Check(ThresholdRules.Choose(s,choice) && !ThresholdRules.Choose(s,choice), "Single choice");
            s = JsonUtility.FromJson<ParkProgress>(JsonUtility.ToJson(s));
            if (s.currentHuman != null && string.IsNullOrEmpty(s.currentHuman.title) && s.currentHuman.bloodYield <= 0)
                s.currentHuman = null;
            Check(ThresholdRules.Resolve(s) && !ThresholdRules.Resolve(s), "Single reward");
            Check(s.blood == (choice == ThresholdChoice.Open ? 158f : 150f), "Flask");
            Check(ThresholdRules.Finish(s) && !ThresholdRules.Begin(s), "No repeat");
            Check(MourneveilSanctuary.Cost(s,MourneveilSanctuary.Silas) ==
                (choice == ThresholdChoice.Listen ? 18 : 30), "Mill");
            Check(MourneveilSanctuary.Cost(s,MourneveilSanctuary.Iva) ==
                (choice == ThresholdChoice.Hide ? 32 : 50), "Culvert");
            Check(!MourneveilSanctuary.TryWelcome(s,MourneveilSanctuary.Iva), "Second route");
            Check(MourneveilSanctuary.TryWelcome(s,MourneveilSanctuary.Silas), "Offer");
            s.thresholdStep = ThresholdStep.None;
            Check(!ThresholdRules.Begin(s), "Existing resident");
        }
        Debug.Log("[Mourneveil] Threshold checks passed.");
    }
}
#endif
