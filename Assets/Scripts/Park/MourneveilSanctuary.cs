// Mourneveil v1.9.5 | Letters to the Ashen Hall
// This file contains plain C# rules. ParkGame owns the save and the UI owns input.
// Stable IDs are also bits in rowenPledgeMask. Zero is reserved for old saves.
using System.Collections.Generic;

public static class MourneveilSanctuary
{
    public sealed class Letter
    {
        public readonly int Key, Routes, Provisions;
        public readonly string Name, Text;
        public readonly ParkFollowerRole Role;

        internal Letter(int key, string name, int routes, int provisions,
            ParkFollowerRole role, string text)
        {
            Key = key;
            Name = name;
            Routes = routes;
            Provisions = provisions;
            Role = role;
            Text = text;
        }
    }

    public static readonly Letter Silas = new Letter(1, "Silas", 1, 60, ParkFollowerRole.Hunter,
        "I know the deer trails above the chapel. Give me a place by the fire and I'll keep your flasks full.");
    public static readonly Letter Iva = new Letter(2, "Iva", 2, 100, ParkFollowerRole.Spy,
        "Someone is asking about the lights below the chapel. Leave a lamp in the window. I'll find out who.");

    public static ParkFollower Resident(ParkProgress s, Letter letter)
    {
        if (s == null || s.followers == null || letter == null) return null;
        foreach (ParkFollower ally in s.followers)
            if (ally != null && ally.sanctuaryKey == letter.Key) return ally;
        return null;
    }

    public static int Cost(ParkProgress s, Letter letter)
    {
        int baseCost = (s.rowenPledgeMask & letter.Key) == 0 ? letter.Provisions : letter.Provisions / 2;
        return System.Math.Max(0, baseCost - ThresholdRules.Saving(s, letter));
    }

    // Only a genuinely undetected approach qualifies. No bonus for provoking
    // someone and then undoing the confrontation, or for using mind magic.
    public static Letter PossiblePledge(ParkProgress s)
    {
        if (s == null || s.currentHuman == null || !s.currentEncounterAmbush ||
            s.currentEncounterMesmerized || s.suspicion >= 99.9f) return null;
        if ((s.rowenPledgeMask & Silas.Key) == 0 && Resident(s, Silas) == null) return Silas;
        if ((s.rowenPledgeMask & Iva.Key) == 0 && Resident(s, Iva) == null) return Iva;
        return null;
    }

    // Called exactly once inside LetGo(), before CompleteEncounter clears the flags.
    internal static Letter RecordMercy(ParkProgress s)
    {
        Letter letter = PossiblePledge(s);
        if (letter != null) s.rowenPledgeMask |= letter.Key;
        return letter;
    }

    public static bool CanWelcome(ParkProgress s, Letter letter)
    {
        return s != null && (letter == Silas || letter == Iva) && s.currentHuman == null &&
            !ThresholdRules.Pending(s) && s.supplyNetworkLevel >= letter.Routes && Resident(s, letter) == null &&
            s.blood >= Cost(s, letter);
    }

    // No chance roll, sacrifice or level reset. Recheck the live state on click.
    internal static bool TryWelcome(ParkProgress s, Letter letter)
    {
        if (!CanWelcome(s, letter)) return false;
        int cost = Cost(s, letter);
        bool hunter = letter == Silas;
        if (s.followers == null) s.followers = new List<ParkFollower>();
        int nextId = System.Math.Max(1, s.nextFollowerId);
        foreach (ParkFollower other in s.followers)
        {
            if (other == null || other.id < nextId) continue;
            if (other.id == int.MaxValue) return false;
            nextId = other.id + 1;
        }
        if (nextId == int.MaxValue) return false;

        ParkFollower ally = new ParkFollower
        {
            id = nextId, sanctuaryKey = letter.Key, title = letter.Name, role = letter.Role,
            appearanceIndex = hunter ? 1 : 2,
            strength = hunter ? 70 : 35, intelligence = hunter ? 52 : 82,
            stealth = hunter ? 58 : 80, willpower = hunter ? 64 : 77,
            fear = hunter ? 31 : 42, bloodPerSecond = hunter ? 0.65f : 0.52f
        };
        s.followers.Add(ally);
        s.nextFollowerId = nextId + 1;
        s.blood -= cost;
        s.lastMessage = letter.Name + " joined the Ashen Hall by choice. Travel provisions used " +
            cost + " Blood. Open NIGHT ORDERS to send your new " + letter.Role + ".";
        return true;
    }
}

