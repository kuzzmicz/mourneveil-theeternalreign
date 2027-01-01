using UnityEngine;
using UnityEngine.UI;
using static MourneveilCastleHub;

// One instance per desk. These short-lived reactions never mutate ParkProgress.
internal sealed class MourneveilLittleThings
{
    internal enum Pose { Read, Blink, Page, Look, Aside, Glare, Smile, Back }
    internal enum Topic { None, Rowen, Chair, Watch, Candle, EmptyBow, EmptyMap }

    internal struct Line
    {
        internal readonly string speaker, words;
        internal readonly Pose face;
        internal Line(string speaker, string words, Pose face)
        {
            this.speaker = speaker;
            this.words = words;
            this.face = face;
        }
    }

    private static readonly Line[] Chair = {
        new Line("Lucien", "Red cloth on the string. In Rowen's handwriting,\n'Ask him about the chair.'", Pose.Read),
        new Line("Lucien", "Silas. Where's my chair?", Pose.Aside),
        new Line("Silas", "How much did Rowen tell you?", Pose.Smile),
        new Line("Lucien", "Just that you killed a boar.", Pose.Aside),
        new Line("Silas", "I was showing him how. I needed something\nroughly the size of a boar.", Pose.Blink),
        new Line("Lucien", "That was my grandfather's chair.", Pose.Glare),
        new Line("Silas", "Good oak. Took three tries.", Pose.Smile)
    };
    private static readonly Line[] Watch = {
        new Line("Lucien", "Iva's notes on the watchman.\n'Thursdays. Bad knee. Takes the long way home.'", Pose.Read),
        new Line("Lucien", "Why would a man with a bad knee take the long way?", Pose.Look),
        new Line("Iva", "He walks a girl home from the mill.", Pose.Aside),
        new Line("Lucien", "His daughter?", Pose.Look),
        new Line("Iva", "No. She was scared to walk alone.\nHe pretends he's going that way anyway.", Pose.Read),
        new Line("Lucien", "Leave Thursdays off the map.", Pose.Smile),
        new Line("Iva", "Already did.", Pose.Smile)
    };
    private static readonly Line[] Reader = {
        new Line("Rowen", "Yes, Lucien?", Pose.Look),
        new Line("Rowen", "I'm sitting right here.", Pose.Aside),
        new Line("Rowen", "I've read the same sentence four times.", Pose.Glare),
        new Line("Rowen", "Five.", Pose.Blink),
        new Line("Rowen", "...I preferred you asleep.", Pose.Back)
    };
    private static readonly Line[] Wick = {
        new Line("Rowen", "I was using that.", Pose.Look),
        new Line("Rowen", "You know I can see you doing it?", Pose.Aside),
        new Line("Rowen", "Right. You can buy the next box of matches.", Pose.Glare)
    };

    internal static bool AtDesk(ParkProgress p)
    {
        if (p == null || p.firstNight != FirstNightStep.Free || p.currentHuman != null ||
            AshenHallRules.NeedsWelcome(p) || ThresholdRules.Pending(p)) return false;
        // Don't put Rowen inside the hall in sight of a player still waiting to knock.
        if (p.rowenBeat == RowenBeat.Away) return false;
        return p.supplyNetworkLevel > 0 || RowenBond.Available(p);
    }

    internal static bool Home(ParkProgress p, MourneveilSanctuary.Letter invitation)
    {
        ParkFollower resident = MourneveilSanctuary.Resident(p,invitation);
        if (resident == null) return false;
        if (p.nightOrders != null)
            foreach (MourneveilNightOrder order in p.nightOrders)
                if (order != null && order.followerId == resident.id) return false;
        return true;
    }

    private Topic current;
    private int index;
    private int matches;
    private float nextInput, expires, turnAround, relight;
    private Line line;
    internal Line Caption { get { return line; } }
    internal bool Dark { get { return relight > 0; } }
    internal bool Talking { get { return current != Topic.None; } }
    internal string SpeakerLabel()
    {
        if (current != Topic.Watch && current != Topic.Chair) return line.speaker;
        int count = current == Topic.Chair ? Chair.Length : Watch.Length;
        return line.speaker + "     " + (index+1) + "/" + count +
            (index+1 < count ? "     Click again" : "");
    }
    internal Topic Current { get { return current; } }

    internal void Clear()
    {
        current = Topic.None;
        index = 0;
        nextInput = expires = turnAround = relight = 0;
        line = default(Line);
    }

    internal void ResetVisit()
    {
        Clear();
        matches = 0;
    }

