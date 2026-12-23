using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Mourneveil;
using static MourneveilCastleHub;

// A previous release has guidedHall == false. Its existing tabs remain available.
public static class AshenHallRules
{
    public const int CacheBlood = 12;
    public static int Note(int step) { return step == 0 ? 0 : step == 1 ? 2 : 1; }

    public static bool NeedsWelcome(ParkProgress s)
    {
        return s.guidedHall && !s.hallCacheOpened;
    }

    public static bool ShowOrders(ParkProgress s)
    {
        return !s.guidedHall || (s.hallCacheOpened && s.followers != null && s.followers.Count > 0);
    }

    public static bool ShowLibrary(ParkProgress s)
    {
        return !s.guidedHall || (ShowOrders(s) && s.supplyNetworkLevel >= 2);
    }

    public static bool Light(ParkProgress s)
    {
        if (s.hallCandle || s.hallCacheOpened || s.currentHuman != null) return false;
        s.hallCandle = true;
        s.hallNotes = 0;
        return true;
    }

    public static bool TryNote(ParkProgress s, int key)
    {
        if (!s.hallCandle || s.hallCacheOpened || s.currentHuman != null ||
            s.hallNotes < 0 || s.hallNotes >= 3 || key != Note(s.hallNotes)) return false;
        s.hallNotes++;
        return true;
    }

    public static bool Claim(ParkProgress s)
    {
        if (!s.hallCandle || s.hallCacheOpened || s.currentHuman != null || s.hallNotes != 3) return false;
        s.hallCacheOpened = true;
        s.blood += CacheBlood;
        s.lastMessage = "The tune from the park opened the music box. Rowen had saved " +
            CacheBlood + " Blood for our return.";
        return true;
    }
}

[DisallowMultipleComponent]
public sealed class MourneveilHallReturn : MonoBehaviour
{
    private MourneveilParkGame game;
    private ParkProgress State { get { return game.State; } }
    private Action finished;
    private MourneveilChimes chimes;
    private DialoguePortraitLibrary portraits;
    private Image veil, fire, portrait;
    private Texture2D glow;
    private Sprite halo;
    private TMP_Text title, words, feedback;
    private Button light, repeat, claim, later;
    private readonly Button[] keys = new Button[3];
    private readonly TMP_Text[] keyText = new TMP_Text[3];
    private readonly Image[] keyFace = new Image[3];
    private Image heldLight;
    private readonly string[] names = { "I", "II", "III" };
    private static readonly Color Amber = new Color(0.95f, 0.68f, 0.32f);
    private static readonly Color Wine = new Color(0.32f, 0.065f, 0.12f, 1f);
    private static readonly Color Cream = new Color(1f, 0.91f, 0.77f);
    private float nextInput;
    private bool guide;
    private int litKey = -1;
    private bool KeysActive { get { return State.hallCandle && State.hallNotes < 3; } }

    public void Initialize(MourneveilParkGame owner, Action finish)
    {
        game = owner;
        finished = finish;
        portraits = new DialoguePortraitLibrary();
        chimes = gameObject.AddComponent<MourneveilChimes>();
        veil = FullImage((RectTransform)transform, "Dusk", new Color(.018f,.006f,.03f,.74f));
        veil.raycastTarget = true;
        CreateLight();
        light = ButtonAt(transform, "Light", "LIGHT THE CANDLE", 301, 620, 298, 62, LightCandle, Wine);
        RectTransform panel = RectAt(transform, "Rowen by the hearth", 230, 728, 1460, 286);
        FullImage(panel, "Velvet", new Color(.055f,.015f,.033f,.97f));
        FullImage(RectAt(panel,"Copper rule",0,0,1460,3),"Edge",new Color(.57f,.23f,.22f));
        portrait = FullImage(RectAt(panel, "Friend", 14, 17, 211, 251), "Rowen", Color.white);
        portrait.preserveAspect = true;
        title = Label(panel,"Chapter","",21,Amber,TextAlignmentOptions.Left,249,18,1150,35);
        words = PageText(panel,"Dialogue","",25,Cream,TextAlignmentOptions.TopLeft,249,65,1164,85);
        feedback = Label(panel,"Guidance","",19,Amber,TextAlignmentOptions.Left,249,151,1150,36);
        for (int k = 0; k < keys.Length; k++)
        {
            int index = k;
            keys[k] = ButtonAt(panel,"Bell "+k,names[k],249+k*165,202,150,60,()=>Press(index),Wine);
            keyFace[k] = keys[k].GetComponent<Image>();
            keyText[k] = keys[k].GetComponentInChildren<TMP_Text>(true);
            keyText[k].fontSize = 25;
            keys[k].transition = Selectable.Transition.None;
        }
        repeat = ButtonAt(panel,"Repeat","PLAY AGAIN",770,202,242,60,Replay,Wine);
        claim = ButtonAt(panel,"Open cache","TAKE THE FLASKS   /   +" + AshenHallRules.CacheBlood +
            " BLOOD",249,202,490,60,TakeCache,Wine);
        later = ButtonAt(panel,"Later","LATER",1200,202,208,60,Later,new Color(.16f,.08f,.10f));
        gameObject.SetActive(false);
    }

