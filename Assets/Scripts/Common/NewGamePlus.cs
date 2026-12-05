// New Game+ (main menu > New Game > New Game+, unlocked by finishing the
// story): the same game with harder bosses.
//   - Every boss has HealthMultiplier times its health (each boss's AI
//     calls ApplyHealth in its Awake, before EnemyHealth fills up).
//   - Each boss gets a "frenzy" partway through its fight: faster, harder
//     hitting. The values live on each AI, under "New Game+ frenzy".
// Outside New Game+ none of this does anything.
public static class NewGamePlus
{
    public const float HealthMultiplier = 1.5f;

    public static bool IsActive => SaveSystem.CurrentRun == SaveSystem.RunKind.NewGamePlus
#if UNITY_EDITOR
        || ForcedInEditor
#endif
        ;

#if UNITY_EDITOR
    // Tools > New Game+ > Force On: lets a boss scene opened straight from
    // the Editor be tested as New Game+.
    public const string ForceEditorPrefKey = "SoulKnight.ForceNewGamePlus";
    public static bool ForcedInEditor => UnityEditor.EditorPrefs.GetBool(ForceEditorPrefKey, false);
#endif

    public static void ApplyHealth(EnemyHealth health)
    {
        if (IsActive && health != null) health.MultiplyMaxHealth(HealthMultiplier);
    }
}
