using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Mourneveil;
using static MourneveilCastleHub;

// Explicit values keep old saves and future additions independent of enum order.
public enum RowenBeat { Quiet = 0, Reply = 1, Pact = 2, Agreed = 3, Away = 4, Answer = 5, LastWord = 6, Remembered = 7 }
public enum RowenApproach { None = 0, Stay = 1, Ask = 2, Press = 3 }
public enum RowenSignal { None = 0, Pair = 1, Slow = 2 }
public enum RowenEnding { None = 0, Wait = 1, Ask = 2 }

public static class RowenBond
{
    public static bool Available(ParkProgress s)
    {
        if (s == null || s.currentHuman != null || s.firstNight != FirstNightStep.Free ||
            AshenHallRules.NeedsWelcome(s) || ThresholdRules.Pending(s)) return false;
        // An existing volunteer is identified by the invitation key, never by display name.
        return s.rowenBeat != RowenBeat.Quiet || s.thresholdStep == ThresholdStep.Done ||
            MourneveilSanctuary.Resident(s, MourneveilSanctuary.Silas) != null;
    }

    public static bool Approach(ParkProgress s, RowenApproach tone)
    {
        if (!Available(s) || s.rowenBeat != RowenBeat.Quiet ||
            (tone != RowenApproach.Stay && tone != RowenApproach.Ask && tone != RowenApproach.Press)) return false;
        s.rowenApproach = tone;
        s.rowenBeat = RowenBeat.Reply;
        return true;
    }

    public static bool Advance(ParkProgress s)
    {
        if (s.rowenBeat == RowenBeat.Reply) s.rowenBeat = RowenBeat.Pact;
        else if (s.rowenBeat == RowenBeat.LastWord) s.rowenBeat = RowenBeat.Remembered;
        else return false;
        return true;
    }

    public static bool Agree(ParkProgress s, RowenSignal signal)
    {
        if (s.rowenBeat != RowenBeat.Pact || (signal != RowenSignal.Pair && signal != RowenSignal.Slow)) return false;
        s.rowenSignal = signal;
        s.rowenBeat = RowenBeat.Agreed;
        return true;
    }

    public static bool Depart(ParkProgress s)
    {
        if (s.rowenBeat != RowenBeat.Agreed) return false;
        s.rowenBeat = RowenBeat.Away;
        return true;
    }

    public static bool Answer(ParkProgress s, RowenSignal signal)
    {
        if (s.rowenBeat != RowenBeat.Away || signal == RowenSignal.None || signal != s.rowenSignal) return false;
        s.rowenBeat = RowenBeat.Answer;
        return true;
    }

    public static bool End(ParkProgress s, RowenEnding ending)
    {
        if (s.rowenBeat != RowenBeat.Answer || (ending != RowenEnding.Wait && ending != RowenEnding.Ask)) return false;
        s.rowenEnding = ending;
        s.rowenBeat = RowenBeat.LastWord;
        return true;
    }

    public static string ButtonText(ParkProgress s)
    {
        switch (s.rowenBeat)
        {
            case RowenBeat.Quiet: return "TALK TO ROWEN";
            case RowenBeat.Agreed: return "ROWEN   /   OUR SIGNAL";
            case RowenBeat.Away: return "ROWEN   /   KNOCK";
            case RowenBeat.Remembered: return "ROWEN   /   MEMORIES";
            default: return "ROWEN   /   CONTINUE";
        }
    }

    public static string ReturnDetail(ParkProgress s)
    {
        if (!s.guidedHall) return "The latch lifts. Both candles are still burning.";
        return s.firstHuntSpared ? "Rowen hums the tune of the stranger you spared on your first hunt." :
            "Rowen sets a flask of deer blood by your chair. He remembers the first hunt.";
    }

    public static string Opening(ParkProgress s)
    {
        if (s.thresholdStep == ThresholdStep.Done)
        {
            if (s.thresholdChoice == ThresholdChoice.Open)
                return "When you reached for the latch, I caught your sleeve. You probably didn't feel it.\nFor a moment I thought I'd have to carry you back down those stairs.";
            if (s.thresholdChoice == ThresholdChoice.Listen)
                return "You heard Silas counting the steps from the mill. I was listening for someone else.\nI kept thinking there would be a second pair of boots.";
            if (s.thresholdChoice == ThresholdChoice.Hide)
                return "When you slipped into the shadows, I couldn't see you. I nearly called your name.\nYou'd think I'd be used to a quiet room by now.";
        }
        return "Silas asked why I light two candles when I sit here alone.\nI told him the window lets in a draught. He went and fixed it.";
    }