    internal bool CanPlay(Topic topic, ParkProgress p)
    {
        if (p == null) return false;
        switch (topic)
        {
            case Topic.Rowen: return AtDesk(p);
            case Topic.Candle: return AtDesk(p) && p.rowenBeat == RowenBeat.Remembered;
            case Topic.Chair: return Home(p,MourneveilSanctuary.Silas);
            case Topic.Watch: return Home(p,MourneveilSanctuary.Iva);
            case Topic.EmptyBow: return AshenDeskRules.HasBow(p) && !Home(p,MourneveilSanctuary.Silas);
            case Topic.EmptyMap: return AshenDeskRules.HasNotes(p) && !Home(p,MourneveilSanctuary.Iva);
            default: return false;
        }
    }

    private static Line Greeting(ParkProgress p)
    {
        if (p.rowenBeat == RowenBeat.Agreed)
            return new Line("Rowen", "Try the signal when you come back. I'll listen for it.", Pose.Look);
        if (p.rowenBeat == RowenBeat.Remembered)
        {
            if (p.rowenApproach == RowenApproach.Stay)
                return new Line("Rowen", "I've saved you a seat. Mind the loose leg.", Pose.Look);
            if (p.rowenApproach == RowenApproach.Ask)
                return new Line("Rowen", "I'm halfway through the last chapter. Stay?", Pose.Look);
            if (p.rowenApproach == RowenApproach.Press)
                return new Line("Rowen", "We can just sit here for a bit, if you like.", Pose.Look);
        }
        return Reader[0];
    }

    // Times are supplied by the view, so editor checks need no Unity clock or waiting.
    internal bool Tap(Topic topic, ParkProgress p, float now)
    {
        Advance(now);
        if (!CanPlay(topic,p) || now < nextInput) return false;
        if (current == Topic.Rowen && turnAround > 0 && topic == Topic.Rowen)
        {
            line = new Line("Rowen", "I can still hear you.", Pose.Back);
            nextInput = now + .3f;
            return true;
        }
        if (topic == Topic.Candle && Dark) return false;
        index = current == topic ? index+1 : 0;
        current = topic;
        nextInput = now + .3f;
        expires = now + 10f;
        turnAround = relight = 0;
        switch (topic)
        {
            case Topic.Rowen:
                index %= Reader.Length;
                line = index == 0 ? Greeting(p) : Reader[index];
                if (line.face == Pose.Back) turnAround = now + 4f;
                break;
            case Topic.Chair:
                index %= Chair.Length;
                line = Chair[index];
                break;
            case Topic.Watch:
                index %= Watch.Length;
                line = Watch[index];
                break;
            case Topic.EmptyBow:
                line = new Line("Lucien", "Silas is out. The red strip is still tied to the string.", Pose.Read);
                break;
            case Topic.EmptyMap:
                line = new Line("Lucien", "Iva took the clean copy. This one's covered in crumbs.", Pose.Read);
                break;
            case Topic.Candle:
                line = Wick[matches];
                matches = (matches+1) % Wick.Length;
                relight = now + 2.8f;
                break;
        }
        return true;
    }

    internal void Advance(float now)
    {
        if (current == Topic.None) return;
        if (now >= expires) { Clear(); return; }
        if (turnAround > 0 && now >= turnAround)
        {
            turnAround = 0;
            line = new Line("Rowen", "...Move your chair closer. I'll read it out loud.", Pose.Smile);
            expires = now+5f;
        }
        if (relight > 0 && now >= relight)
        {
            relight = 0;
            line = new Line("Rowen", "There. Where was I?", Pose.Page);
            expires = now+2.6f;
        }
    }

    internal Pose Frame(float now)
    {
        if (Talking && line.face != Pose.Read)
        {
            if (line.face == Pose.Blink && expires-now < 9.5f) return Pose.Glare;
            if (line.face == Pose.Page && expires-now < 2.2f) return Pose.Read;
            return line.face;
        }
        if (now%11.2f < .46f) return Pose.Page;
        if (now%3.73f < .16f) return Pose.Blink;
        return Pose.Read;
    }
}

// One RawImage, eight small independently drawn frames. No per-frame texture loading.
internal sealed class MourneveilDeskReader
{
    private readonly RawImage actor;
    private readonly Texture2D[] frames = new Texture2D[8];
    private readonly RectTransform[] smoke = new RectTransform[4];
    private bool ready=true;
    internal bool Ready { get { return ready; } }

