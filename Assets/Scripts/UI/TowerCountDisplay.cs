using UnityEngine;
using UnityEngine.UI;

// HUD text: how many elementals are on the map out of the maximum ("7/20").
// Turns red when the limit is reached (TowerPlacer then refuses to place more).
[ExecuteAlways]
public class TowerCountDisplay : MonoBehaviour
{
    [SerializeField] private TowerPlacer placer;
    [SerializeField] private Text countText;
    [Tooltip("{0} = elementals placed, {1} = the maximum.")]
    [SerializeField] private string format = "{0} / {1}";
    [SerializeField] private Color normalColor = Color.white;
    [SerializeField] private Color fullColor = new Color(1f, 0.38f, 0.32f);

    private int shownCount = -1;
    private int shownMax = -1;
    private string shownFormat;

    private void Update()
    {
        if (placer == null || countText == null)
            return;

        int count = Application.isPlaying ? placer.TowerCount : 0;
        int max = placer.MaxTowers;
        if (count == shownCount && max == shownMax && format == shownFormat && countText.text.Length > 0)
            return;

        shownCount = count;
        shownMax = max;
        shownFormat = format;
        countText.text = string.Format(format, count, max);
        countText.color = count >= max ? fullColor : normalColor;
    }
}