    public static string Reply(RowenApproach tone)
    {
        if (tone == RowenApproach.Stay)
            return "Thank you. I used to sit beside your coffin until the shorter candle went out.\nThen I'd light another and tell myself I still had time.";
        if (tone == RowenApproach.Ask)
            return "I was afraid you'd wake up while I was away. I left two candles by the coffin.\nOne to see by. One so you'd know somebody meant to come back.";
        return "I owe you an answer. I know that. But when you put your hand on the table like that,\nI start looking for the door. Please move it.";
    }

    public static string Lucien(RowenApproach tone)
    {
        if (tone == RowenApproach.Stay) return "Move your chair a little. I'll sit with you.";
        if (tone == RowenApproach.Ask) return "What were you afraid of, Rowen?";
        return "How much are you still keeping from me?";
    }

    public static string Pattern(RowenSignal signal)
    {
        return signal == RowenSignal.Pair ? "Two quick knocks, a pause, then one." : "Three slow knocks, evenly spaced.";
    }

    public static string ReturnLine(RowenApproach tone)
    {
        if (tone == RowenApproach.Stay)
            return "There you are. I pulled the other chair over before you came.\nThere's something I wanted to tell you while we were sitting here.";
        if (tone == RowenApproach.Ask)
            return "I counted your steps on the stairs. I thought about what you asked me.\nThere was one night when I almost didn't come back.";
        return "You moved your hand when I asked. I've been thinking about that.\nYou used to do something very small for me. I wonder if you remember.";
    }

    public static string LastWord(RowenApproach tone, RowenEnding ending)
    {
        if (ending == RowenEnding.Wait)
        {
            if (tone == RowenApproach.Stay)
                return "I used to read to you in the crypt. Sometimes I made up the last page.\nYou hated sad endings. I kept the book, if you'd like to hear it.";
            if (tone == RowenApproach.Ask)
                return "I stood outside the crypt with my bag packed. Then I remembered I'd promised to\nfinish reading you a story. A ridiculous reason to stay. It worked.";
            return "You'd ask once. Then you'd put both hands where I could see them and wait.\nI could say no to you. You have no idea how strange that felt.";
        }
        if (tone == RowenApproach.Stay)
            return "All right. I read to you every night. There was a page I could never get through.\nIf you want to know why, you'll have to let me find the words first.";
        if (tone == RowenApproach.Ask)
            return "I was going to leave you a letter. I wrote the first line eight times.\nIt always began with the same two words. 'Forgive me.'";
        return "No, Lucien. Tonight I'm keeping that memory to myself.\nYou asked if there's anything I still want from you. There is. Stay for a while.";
    }
}

[DisallowMultipleComponent]
public sealed class MourneveilRowen : MonoBehaviour
{
    private MourneveilParkGame game;
    private ParkProgress S { get { return game.State; } }
    private Action close;
    private DialoguePortraitLibrary portraits;
    private RawImage art;
    private Image face;
    private TMP_Text title, words, cue, previous, saveWarning;
    private readonly Button[] actions = new Button[3];
    private readonly TMP_Text[] captions = new TMP_Text[3];
    private Button back;
    private AudioSource speaker;
    private AudioClip knock;
    private bool playing;
    private float unlock;
    private int page;
    private static readonly Color Ink = new Color(.15f,.05f,.08f,.98f);
    private static readonly Color Wine = new Color(.36f,.076f,.14f,.99f);
    private static readonly Color Cream = new Color(1f,.91f,.8f);
    private static readonly Color Brass = new Color(.95f,.71f,.43f);