#if UNITY_EDITOR
// Deliberately separate from the live game. These checks never access the save path.
internal static class MourneveilSanctuaryChecks
{
    private static void Check(bool success, string scenario)
    {
        if (!success) throw new System.InvalidOperationException("Sanctuary check failed: " + scenario);
    }

    [UnityEditor.MenuItem("Tools/Mourneveil/Check sanctuary rules")]
    private static void Run()
    {
        var silas = MourneveilSanctuary.Silas;
        var iva = MourneveilSanctuary.Iva;
        var s = new ParkProgress { soulIntegrity = 0f, blood = 160f, humanity = 68f, suspicion = 24f };
        Check(!MourneveilSanctuary.TryWelcome(s, silas) && s.blood == 160f, "locked routes");
        s.supplyNetworkLevel = 1;
        Check(!MourneveilSanctuary.TryWelcome(s, iva), "Iva needs route two");
        Check(MourneveilSanctuary.TryWelcome(s, silas) && s.blood == 100f, "no Soul needed");
        Check(!MourneveilSanctuary.TryWelcome(s, silas) && s.blood == 100f, "repeat click");
        s.supplyNetworkLevel = 2;
        Check(MourneveilSanctuary.TryWelcome(s, iva) && s.blood == 0f, "exact funds");
        Check(s.followers.Count == 2 && s.followers[0].id != s.followers[1].id &&
            s.followers[0].role == ParkFollowerRole.Hunter && s.followers[1].role == ParkFollowerRole.Spy,
            "distinct permanent recruits");
        Check(s.humanity == 68f && s.soulIntegrity == 0f && s.suspicion == 24f &&
            s.encountersResolved == 0, "no hidden costs or false hunts");

        var t = new ParkProgress { supplyNetworkLevel = 3, blood = 100f, firstHuntTutorialCompleted = true };
        t.followers.Add(new ParkFollower { title = "Silas", id = 42, nightOrderExperience = 75 });
        t.currentHuman = new ParkHuman { title = "Test guest", bloodYield = 12 };
        Check(!MourneveilSanctuary.TryWelcome(t, silas), "human encounter blocks invitation");
        Check(MourneveilSanctuary.RecordMercy(t) == null, "ordinary approach");
        t.currentEncounterAmbush = true;
        t.currentEncounterMesmerized = true;
        Check(MourneveilSanctuary.RecordMercy(t) == null, "mind magic");
        t.currentEncounterMesmerized = false;
        Check(MourneveilSanctuary.RecordMercy(t) == silas && t.blood == 100f &&
            MourneveilSanctuary.Cost(t, silas) == 30, "first pledge");
        t.currentHuman = null;
        t.currentEncounterAmbush = false;
        t.blood = 29.99f;
        Check(!MourneveilSanctuary.TryWelcome(t, silas), "fractional shortfall");
        t.blood = 80f;
        Check(MourneveilSanctuary.TryWelcome(t, silas) && t.followers[1].id == 43,
            "existing names and stale next ID");
        t.currentHuman = new ParkHuman { title = "Another guest", bloodYield = 12 };
        t.currentEncounterAmbush = true;
        Check(MourneveilSanctuary.RecordMercy(t) == iva && MourneveilSanctuary.Cost(t, iva) == 50,
            "second pledge");
        Check(MourneveilSanctuary.PossiblePledge(t) == null, "no farming");
        t.currentHuman = null;
        t.currentEncounterAmbush = false;
        Check(MourneveilSanctuary.TryWelcome(t, iva) && t.blood == 0f, "two sponsored guests");
        var copy = UnityEngine.JsonUtility.FromJson<ParkProgress>(UnityEngine.JsonUtility.ToJson(t));
        Check(copy.firstHuntTutorialCompleted && copy.rowenPledgeMask == 3 &&
            copy.followers[0].nightOrderExperience == 75 &&
            MourneveilSanctuary.Resident(copy, silas).id == 43 &&
            MourneveilSanctuary.Resident(copy, iva).id == 44, "in-memory JSON round trip");
        UnityEngine.Debug.Log("[Mourneveil] Sanctuary checks passed. The player's save was untouched.");
    }
}
#endif