    internal MourneveilDeskReader(RectTransform table)
    {
        actor=RectAt(table,"Rowen by the window",756,328,376,400).gameObject.AddComponent<RawImage>();
        actor.raycastTarget=false;
        for (int i=0;i<frames.Length;i++)
        {
            string key="Mourneveil/LittleThings/"+((MourneveilLittleThings.Pose)i).ToString();
            frames[i]=Resources.Load<Texture2D>(key);
            if (frames[i]==null)
            {
                Debug.LogWarning("[Little Things] Missing "+key+". Keeping the desk usable.");
                ready=false;
            }
        }
        actor.gameObject.SetActive(false);
    }

    internal void BuildSmoke(RectTransform table)
    {
        for (int i=0;i<smoke.Length;i++)
        {
            smoke[i]=RectAt(table,"Wisp",990,724,4+i,4+i);
            FullImage(smoke[i],"Ash",new Color(.83f,.77f,.76f,.45f));
            smoke[i].gameObject.SetActive(false);
        }
    }

    internal void Draw(bool present, MourneveilLittleThings.Pose pose, bool dark, float now)
    {
        bool visible=present && ready;
        if (actor.gameObject.activeSelf!=visible) actor.gameObject.SetActive(visible);
        if (visible && actor.texture!=frames[(int)pose]) actor.texture=frames[(int)pose];
        for (int i=0;i<smoke.Length;i++)
        {
            if (smoke[i].gameObject.activeSelf!=dark) smoke[i].gameObject.SetActive(dark);
            if (!dark) continue;
            float t=(now*.87f+i*.25f)%1f;
            smoke[i].anchoredPosition=new Vector2(991-22*t+6*Mathf.Sin(10*t),-722+84*t);
        }
    }
}

#if UNITY_EDITOR
internal static class MourneveilMomentChecks
{
    private static void Check(bool ok,string detail)
    {
        if (!ok) throw new System.InvalidOperationException("[Little Things] "+detail);
    }

    [UnityEditor.MenuItem("Tools/Mourneveil/First Night/Check little things")]
    private static void Run()
    {
        var p=new ParkProgress { guidedHall=true,hallCacheOpened=true,firstHuntTutorialCompleted=true };
        var m=new MourneveilLittleThings();
        Check(!MourneveilLittleThings.AtDesk(p),"First candle");
        p.supplyNetworkLevel=1;
        p.thresholdStep=ThresholdStep.Knock;
        Check(!MourneveilLittleThings.AtDesk(p),"Door event");
        p.thresholdStep=ThresholdStep.Done;
        p.rowenBeat=RowenBeat.Away;
        Check(!MourneveilLittleThings.AtDesk(p),"Waiting for the signal");
        p.rowenBeat=RowenBeat.Remembered;
        p.rowenApproach=RowenApproach.Stay;
        p.followers.Add(new ParkFollower { id=9, sanctuaryKey=MourneveilSanctuary.Silas.Key });
        p.followers.Add(new ParkFollower { id=14, sanctuaryKey=MourneveilSanctuary.Iva.Key });
        string before=JsonUtility.ToJson(p);
        for (int i=0;i<5;i++)
        {
            Check(m.Tap(MourneveilLittleThings.Topic.Rowen,p,i),"Poke");
            Check(!m.Tap(MourneveilLittleThings.Topic.Rowen,p,i+.09f),"Double click");
        }
        Check(m.Frame(4.5f)==MourneveilLittleThings.Pose.Back,"Turn");
        m.Advance(8.1f);
        Check(m.Frame(8.1f)==MourneveilLittleThings.Pose.Smile,"Smile");
        Check(m.Tap(MourneveilLittleThings.Topic.Candle,p,9) && m.Dark,"Candle");
        m.Advance(12);
        Check(!m.Dark,"Relight");
        Check(m.Tap(MourneveilLittleThings.Topic.Chair,p,13),"Chair");
        Check(m.Tap(MourneveilLittleThings.Topic.Watch,p,14),"Watch");
        Check(JsonUtility.ToJson(p)==before,"Save mutated");
        p.nightOrders.Add(new MourneveilNightOrder { followerId=9 });
        Check(!m.Tap(MourneveilLittleThings.Topic.Chair,p,16),"Away on an order");
        Check(m.Tap(MourneveilLittleThings.Topic.EmptyBow,p,16),"Empty bow");
        m.ResetVisit();
        Check(!m.Dark && !m.Talking,"Reset");
        Debug.Log("[Mourneveil] Little Things checks passed.");
    }
}
#endif
