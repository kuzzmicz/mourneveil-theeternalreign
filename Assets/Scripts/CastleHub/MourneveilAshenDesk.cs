using System;
using UnityEngine.EventSystems;
using Topic = MourneveilLittleThings.Topic;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static MourneveilCastleHub;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// The desk is a view of ParkProgress. No secondary inventory, rewards or save migration.
internal static class AshenDeskRules
{
    internal static bool SecondCandle(ParkProgress s)
    {
        return s.rowenBeat != RowenBeat.Quiet;
    }
    internal static bool Banner(ParkProgress s)
    {
        return s.supplyNetworkLevel >= 3 && s.followers != null && s.followers.Count >= 2;
    }
    internal static bool HasBow(ParkProgress s)
    {
        return MourneveilSanctuary.Resident(s, MourneveilSanctuary.Silas) != null;
    }
    internal static bool HasNotes(ParkProgress s)
    {
        return MourneveilSanctuary.Resident(s, MourneveilSanctuary.Iva) != null;
    }
}

internal sealed class MourneveilAshenDesk
{
    internal enum ActionId { Book, Ledger, Portrait, Map, Letter, Candles, Flask, Crate, Door, Bow, Notes, Reader }
    private sealed class Spot
    {
        internal Button hit;
        internal RectTransform tag;
        internal TMP_Text label;
        internal Image edge;
        internal bool enabled;
    }

    private const string Path = "Mourneveil/AshenDesk/";
    private readonly Dictionary<ActionId, Spot> spots = new Dictionary<ActionId, Spot>();
    private readonly RectTransform surface;
    private readonly Action<ActionId> select;
    private readonly RawImage candle2, glow, glow2, flame, flame2, letter, portrait, map, crate, bow, notes, banner;
    private readonly Image night;
    private readonly TMP_Text message, speaker, legend;
    private readonly MourneveilLittleThings moments = new MourneveilLittleThings();
    private readonly MourneveilDeskReader reader;
    private ParkProgress progress;
    private bool readerPresent, extraCandle;
    private string shownText;
    private readonly CanvasGroup storyNote;
    private readonly Button names;
    private readonly RectTransform[] motes = new RectTransform[12];
    private readonly Color ink = new Color(.051f,.042f,.084f,.94f);
    private readonly Color wheat = new Color(.98f,.84f,.62f);
    private Spot hovered;
    private bool pinned, allowed, complete = true;
    private float showUntil, pulseUntil;
    private bool namesLastFrame;
    private readonly RectTransform flask;
    internal bool Installed { get { return complete; } }
    internal bool Visible { get { return surface.gameObject.activeSelf; } }

