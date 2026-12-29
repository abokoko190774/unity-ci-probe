using UnityEngine;

// Everything the game has to remember between launches: his records, a
// tournament he is in the middle of, and the three settings.
//
// PlayerPrefs writes to disk on Save(), so a force-stop, a dead battery or the
// phone killing the app in the background all come back to the same state. That
// is the case that actually happens on a phone, and it is the one a tournament
// stands or falls on.
public static class Progress
{
    public const int Rounds = 4;               // round one, quarter, semi, final
    public const int QuickMatchSeconds = 90;
    public const int RoundSeconds = 60;
    public const int Penalties = 5;

    const string KBestRound = "p.bestRound";
    const string KBestShootout = "p.bestShootout";
    const string KRound = "p.tourRound";       // 0 = no run in progress
    const string KQuality = "p.quality";       // 0 low, 1 high
    const string KHanded = "p.handed";         // 0 right thumb, 1 left
    const string KSens = "p.sensitivity";

    public static int BestRound { get; private set; }
    public static int BestShootout { get; private set; }
    public static int Round { get; private set; }     // 0 means no tournament
    public static int Quality { get; private set; }
    public static int Handed { get; private set; }
    public static float Sensitivity { get; private set; }

    public static bool TournamentInProgress { get { return Round >= 1 && Round <= Rounds; } }

    // Test hook, the same shape as the intent extras in GameBootstrap: the ladder draws a
    // different screen once a round is behind you and that screen had never been
    // photographed. Only the round2 extra reaches this, and without it nothing changes.
    public static void ForceRoundForTest(int r) { Round = Mathf.Clamp(r, 0, Rounds); }

    public static void Load()
    {
        BestRound = PlayerPrefs.GetInt(KBestRound, 0);
        BestShootout = PlayerPrefs.GetInt(KBestShootout, 0);
        Round = PlayerPrefs.GetInt(KRound, 0);
        Quality = PlayerPrefs.GetInt(KQuality, 1);
        Handed = PlayerPrefs.GetInt(KHanded, 0);
        Sensitivity = PlayerPrefs.GetFloat(KSens, 1f);
        if (Round < 0 || Round > Rounds) Round = 0;
        Debug.Log("PROGRESS_LOADED bestRound=" + BestRound + " bestShootout=" + BestShootout +
                  " round=" + Round + " quality=" + Quality + " handed=" + Handed +
                  " sens=" + Sensitivity.ToString("F2"));
    }

    public static void Save()
    {
        PlayerPrefs.SetInt(KBestRound, BestRound);
        PlayerPrefs.SetInt(KBestShootout, BestShootout);
        PlayerPrefs.SetInt(KRound, Round);
        PlayerPrefs.SetInt(KQuality, Quality);
        PlayerPrefs.SetInt(KHanded, Handed);
        PlayerPrefs.SetFloat(KSens, Sensitivity);
        PlayerPrefs.Save();
        Debug.Log("PROGRESS_SAVED bestRound=" + BestRound + " bestShootout=" + BestShootout + " round=" + Round);
    }

    // A tournament starts at round one and is written immediately, so quitting
    // on the first whistle still leaves a run to come back to.
    public static void StartTournament()
    {
        Round = 1;
        Save();
        Debug.Log("TOURNAMENT_STARTED round=1");
    }

    // Win and the next round is saved; lose and the run ends here, but the best
    // round reached stays on the menu.
    public static void FinishRound(bool won)
    {
        if (Round >= 1 && Round > BestRound) BestRound = Round;
        if (won && Round < Rounds)
        {
            Round++;
            Save();
            Debug.Log("TOURNAMENT_ADVANCED round=" + Round);
            return;
        }
        int ended = Round;
        Round = 0;
        Save();
        Debug.Log("TOURNAMENT_ENDED won=" + won + " round=" + ended + " best=" + BestRound);
    }

    public static void ClearTournament()
    {
        Round = 0;
        Save();
        Debug.Log("TOURNAMENT_CLEARED");
    }

    // Difficulty climbs with the round and stops climbing, so the final is hard
    // rather than impossible. 1.0 at round one, 1.45 at the final.
    public static float RoundSpeed
    {
        get
        {
            int r = Mathf.Clamp(Round <= 0 ? 1 : Round, 1, Rounds);
            return 1f + (r - 1) * 0.15f;
        }
    }

    // The ramp is a value; this is the word he reads on the screen. A final that
    // is harder but looks identical is just a match he thinks he played badly.
    public static string PaceWord(int round)
    {
        switch (Mathf.Clamp(round <= 0 ? 1 : round, 1, Rounds))
        {
            case 1: return "عادي";
            case 2: return "سريع";
            case 3: return "أسرع";
            default: return "الأسرع";
        }
    }

    public static string RoundName(int round)
    {
        switch (round)
        {
            case 1: return "الدور الأول";
            case 2: return "ربع النهائي";
            case 3: return "نصف النهائي";
            case 4: return "النهائي";
            default: return "ماتش";
        }
    }

    public static void RecordShootout(int score)
    {
        if (score > BestShootout)
        {
            BestShootout = score;
            Save();
            Debug.Log("SHOOTOUT_BEST score=" + score);
        }
        else Debug.Log("SHOOTOUT_DONE score=" + score + " best=" + BestShootout);
    }

    public static void SetQuality(int q)
    {
        Quality = Mathf.Clamp(q, 0, 1);
        Save();
        Debug.Log("SETTING quality=" + Quality);
    }

    public static void SetHanded(int h)
    {
        Handed = Mathf.Clamp(h, 0, 1);
        Save();
        Debug.Log("SETTING handed=" + Handed);
    }

    public static void SetSensitivity(float s)
    {
        Sensitivity = Mathf.Clamp(s, 0.5f, 2f);
        Save();
        Debug.Log("SETTING sensitivity=" + Sensitivity.ToString("F2"));
    }
}