    private void CreateLight()
    {
        const int side = 96;
        glow = new Texture2D(side,side,TextureFormat.RGBA32,false);
        glow.wrapMode = TextureWrapMode.Clamp;
        for (int y=0;y<side;y++) for (int x=0;x<side;x++)
        {
            float r = new Vector2(x-47.5f,y-47.5f).magnitude / 48f;
            glow.SetPixel(x,y,new Color(1,1,1,Mathf.Pow(Mathf.Max(0,1-r),2.6f)));
        }
        glow.Apply(false,true);
        halo = Sprite.Create(glow,new UnityEngine.Rect(0,0,side,side),new Vector2(.5f,.5f),100f,0,SpriteMeshType.FullRect);
        fire = FullImage(RectAt(transform,"Candle glow",185,292,530,520),"Embers",Color.clear);
        fire.sprite = halo;
        // A softer light stays in the room between visits, even before the first supply route.
        RectTransform anchor = RectAt(transform.parent,"First Candle",245,354,410,396);
        anchor.SetSiblingIndex(2);
        heldLight = FullImage(anchor,"Afterglow",new Color(1f,.53f,.22f,.24f));
        heldLight.sprite = halo;
        heldLight.enabled = State.hallCandle;
    }

    public void Show()
    {
        transform.SetAsLastSibling();
        gameObject.SetActive(true);
        guide = false;
        litKey = -1;
        nextInput = Time.unscaledTime + .45f;
        veil.color = new Color(.018f,.006f,.03f, State.hallCandle ? .27f : .74f);
        RefreshStory();
        if (KeysActive) Replay();
    }

    private void RefreshStory()
    {
        bool dark = !State.hallCandle;
        light.gameObject.SetActive(dark);
        later.gameObject.SetActive(!State.guidedHall);
        claim.gameObject.SetActive(!dark && !KeysActive);
        repeat.gameObject.SetActive(KeysActive);
        foreach (Button b in keys) b.gameObject.SetActive(KeysActive);
        portrait.sprite = portraits.Get("Rowen", dark ? DialogueEmotion.Worried :
            KeysActive ? DialogueEmotion.Neutral : DialogueEmotion.Relieved);
        portrait.enabled = portrait.sprite != null;
        if (dark)
        {
            title.text = "ROWEN     /     BENEATH THE CHAPEL";
            words.text = !State.guidedHall ? "I found something of yours under the chapel stairs. Come closer." :
                State.firstHuntSpared ? "You let that stranger walk away. I used to wonder how much of you would wake up." :
                "You stopped while their heart was still beating. I know what that cost you.";
            feedback.text = "There is a candle on the left. Light it for me.";
        }
        else if (KeysActive)
        {
            title.text = "ROWEN     /     THREE NOTES";
            words.text = State.guidedHall ? "Your old music box. That's the tune we heard in the park.\nWatch the keys, then play the same three notes." :
                "Your old music box. Do your fingers remember?\nWatch the keys, then play the same three notes.";
            ShowProgress();
        }
        else
        {
            title.text = "ROWEN     /     A HIDDEN DRAWER";
            words.text = "I kept a little animal blood here for the night you came home.\nYou always left the last note to me.";
            feedback.text = "The drawer clicks open. The flasks are still cold.";
        }
        UpdateButtons();
    }

    private void ShowProgress()
    {
        feedback.text = State.hallNotes == 0 ? "Your turn. You can play the tune again." :
            "You remembered " + State.hallNotes + " of 3. Keep going.";
    }

    private bool Ready()
    {
        return isActiveAndEnabled && Time.unscaledTime >= nextInput && !chimes.Playing;
    }

    private void LightCandle()
    {
        if (!Ready() || !AshenHallRules.Light(State)) return;
        heldLight.enabled = true;
        game.SaveCheckpoint();
        RefreshStory();
        Replay();
    }

    private void Replay()
    {
        if (!KeysActive || chimes.Playing) return;
        feedback.text = "Watch the gold keys...";
        chimes.Demonstrate(key => {
            litKey = key;
            if (key >= 0) feedback.text = "The music box plays    /    " + names[key];
            else if (!chimes.Playing) ShowProgress();
            UpdateButtons();
        });
        UpdateButtons();
    }