    internal MourneveilAshenDesk(RectTransform parent, Button background, Action<ActionId> click,
        UnityEngine.Events.UnityAction overview, UnityEngine.Events.UnityAction hall)
    {
        select = click;
        surface = RectAt(parent,"The writing desk",0,0,1920,1080);
        RawImage room = Art("Vestry",0,0,480,270);
        room.raycastTarget = true;
        Button clear = room.gameObject.AddComponent<Button>();
        clear.transition = Selectable.Transition.None;
        clear.onClick.AddListener(() => background.onClick.Invoke());
        // Props use a virtual 480 x 270 grid. Replacing a texture keeps its hit area.
        // A handful of dust specks drift only in the moonbeam. No gameplay timers.
        for (int i=0; i<motes.Length; ++i)
        {
            motes[i] = RectAt(surface,"Dust "+i,0,0,2+i%3,2+i%3);
            FullImage(motes[i],"Moon dust",new Color(.74f,.85f,.97f,.18f+.07f*(i%4)));
        }
        banner = Art("Banner",3,44,30,139);
        bow = Art("Bow",121,46,47,130);
        map = Art("Map",283,52,88,86);
        notes = Art("Notes",309,118,60,43);
        reader = new MourneveilDeskReader(surface);
        portrait = Art("Portrait",59,146,49,62);
        Art("Quill",145,150,41,63);
        Art("Ledger",100,190,90,48);
        letter = Art("Letters",18,204,74,38);
        crate = Art("Crate",363,166,82,75);
        flask = Art("Flask",282,172,52,63).rectTransform;
        night = FullImage(surface,"Evening light",Color.clear);
        Art("Candle",195,140,54,73);
        candle2 = Art("Second",232,166,33,50);
        glow = Art("Glow",161,92,121,121);
        glow2 = Art("Glow",188,114,121,121);
        flame = Art("Flame",214,138,15,21);
        flame2 = Art("Flame",241,160,15,21);
        reader.BuildSmoke(surface);
        // Hit areas are non-overlapping. Label positions are independent of their hit boxes.
        Add(ActionId.Reader, "Rowen",200,85,72,45,236,73);
        Add(ActionId.Book, "Chronicle",39,77,82,69,75,68);
        Add(ActionId.Portrait, "Servants",56,146,49,58,79,158);
        Add(ActionId.Letter, "Letters",16,204,79,39,50,239);
        Add(ActionId.Ledger, "Upgrades",105,178,85,62,146,236);
        Add(ActionId.Candles, "Rowen",193,130,73,91,229,224);
        Add(ActionId.Flask, "Gather  +1 Blood",278,168,60,72,304,237);
        Add(ActionId.Crate, "Gather  +1 Blood",361,164,85,78,405,238);
        Add(ActionId.Map, "Expeditions",284,56,86,62,325,62);
        Add(ActionId.Door, "Park  [H]",389,54,67,109,422,105);
        Add(ActionId.Bow, "Silas' bow",121,56,44,119,150,88);
        Add(ActionId.Notes, "Iva's notes",307,118,64,44,338,148);

        // Left click is still Two Candles. A separate right click is optional after the ending.
        var candleEvents = spots[ActionId.Candles].hit.gameObject.AddComponent<EventTrigger>();
        var right = new EventTrigger.Entry { eventID=EventTriggerType.PointerClick };
        right.callback.AddListener(data => {
            var mouse = data as PointerEventData;
            if (mouse != null && mouse.button == PointerEventData.InputButton.Right &&
                readerPresent && spots[ActionId.Candles].enabled)
                PlayMoment(Topic.Candle,ActionId.Reader);
        });
        candleEvents.triggers.Add(right);

        FullImage(RectAt(surface,"Top wash",0,0,1920,80),"Shade",new Color(.045f,.035f,.07f,.88f));
        ButtonAt(surface,"One evening","ASHEN HALL     /     OVERVIEW",32,12,395,56,overview,ink);
        FullImage(RectAt(surface,"Table edge",0,990,1920,90),"Shade",ink);
        ButtonAt(surface,"The other side","VIEW HALL",32,1007,194,52,hall,ink);
        names = ButtonAt(surface,"Names","SHOW NAMES   [TAB]",247,1007,247,52,()=> { pinned=!pinned; showUntil=0; },ink);
        legend = names.GetComponentInChildren<TMP_Text>(true);
        Label(surface,"Park hint","H    Return to the park",19,wheat,TextAlignmentOptions.Left,538,1005,410,56);
        RectTransform note = RectAt(surface,"Around the table",604,84,710,91);
        storyNote = note.gameObject.AddComponent<CanvasGroup>();
        storyNote.interactable = storyNote.blocksRaycasts = false;
        storyNote.alpha = 0;
        FullImage(note,"Ink",ink);
        FullImage(RectAt(note,"Brass hairline",0,89,710,2),"Brass",new Color(.65f,.4f,.24f));
        speaker = Label(note,"Speaker","",16,wheat,TextAlignmentOptions.Center,6,1,698,25);
        message = PageText(note,"Words","",21,new Color(1f,.92f,.81f),TextAlignmentOptions.Center,9,25,692,60);
        SetVisible(false);
    }

    private RawImage Art(string key, int x, int y, int w, int h)
    {
        RawImage sprite = RectAt(surface,key,x*4,y*4,w*4,h*4).gameObject.AddComponent<RawImage>();
        sprite.texture = Resources.Load<Texture2D>(Path+key);
        sprite.raycastTarget = false;
        if (sprite.texture == null)
        {
            Debug.LogWarning("[Ashen Hall] Missing "+Path+key+". Using the hall view.");
            complete = false;
        }
        return sprite;
    }

