// v1.9.6. Zero is intentional. Old saves have no guided checkpoint.
public enum FirstNightStep
{
    Free = 0, Walk = 1, Sneak = 2, Approach = 3, Listen = 4,
    Choose = 5, Spared = 6, Fed = 7
}

public static class MourneveilFirstNight
{
    public static bool FinishedChoice(FirstNightStep s)
    {
        return s == FirstNightStep.Spared || s == FirstNightStep.Fed;
    }

    public static FirstNightStep AfterMovement(FirstNightStep s, float distance, bool sneaking)
    {
        if (s == FirstNightStep.Walk && distance >= 65f) return FirstNightStep.Sneak;
        if (s == FirstNightStep.Sneak && sneaking && distance >= 35f) return FirstNightStep.Approach;
        return s;
    }

    public static bool CanReach(FirstNightStep s, float distance, float range, bool sneaking)
    {
        return s == FirstNightStep.Approach && sneaking && distance <= range;
    }

    // One source of truth for the preview and the actual award.
    public static int SmallYield(ParkHuman human, bool ambush)
    {
        return human.bloodYield + (ambush ? UnityEngine.Mathf.CeilToInt(human.bloodYield * 0.25f) : 0);
    }

    public static void Restore(ParkProgress p)
    {
        if (p.firstHuntTutorialCompleted || (int)p.firstNight < 0 ||
            (int)p.firstNight > (int)FirstNightStep.Fed)
            p.firstNight = FirstNightStep.Free;
        if (p.firstNight == FirstNightStep.Free) return;
        // A paid choice is terminal even if a stale target was serialized.
        if (FinishedChoice(p.firstNight))
        {
            p.currentHuman = null;
            return;
        }
        if (p.currentHuman != null && !string.IsNullOrEmpty(p.currentHuman.title)
            && p.currentHuman.bloodYield > 0 && p.currentHuman.appearanceIndex == 0)
        {
            if (p.firstNight != FirstNightStep.Choose) p.firstNight = FirstNightStep.Listen;
            p.currentEncounterAmbush = true;
            p.currentEncounterMesmerized = false;
        }
        else
        {
            p.currentHuman = null;
            if (p.firstNight == FirstNightStep.Listen || p.firstNight == FirstNightStep.Choose)
                p.firstNight = FirstNightStep.Approach;
        }
    }

#if UNITY_EDITOR
    // SessionState survives Stop / Play and script reloads, but never a Unity restart.
    // Preview saves are JSON in editor memory only. They never touch either disk save.
    private const string Flag = "Mourneveil.FirstNight.Preview";
    private const string Data = "Mourneveil.FirstNight.Json";
    private const string Menu = "Tools/Mourneveil/First Night/";
    public static bool Preview { get { return UnityEditor.SessionState.GetBool(Flag, false); } }
    public static string PreviewJson
    {
        get { return UnityEditor.SessionState.GetString(Data, ""); }
        set { UnityEditor.SessionState.SetString(Data, value); }
    }