    private void Press(int key)
    {
        if (!Ready() || !KeysActive) return;
        chimes.Strike(key);
        nextInput = Time.unscaledTime + .24f;
        if (!AshenHallRules.TryNote(State,key))
        {
            guide = true;
            feedback.text = "Almost. Try the gold key. You keep the notes you got right.";
            UpdateButtons();
            return;
        }
        game.SaveCheckpoint();
        if (State.hallNotes == 3)
        {
            nextInput = Time.unscaledTime + 1.15f;
            StartCoroutine(RowensReply());
        }
        RefreshStory();
    }

    private System.Collections.IEnumerator RowensReply()
    {
        yield return new WaitForSecondsRealtime(.52f);
        chimes.Strike(3);
    }

    private void TakeCache()
    {
        if (!Ready() || !AshenHallRules.Claim(State)) return;
        game.SaveCheckpoint();
        finished();
    }

    private void Later() { if (!State.guidedHall) finished(); }

    private void UpdateButtons()
    {
        bool ready = Ready();
        light.interactable = claim.interactable = repeat.interactable = ready;
        if (!KeysActive) return;
        int mark = chimes.Playing ? litKey : guide ? AshenHallRules.Note(State.hallNotes) : -1;
        for (int i = 0; i < keys.Length; i++)
        {
            keys[i].interactable = ready;
            keyFace[i].color = i == mark ? Amber : Wine;
            keyText[i].color = i == mark ? Color.black : Cream;
        }
    }

    private void Update()
    {
        if (game == null) return;
        Color shade = veil.color;
        shade.a = Mathf.MoveTowards(shade.a, State.hallCandle ? .27f : .74f, Time.unscaledDeltaTime*.62f);
        veil.color = shade;
        float strength = State.hallCandle ? .57f : .12f;
        fire.color = new Color(1,.51f,.18f,strength + .045f*Mathf.Sin(Time.unscaledTime*5f));
        UpdateButtons();
    }

    private void OnDestroy()
    {
        if (portraits != null) portraits.Dispose();
        if (halo != null) Destroy(halo);
        if (glow != null) Destroy(glow);
    }
}

#if UNITY_EDITOR
internal static class MourneveilHallChecks
{
    private static void Require(bool ok, string step)
    {
        if (!ok) throw new InvalidOperationException("[First Light] Failed: " + step);
    }

    [UnityEditor.MenuItem("Tools/Mourneveil/First Night/Check hall rules")]
    private static void Check()
    {
        ParkProgress old = JsonUtility.FromJson<ParkProgress>("{\"version\":1,\"blood\":40}");
        Require(!AshenHallRules.NeedsWelcome(old) && AshenHallRules.ShowOrders(old)
            && AshenHallRules.ShowLibrary(old) && old.blood == 40, "legacy profile");
        ParkProgress p = new ParkProgress { guidedHall = true, firstHuntSpared = true };
        Require(AshenHallRules.NeedsWelcome(p) && !AshenHallRules.Claim(p), "dark");
        Require(AshenHallRules.Light(p) && !AshenHallRules.Light(p), "one flame");
        Require(AshenHallRules.TryNote(p,0) && !AshenHallRules.TryNote(p,1) && p.hallNotes == 1, "wrong note");
        p = JsonUtility.FromJson<ParkProgress>(JsonUtility.ToJson(p));
        if (p.currentHuman != null && string.IsNullOrEmpty(p.currentHuman.title)
            && p.currentHuman.bloodYield <= 0) p.currentHuman = null;
        Require(p.firstHuntSpared && p.hallCandle && AshenHallRules.TryNote(p,2), "resume");
        Require(!AshenHallRules.Claim(p) && AshenHallRules.TryNote(p,1), "last note");
        Require(AshenHallRules.Claim(p) && !AshenHallRules.Claim(p) && p.blood == AshenHallRules.CacheBlood,
            "single payment");
        Require(!AshenHallRules.NeedsWelcome(p) && !AshenHallRules.ShowOrders(p), "empty hall");
        if (p.followers == null) p.followers = new System.Collections.Generic.List<ParkFollower>();
        p.followers.Add(new ParkFollower());
        Require(AshenHallRules.ShowOrders(p) && !AshenHallRules.ShowLibrary(p), "one ally");
        p.supplyNetworkLevel = 2;
        Require(AshenHallRules.ShowLibrary(p), "library entrance");
        Debug.Log("[Mourneveil] First Light checks passed.");
    }
}
#endif