    private void Add(ActionId id, string text, int x, int y, int w, int h, int tagX, int tagY)
    {
        var spot = new Spot();
        spots.Add(id,spot);
        spot.hit = ButtonAt(surface,"Inspect "+id,"",x*4,y*4,w*4,h*4,()=>Activate(id),Color.clear);
        spot.hit.targetGraphic = spot.hit.GetComponent<Image>();
        spot.hit.transition = Selectable.Transition.None;
        spot.hit.navigation = new Navigation { mode=Navigation.Mode.None };
        var relay = spot.hit.gameObject.AddComponent<MourneveilCastleHoverZone>();
        relay.enter = () => { if (spot.enabled) hovered=spot; };
        relay.exit = () => { if (hovered==spot) hovered=null; };
        int width = id==ActionId.Candles ? 370 : 223;
        spot.tag = RectAt(surface,"Name "+id,tagX*4-width/2,tagY*4-20,width,40);
        FullImage(spot.tag,"Shade",ink);
        spot.edge = FullImage(RectAt(spot.tag,"Thread",0,38,width,2),"Edge",wheat);
        spot.label = Label(spot.tag,"Name",text,18,wheat,TextAlignmentOptions.Center,3,0,width-6,38);
        spot.tag.gameObject.SetActive(false);
    }

    private void Activate(ActionId id)
    {
        if (!allowed || !Visible || !spots[id].enabled) return;
        switch (id)
        {
            case ActionId.Reader:
                PlayMoment(Topic.Rowen,id);
                return;
            case ActionId.Bow:
                PlayMoment(MourneveilLittleThings.Home(progress,MourneveilSanctuary.Silas)
                    ? Topic.Chair : Topic.EmptyBow,id);
                return;
            case ActionId.Notes:
                PlayMoment(MourneveilLittleThings.Home(progress,MourneveilSanctuary.Iva)
                    ? Topic.Watch : Topic.EmptyMap,id);
                return;
        }
        EndMoment();
        select(id);
    }

    private void PlayMoment(Topic topic, ActionId source)
    {
        if (!allowed || !Visible || progress==null || !spots[source].enabled) return;
        if (!moments.Tap(topic,progress,Time.unscaledTime)) return;
        select(source); // Close a pinned drawer without invoking a story or awarding resources.
        DrawMoment(Time.unscaledTime);
    }

    private void EndMoment()
    {
        moments.Clear();
        storyNote.alpha=0;
        shownText=null;
        DrawMoment(Time.unscaledTime);
    }

    private void DrawMoment(float t)
    {
        bool dark=extraCandle && moments.Dark;
        bool lit=extraCandle && !dark;
        if (flame2.gameObject.activeSelf!=lit) flame2.gameObject.SetActive(lit);
        if (glow2.gameObject.activeSelf!=lit) glow2.gameObject.SetActive(lit);
        reader.Draw(readerPresent,moments.Frame(t),dark,t);
        if (!moments.Talking || moments.Caption.words==shownText) return;
        shownText=moments.Caption.words;
        message.text=shownText;
        speaker.text=moments.SpeakerLabel();
    }

    internal void Gathered() { pulseUntil = Time.unscaledTime + .22f; }

    internal void SetVisible(bool value)
    {
        surface.gameObject.SetActive(value && complete);
        ResetFocus();
    }

    internal void ResetFocus()
    {
        hovered=null;
        allowed=false;
        showUntil=Time.unscaledTime+4f;
        moments.ResetVisit();
        EndMoment();
        foreach (Spot s in spots.Values) s.tag.gameObject.SetActive(false);
    }

    private void Enable(ActionId id, bool value)
    {
        Spot s=spots[id];
        if (!value && hovered==s) hovered=null;
        s.enabled=value;
        if (s.hit.gameObject.activeSelf!=value) s.hit.gameObject.SetActive(value);
        if (!value && s.tag.gameObject.activeSelf) s.tag.gameObject.SetActive(false);
    }

