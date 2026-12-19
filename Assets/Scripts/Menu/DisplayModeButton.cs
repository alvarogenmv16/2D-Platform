using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Goes on a menu Button (the pause menu adds it from code; it also works
// on a Button placed in a scene):
// clicking it switches fullscreen <-> windowed (DisplaySettings), and its
// label always shows the current mode - also after Alt+Enter.
// No OnClick wiring needed in the Inspector.
[RequireComponent(typeof(Button))]
public class DisplayModeButton : MonoBehaviour
{
    [SerializeField] private TMP_Text label; // empty = the first TMP text among the children

    private string shown;

    private void Awake()
    {
        if (label == null) label = GetComponentInChildren<TMP_Text>(true);
        GetComponent<Button>().onClick.AddListener(DisplaySettings.Toggle);
    }

    private void OnEnable() => Refresh();

    // Cheap, and catches every way the mode can change (this button or
    // Alt+Enter).
    private void Update() => Refresh();

    private void Refresh()
    {
        if (label == null) return;

        string text = DisplaySettings.Label;
        if (text == shown) return;

        shown = text;
        label.text = text;
    }
}