    public void Initialize(MourneveilParkGame owner, Action onClose)
    {
        game = owner;
        close = onClose;
        portraits = new DialoguePortraitLibrary();
        speaker = gameObject.AddComponent<AudioSource>();
        speaker.playOnAwake = false;
        speaker.spatialBlend = 0f;
        speaker.volume = .43f;
        RectTransform root = (RectTransform)transform;
        art = RectAt(root,"Rain at the window",0,0,1920,1080).gameObject.AddComponent<RawImage>();
        art.rectTransform.pivot = new Vector2(.5f,.5f);
        art.rectTransform.anchorMin = art.rectTransform.anchorMax = new Vector2(.5f,.5f);
        art.rectTransform.anchoredPosition = Vector2.zero;
        art.raycastTarget = false;
        FullImage(root,"Evening",new Color(.018f,.004f,.02f,.15f)).raycastTarget = true;

        RectTransform panel = RectAt(root,"Two Candles",0,0,1550,338);
        panel.anchorMin = panel.anchorMax = new Vector2(.5f,0f);
        panel.pivot = new Vector2(.5f,0f);
        panel.anchoredPosition = new Vector2(0,34);
        FullImage(panel,"Velvet",new Color(.047f,.012f,.032f,.975f));
        FullImage(RectAt(panel,"Copper",0,0,1550,3),"Edge",new Color(.64f,.29f,.22f));
        face = FullImage(RectAt(panel,"Friend",12,20,232,299),"Rowen",Color.white);
        face.preserveAspect = true;
        title = Label(panel,"Chapter","",21,Brass,TextAlignmentOptions.Left,267,16,885,37);
        previous = PageText(panel,"Lucien","",20,new Color(.83f,.7f,.72f),TextAlignmentOptions.Left,267,57,1225,38);
        words = PageText(panel,"Rowen","",25,Cream,TextAlignmentOptions.TopLeft,267,102,1225,96);
        cue = PageText(panel,"Signal","",19,Brass,TextAlignmentOptions.Left,267,200,1225,43);
        saveWarning = Label(panel,"Save warning","",16,Brass,TextAlignmentOptions.Right,849,16,437,37);
        back = ButtonAt(panel,"Leave","BACK TO HALL",1310,14,205,44,Leave,Ink);
        for (int i=0; i<3; i++)
        {
            int index=i;
            actions[i]=ButtonAt(panel,"Answer "+i,"",267+i*416,256,397,59,()=>Select(index),i==0?Wine:Ink);
            captions[i]=actions[i].GetComponentInChildren<TMP_Text>(true);
        }
        gameObject.SetActive(false);
    }

    public void Show()
    {
        gameObject.SetActive(true);
        transform.SetAsLastSibling();
        if (art.texture == null) art.texture = Resources.Load<Texture2D>("Mourneveil/TwoCandles");
        art.enabled = art.texture != null;
        if (knock == null) knock = Resources.Load<AudioClip>("Mourneveil/ThresholdKnock");
        OnRectTransformDimensionsChange();
        page = 0;
        saveWarning.text = "";
        back.GetComponentInChildren<TMP_Text>(true).text = "BACK TO HALL";
        Render();
    }

    private void OnRectTransformDimensionsChange()
    {
        if (art == null) return;
        Vector2 size = ((RectTransform)transform).rect.size;
        art.rectTransform.sizeDelta = new Vector2(1920,1080)*Mathf.Max(size.x/1920f,size.y/1080f);
    }

    private bool Ready { get { return isActiveAndEnabled && !playing && Time.unscaledTime >= unlock; } }

    private void Update()
    {
        foreach (Button b in actions) b.interactable = Ready;
    }

    private void Options(string a, string b = null, string c = null)
    {
        Option(0,a); Option(1,b); Option(2,c);
        unlock = Time.unscaledTime + .45f;
    }

    private void Option(int i, string text)
    {
        actions[i].interactable = false;
        actions[i].gameObject.SetActive(text != null);
        captions[i].text = text ?? "";
    }

    private void Line(string chapter, string lead, string line, string tip, DialogueEmotion emotion)
    {
        title.text = "ROWEN     /     " + chapter;
        previous.text = lead;
        words.text = line;
        cue.text = tip;
        face.sprite = portraits.Get("Rowen",emotion);
        face.enabled = face.sprite != null;
    }