    internal void Sync(ParkProgress p, bool book, bool ledger, bool people, bool routes, bool mail)
    {
        bool extra=AshenDeskRules.SecondCandle(p), supplies=p.supplyNetworkLevel>0;
        bool silas=AshenDeskRules.HasBow(p), iva=AshenDeskRules.HasNotes(p), restored=AshenDeskRules.Banner(p);
        night.color=new Color(.025f,.02f,.08f,restored ? .06f : supplies ? .15f : .27f);
        banner.gameObject.SetActive(restored);
        bow.gameObject.SetActive(silas);
        notes.gameObject.SetActive(iva);
        candle2.gameObject.SetActive(extra);
        progress=p;
        extraCandle=extra;
        readerPresent=reader.Ready && MourneveilLittleThings.AtDesk(p);
        if (moments.Talking && !moments.CanPlay(moments.Current,p)) EndMoment();
        Enable(ActionId.Reader,readerPresent);
        DrawMoment(Time.unscaledTime);
        letter.gameObject.SetActive(mail);
        map.gameObject.SetActive(routes);
        crate.gameObject.SetActive(supplies);
        portrait.gameObject.SetActive(people);
        Enable(ActionId.Book,book);
        Enable(ActionId.Portrait,people);
        Enable(ActionId.Map,routes);
        Enable(ActionId.Letter,mail);
        Enable(ActionId.Ledger,ledger);
        Enable(ActionId.Candles,RowenBond.Available(p));
        spots[ActionId.Candles].label.text=readerPresent && p.rowenBeat==RowenBeat.Remembered
            ? "Memories   /   Right click to blow out" : RowenBond.ButtonText(p);
        Enable(ActionId.Flask,true);
        Enable(ActionId.Crate,supplies);
        Enable(ActionId.Door,true);
        Enable(ActionId.Bow,silas);
        Enable(ActionId.Notes,iva);
    }

    private static bool TabHeld()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null) return Keyboard.current.tabKey.isPressed;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKey(KeyCode.Tab);
#else
        return false;
#endif
    }

    internal void Tick(bool input, bool drawer, bool suggestGather, bool suggestLedger)
    {
        if (!Visible) return;
        allowed=input;
        float t=Time.unscaledTime;
        for (int i=0; i<motes.Length; ++i)
        {
            float x=596f+(i*137)%535+14*Mathf.Sin(t*.24f+i);
            float y=142f+(x-596f)*.35f+(i*103)%92+19*Mathf.Sin(t*.32f+2.42f*i);
            motes[i].anchoredPosition=new Vector2(x,-y);
        }
        if ((!input || drawer) && moments.Talking) EndMoment();
        moments.Advance(t);
        DrawMoment(t);
        Flicker(glow,flame,t);
        if (flame2.gameObject.activeSelf) Flicker(glow2,flame2,t+4.1f);
        flask.anchoredPosition=new Vector2(1128,-688+Mathf.Max(0,pulseUntil-t)*63);
        bool tab=TabHeld();
        if (namesLastFrame && !tab) showUntil=0;
        namesLastFrame=tab;
        bool reveal=input && (pinned || tab || (!drawer && t<showUntil));
        string caption=pinned?"HIDE NAMES   [TAB]":"SHOW NAMES   [TAB]";
        if (legend.text!=caption) legend.text=caption;
        storyNote.alpha=Mathf.MoveTowards(storyNote.alpha,input && !drawer && moments.Talking ? 1f:0f,
            Time.unscaledDeltaTime*7);
        foreach (var pair in spots)
        {
            Spot s=pair.Value;
            bool focus=input && s==hovered;
            bool guided=!drawer && ((suggestGather && pair.Key==ActionId.Flask) ||
                (suggestLedger && pair.Key==ActionId.Ledger));
            bool show=s.enabled && input && (focus || reveal || guided);
            if (s.tag.gameObject.activeSelf!=show) s.tag.gameObject.SetActive(show);
            if (show) s.edge.color=focus?Color.white:wheat;
            if (s.hit.gameObject.activeSelf)
                s.hit.image.color=focus?new Color(1f,.77f,.41f,.045f):Color.clear;
        }
    }

    private static void Flicker(RawImage halo, RawImage wick, float t)
    {
        float a=.5f+.31f*Mathf.Sin(5.2f*t)+.18f*Mathf.Sin(12.7f*t);
        halo.color=new Color(1,1,1,.69f+a*.31f);
        wick.rectTransform.localScale=new Vector3(1,.96f+.09f*a,1);
    }
}
