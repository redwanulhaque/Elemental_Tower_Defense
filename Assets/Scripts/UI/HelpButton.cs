using UnityEngine;
using UnityEngine.UI;

// The "?" button in the HUD (next to the compass). Opens the How to Play menu.
// Added to the scene by HelpButtonInstaller (Editor); no click events need to be wired up by hand.
[RequireComponent(typeof(Button))]
public class HelpButton : MonoBehaviour
{
    private void Awake()
    {
        GetComponent<Button>().onClick.AddListener(OnClick);
    }

    private void OnClick()
    {
        var menu = FindAnyObjectByType<HowToPlayMenu>();
        if (menu == null)
            return;
        Sfx.Play("ui_click", 0.5f);
        menu.Open();
    }
}