    [UnityEditor.MenuItem(Menu + "New preview")]
    private static void NewPreview()
    {
        if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode) return;
        PreviewJson = "";
        UnityEditor.SessionState.SetBool(Flag, true);
        UnityEngine.Debug.Log("[First Night] Preview ON. Play Park. Stop and Play to resume. Use regular save to leave.");
    }

    [UnityEditor.MenuItem(Menu + "Preview first route")]
    private static void PreviewRoute()
    {
        if (!CanChangeMode()) return;
        var sample = new ParkProgress {
            firstHuntTutorialCompleted = true, firstHuntSpared = true, guidedHall = true,
            hallCandle = true, hallNotes = 3, hallCacheOpened = true, simpleHuntMenu = true,
            encountersResolved = 1, rowenPledgeMask = 1, blood = 30f
        };
        PreviewJson = UnityEngine.JsonUtility.ToJson(sample);
        UnityEditor.SessionState.SetBool(Flag, true);
        UnityEngine.Debug.Log("[The Knock] Temporary preview ready. Play Park and buy the first Supply Route.");
    }

    [UnityEditor.MenuItem(Menu + "Preview first route", true)]
    private static bool CanPreviewRoute() { return CanChangeMode(); }

    [UnityEditor.MenuItem(Menu + "Preview Rowen")]
    private static void PreviewRowen()
    {
        if (!CanChangeMode()) return;
        var sample = new ParkProgress {
            firstHuntTutorialCompleted = true, firstHuntSpared = true, guidedHall = true,
            hallCandle = true, hallNotes = 3, hallCacheOpened = true, simpleHuntMenu = true,
            encountersResolved = 1, rowenPledgeMask = 1, blood = 30f, supplyNetworkLevel = 1,
            thresholdStep = ThresholdStep.Done, thresholdChoice = ThresholdChoice.Listen
        };
        sample.lastMessage = ThresholdRules.Memory(sample);
        PreviewJson = UnityEngine.JsonUtility.ToJson(sample);
        UnityEditor.SessionState.SetBool(Flag, true);
        UnityEngine.Debug.Log("[Two Candles] Preview ON. Play Park and choose TALK TO ROWEN in the hall.");
    }

    [UnityEditor.MenuItem(Menu + "Preview Rowen", true)]
    private static bool CanPreviewRowen() { return CanChangeMode(); }

    [UnityEditor.MenuItem(Menu + "Preview desk - first candle")]
    private static void BareDesk() { PreviewDesk(false); }
    [UnityEditor.MenuItem(Menu + "Preview desk - full house")]
    private static void FullDesk() { PreviewDesk(true); }
    [UnityEditor.MenuItem(Menu + "Preview desk - first candle", true)]
    private static bool CanBareDesk() { return CanChangeMode(); }
    [UnityEditor.MenuItem(Menu + "Preview desk - full house", true)]
    private static bool CanFullDesk() { return CanChangeMode(); }

    private static ParkProgress DeskSample(bool full)
    {
        var p = new ParkProgress { firstHuntTutorialCompleted=true, firstHuntSpared=true,
            guidedHall=true, hallCandle=true, hallNotes=3, hallCacheOpened=true, simpleHuntMenu=true,
            encountersResolved=1, blood=18, lastMessage="Rowen left a flask on the desk." };
        if (full)
        {
            p.supplyNetworkLevel=3;
            p.blood=400;
            p.thresholdStep=ThresholdStep.Done;
            p.thresholdChoice=ThresholdChoice.Open;
            Require(MourneveilSanctuary.TryWelcome(p,MourneveilSanctuary.Silas));
            Require(MourneveilSanctuary.TryWelcome(p,MourneveilSanctuary.Iva));
            p.rowenBeat=RowenBeat.Remembered;
            p.rowenApproach=RowenApproach.Stay;
            p.rowenSignal=RowenSignal.Pair;
            p.rowenEnding=RowenEnding.Wait;
            p.lastMessage="Iva found a place for her notes. Silas has taken the chair.";
        }
        return p;
    }

    private static void PreviewDesk(bool full)
    {
        if (!CanChangeMode()) return;
        PreviewJson = UnityEngine.JsonUtility.ToJson(DeskSample(full));
        UnityEditor.SessionState.SetBool(Flag,true);
        UnityEngine.Debug.Log("[Ashen Hall] Temporary desk preview ready. Play Park.");
    }

    [UnityEditor.MenuItem(Menu + "Check desk rules")]
    private static void CheckDesk()
    {
        ParkProgress p=DeskSample(false);
        Require(!AshenDeskRules.SecondCandle(p) && !AshenDeskRules.Banner(p));
        p.followers.Add(new ParkFollower { title="Silas" });
        Require(!AshenDeskRules.HasBow(p) && !AshenDeskRules.HasNotes(p));
        p=UnityEngine.JsonUtility.FromJson<ParkProgress>(UnityEngine.JsonUtility.ToJson(DeskSample(true)));
        Require(AshenDeskRules.HasBow(p) && AshenDeskRules.HasNotes(p) && AshenDeskRules.Banner(p));
        Require(AshenDeskRules.SecondCandle(p) && RowenBond.Available(p));
        p.supplyNetworkLevel=2;
        Require(!AshenDeskRules.Banner(p));
        UnityEngine.Debug.Log("[Mourneveil] Ashen desk checks passed.");
    }

    [UnityEditor.MenuItem(Menu + "Use regular save")]
    private static void EndPreview()
    {
        if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode) return;
        UnityEditor.SessionState.SetBool(Flag, false);
        UnityEngine.Debug.Log("[First Night] Preview OFF. Next Play uses your normal Park save.");
    }

    [UnityEditor.MenuItem(Menu + "New preview", true)]
    private static bool CanStartPreview() { return CanChangeMode(); }
    [UnityEditor.MenuItem(Menu + "Use regular save", true)]
    private static bool CanChangeMode() { return !UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode; }

    [UnityEditor.MenuItem(Menu + "Check rules")]
    private static void CheckRules()
    {
        Require(AfterMovement(FirstNightStep.Walk, 100, true) == FirstNightStep.Sneak);
        Require(AfterMovement(FirstNightStep.Sneak, 50, false) == FirstNightStep.Sneak);
        Require(AfterMovement(FirstNightStep.Sneak, 35, true) == FirstNightStep.Approach);
        Require(!CanReach(FirstNightStep.Walk, 0, 100, true));
        Require(!CanReach(FirstNightStep.Approach, 101, 100, true));
        Require(!CanReach(FirstNightStep.Approach, 80, 100, false));
        Require(CanReach(FirstNightStep.Approach, 100, 100, true));
        ParkProgress old = UnityEngine.JsonUtility.FromJson<ParkProgress>("{\"version\":1,\"blood\":42}");
        Restore(old);
        Require(old.firstNight == FirstNightStep.Free && old.blood == 42);
        ParkProgress p = new ParkProgress { firstNight = FirstNightStep.Choose };
        Restore(p);
        Require(p.firstNight == FirstNightStep.Approach);
        p.currentHuman = new ParkHuman { title = "A tired student", bloodYield = 13 };
        p.firstNight = FirstNightStep.Choose;
        p = UnityEngine.JsonUtility.FromJson<ParkProgress>(UnityEngine.JsonUtility.ToJson(p));
        Restore(p);
        Require(p.firstNight == FirstNightStep.Choose && p.currentEncounterAmbush && SmallYield(p.currentHuman, true) == 17);
        Require(MourneveilSanctuary.RecordMercy(p) == MourneveilSanctuary.Silas);
        p.firstNight = FirstNightStep.Spared;
        Restore(p);
        Require(p.currentHuman == null && MourneveilSanctuary.RecordMercy(p) == null && p.rowenPledgeMask == 1);
        Require(FinishedChoice(FirstNightStep.Fed) && !FinishedChoice(FirstNightStep.Choose));
        UnityEngine.Debug.Log("[Mourneveil] First Night checks passed.");
    }
    private static void Require(bool ok)
    {
        if (!ok) throw new System.InvalidOperationException("First Night check failed. See the stack trace.");
    }
#endif
}
