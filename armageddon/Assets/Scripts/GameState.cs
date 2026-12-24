using UnityEngine;

public static class GameState
{
    public static int stage = 1;
    public static int bestStage = 1;
    public static int score = 0;
    public static int bestScore = 0;
    public static float health = 100f;
    public static float maxHealth = 100f;
    public static int kills = 0;

    public static void Load()
    {
        bestStage = PlayerPrefs.GetInt("best_stage", 1);
        bestScore = PlayerPrefs.GetInt("best_score", 0);
    }

    public static void Save()
    {
        if (stage > bestStage) bestStage = stage;
        if (score > bestScore) bestScore = score;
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
