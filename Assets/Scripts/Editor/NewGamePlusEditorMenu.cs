using UnityEditor;

// Testing helper: Tools > New Game+ > Force On. While checked, every run
// counts as New Game+ (bosses with more health and their frenzy), so a boss
// scene opened straight from the Editor can be tested that way.
public static class NewGamePlusEditorMenu
{
    private const string MenuPath = "Tools/New Game+/Force On";

    [MenuItem(MenuPath)]
    private static void Toggle()
    {
        bool on = !EditorPrefs.GetBool(NewGamePlus.ForceEditorPrefKey, false);
        EditorPrefs.SetBool(NewGamePlus.ForceEditorPrefKey, on);
        Menu.SetChecked(MenuPath, on);
    }

    [MenuItem(MenuPath, true)]
    private static bool ToggleValidate()
    {
        Menu.SetChecked(MenuPath, EditorPrefs.GetBool(NewGamePlus.ForceEditorPrefKey, false));
        return true;
    }
}
