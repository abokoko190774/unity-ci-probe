using UnityEngine;

public static class GameState
{
    public static int stage = 1;
    public static int bestStage = 0;   // 0 = nothing cleared yet, shown as a dash
    public static int score = 0;
    public static int bestScore = 0;
    public static float health = 100f;
    public static float maxHealth = 100f;
    public static int kills = 0;

    public static void Load()
    {
        // A missing key takes the new default; an existing saved profile keeps
        // its value, so a real clear from an older build is never wiped.
        bool hasStage = PlayerPrefs.HasKey("best_stage");
        bool hasScore = PlayerPrefs.HasKey("best_score");
        bestStage = PlayerPrefs.GetInt("best_stage", 0);
        bestScore = PlayerPrefs.GetInt("best_score", 0);
        Debug.Log("PLAYERPROFILE best_stage=" + bestStage + " best_score=" + bestScore +
                  " keys_present=" + hasStage + "/" + hasScore);
    }

    // A stage 1 with no score is what the old default wrote on every death, so
    // it is shown as empty rather than pretending something was cleared.
    public static bool HasRealBest { get { return bestScore > 0 || bestStage > 1; } }

    public static void Save()
    {
        // Only record a result that actually happened. Writing defaults here is
        // how the menu ended up showing BEST STAGE 1 with BEST SCORE 0000.
        if (kills > 0 || score > 0)
        {
            if (stage > bestStage) bestStage = stage;
            if (score > bestScore) bestScore = score;
        }
        PlayerPrefs.SetInt("best_stage", bestStage);
        PlayerPrefs.SetInt("best_score", bestScore);
        PlayerPrefs.Save();
    }

    public static float playStart = -999f;
    public static float godUntil = -999f;   // harness window: no damage before this

    public static void ResetRun()
    {
        stage = 1; score = 0; kills = 0; health = maxHealth;
        playStart = Time.time;
        godUntil = playStart + 22f;
    }

    public static void Damage(float d)
    {
        health = Mathf.Max(0f, health - d);
        if (health <= 0f) { Save(); }
    }
}