    private void Render()
    {
        RowenApproach tone = S.rowenApproach;
        string rhythm = RowenBond.Pattern(S.rowenSignal);
        switch (S.rowenBeat)
        {
            case RowenBeat.Quiet:
                Line("TWO CANDLES","Rowen turns the shorter candle in its dish.",RowenBond.Opening(S),
                    "What do you say?",DialogueEmotion.Worried);
                Options("SIT WITH HIM","ASK WHAT HE FEARED","PRESS HIM FOR THE TRUTH");
                break;
            case RowenBeat.Reply:
                Line("TWO CANDLES","Lucien  /  " + RowenBond.Lucien(tone),RowenBond.Reply(tone),
                    tone == RowenApproach.Press ? "Lucien takes his hand off the table." : "Rain taps against the glass.",
                    tone == RowenApproach.Press ? DialogueEmotion.Scared : DialogueEmotion.Sad);
                Options("CONTINUE");
                break;
            case RowenBeat.Pact:
                Line("A PRIVATE SIGNAL","Rowen taps the wood with one finger.",
                    "I want a knock that's just ours. When you get back from the park, use it at this door.\nI'll know it's you before you say a word.",
                    "Choose a rhythm. You can listen to it again before leaving.",DialogueEmotion.Neutral);
                Options("TWO QUICK, THEN ONE","THREE SLOW KNOCKS");
                break;
            case RowenBeat.Agreed:
                Line("OUR SIGNAL","Lucien drums the rhythm on the table.",rhythm + "\nI'll leave the second candle burning.",
                    "Return to the hall, go to the park with H, then come back. No hunting required.",DialogueEmotion.Relieved);
                Options("RETURN TO THE HALL","HEAR IT AGAIN");
                break;
            case RowenBeat.Away:
                Line("THE RETURN","A strip of light lies beneath the door.",
                    "Lucien? If that's you, give me our knock.",
                    "Choose the rhythm you agreed on. There is no time limit.",DialogueEmotion.Worried);
                Options("TWO QUICK, THEN ONE","THREE SLOW KNOCKS","REMIND ME");
                break;
            case RowenBeat.Answer:
                Line("THE OTHER CHAIR",RowenBond.ReturnDetail(S),RowenBond.ReturnLine(tone),
                    "Rowen looks down at his hands.",DialogueEmotion.Neutral);
                Options("GIVE HIM TIME","ASK HIM TO TELL YOU");
                break;
            case RowenBeat.LastWord:
                Line("THE OTHER CHAIR",SecondLine(),RowenBond.LastWord(tone,S.rowenEnding),
                    "You can revisit this conversation under ROWEN / MEMORIES.",LastEmotion());
                Options("KEEP THIS MEMORY");
                break;
            case RowenBeat.Remembered:
                History();
                break;
        }
    }

    private string SecondLine()
    {
        return S.rowenEnding == RowenEnding.Wait ? "Lucien sits beside him and waits." : "Lucien  /  Will you tell me now?";
    }

    private DialogueEmotion LastEmotion()
    {
        return S.rowenEnding == RowenEnding.Wait ? DialogueEmotion.Relieved : DialogueEmotion.Sad;
    }

    private void History()
    {
        string heading = "MEMORIES    " + (page + 1) + " / 4";
        string tip = "Our signal    /    " + RowenBond.Pattern(S.rowenSignal);
        if (page == 0) Line(heading,"Two candles by the window",RowenBond.Opening(S),tip,DialogueEmotion.Worried);
        if (page == 1) Line(heading,"Lucien  /  "+RowenBond.Lucien(S.rowenApproach),RowenBond.Reply(S.rowenApproach),
            tip,S.rowenApproach == RowenApproach.Press ? DialogueEmotion.Scared : DialogueEmotion.Sad);
        if (page == 2) Line(heading,RowenBond.ReturnDetail(S),RowenBond.ReturnLine(S.rowenApproach),tip,DialogueEmotion.Neutral);
        if (page == 3) Line(heading,SecondLine(),RowenBond.LastWord(S.rowenApproach,S.rowenEnding),tip,LastEmotion());
        Options(page == 0 ? null : "PREVIOUS",page == 3 ? null : "NEXT","PLAY OUR SIGNAL");
    }

    private void SaveAndRender()
    {
        saveWarning.text = game.SaveCheckpoint() ? "" : "Save failed. Back to Hall will retry.";
        Render();
    }

    private void Select(int index)
    {
        if (!Ready || !actions[index].gameObject.activeSelf) return;
        RowenSignal signal = index == 0 ? RowenSignal.Pair : RowenSignal.Slow;
        switch (S.rowenBeat)
        {
            case RowenBeat.Quiet:
                if (RowenBond.Approach(S,(RowenApproach)(index+1))) SaveAndRender();
                break;
            case RowenBeat.Reply:
                if (RowenBond.Advance(S)) SaveAndRender();
                break;
            case RowenBeat.Pact:
                if (RowenBond.Agree(S,signal)) { SaveAndRender(); StartCoroutine(Play(signal,false)); }
                break;
            case RowenBeat.Agreed:
                if (index == 0) Leave(); else StartCoroutine(Play(S.rowenSignal,false));
                break;
            case RowenBeat.Away:
                if (index == 2) cue.text = "You agreed on this    /    " + RowenBond.Pattern(S.rowenSignal);
                else StartCoroutine(Play(signal,true));
                break;
            case RowenBeat.Answer:
                if (RowenBond.End(S,index == 0 ? RowenEnding.Wait : RowenEnding.Ask)) SaveAndRender();
                break;
            case RowenBeat.LastWord:
                if (RowenBond.Advance(S)) { SaveAndRender(); if (saveWarning.text == "") close(); }
                break;
            case RowenBeat.Remembered:
                if (index == 2) StartCoroutine(Play(S.rowenSignal,false));
                else { page = Mathf.Clamp(page + (index == 0 ? -1 : 1),0,3); History(); }
                break;
        }
    }

    private IEnumerator Play(RowenSignal signal, bool answer)
    {
        playing = true;
        string original = cue.text;
        bool pair = signal == RowenSignal.Pair;
        for (int i = 0; i<3; i++)
        {
            if (knock != null) speaker.PlayOneShot(knock,.86f);
            cue.text = i==0 ? "KNOCK" : i==1 ? (pair ? "KNOCK  KNOCK" : "KNOCK        KNOCK") :
                (pair ? "KNOCK  KNOCK                KNOCK" : "KNOCK        KNOCK        KNOCK");
            yield return new WaitForSecondsRealtime(i==2 ? .54f : pair ? (i==0 ? .31f : 1.16f) : .85f);
        }
        playing = false;
        unlock = Time.unscaledTime + .3f;
        if (!answer) cue.text = original;
        else if (RowenBond.Answer(S,signal)) SaveAndRender();
        else cue.text = "A whisper through the door    /    " + RowenBond.Pattern(S.rowenSignal);
    }

    public void Leave()
    {
        if (!isActiveAndEnabled) return;
        if (saveWarning.text != "" && !game.SaveCheckpoint())
        {
            saveWarning.text = "Save failed. Leaving keeps this session only.";
            back.GetComponentInChildren<TMP_Text>(true).text = "LEAVE ANYWAY";
            if (!allowUnsavedExit) { allowUnsavedExit = true; return; }
        }
        close();
    }

    private bool allowUnsavedExit;
    private void OnDisable()
    {
        StopAllCoroutines();
        playing = false;
        allowUnsavedExit = false;
        if (speaker != null) speaker.Stop();
    }
    private void OnDestroy() { if (portraits != null) portraits.Dispose(); }
}

#if UNITY_EDITOR
internal static class MourneveilRowenChecks
{
    private static void Check(bool ok, string step)
    {
        if (!ok) throw new InvalidOperationException("[Two Candles] " + step);
    }

    [UnityEditor.MenuItem("Tools/Mourneveil/First Night/Check Rowen rules")]
    private static void Run()
    {
        ParkProgress old = new ParkProgress();
        Check(!RowenBond.Available(old), "Too soon");
        old.followers.Add(new ParkFollower { title = "Silas" });
        Check(!RowenBond.Available(old), "Only a namesake");
        old.followers[0].sanctuaryKey = MourneveilSanctuary.Silas.Key;
        Check(RowenBond.Available(old), "Legacy volunteer");
        old.currentHuman = new ParkHuman { title = "A stranger", bloodYield = 12 };
        Check(!RowenBond.Available(old), "Hunt in progress");
        foreach (RowenApproach tone in new[] { RowenApproach.Stay, RowenApproach.Ask, RowenApproach.Press })
        foreach (RowenSignal rhythm in new[] { RowenSignal.Pair, RowenSignal.Slow })
        foreach (RowenEnding ending in new[] { RowenEnding.Wait, RowenEnding.Ask })
        {
            var p = new ParkProgress { thresholdStep=ThresholdStep.Done, thresholdChoice=ThresholdChoice.Listen,
                guidedHall=true, hallCacheOpened=true, blood=38f, rowenPledgeMask=1 };
            Check(!RowenBond.Depart(p) && RowenBond.Approach(p,tone) && !RowenBond.Approach(p,tone), "Tone");
            Check(RowenBond.Advance(p) && RowenBond.Agree(p,rhythm) && !RowenBond.Agree(p,rhythm), "Pact");
            Check(!RowenBond.Answer(p,rhythm) && RowenBond.Depart(p) && !RowenBond.Depart(p), "Departure");
            p = JsonUtility.FromJson<ParkProgress>(JsonUtility.ToJson(p));
            RowenSignal other = rhythm == RowenSignal.Pair ? RowenSignal.Slow : RowenSignal.Pair;
            Check(!RowenBond.Answer(p,other) && RowenBond.Answer(p,rhythm), "Signal");
            Check(RowenBond.End(p,ending) && RowenBond.Advance(p) && !RowenBond.Advance(p), "Ending");
            Check(p.rowenBeat==RowenBeat.Remembered && p.rowenApproach==tone &&
                p.rowenEnding==ending && p.rowenSignal==rhythm && p.blood==38f && p.rowenPledgeMask==1 &&
                MourneveilSanctuary.Cost(p,MourneveilSanctuary.Silas)==18, "Independent memory");
        }
        Debug.Log("[Mourneveil] Two Candles checks passed.");
    }
}
#endif
