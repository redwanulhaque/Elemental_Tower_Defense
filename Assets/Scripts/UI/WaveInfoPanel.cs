using System;
using UnityEngine;
using UnityEngine.UI;

// Read-only HUD box: one row per balloon type in the upcoming (or current) wave, with its icon and count.
// Runs in the editor too, so the box shows the real enemy icons (not the placeholder balloon) before pressing Play.
[ExecuteAlways]
public class WaveInfoPanel : MonoBehaviour
{
    [Serializable]
    public class Row
    {
        public GameObject root;
        public Image balloonIcon;
        public Text countText;
    }

    [SerializeField] private WaveSpawner spawner;
    [SerializeField] private Text titleText;
    [SerializeField] private Row[] rows;

    [Header("Box auto-height (fits the number of balloon types shown)")]
    [SerializeField] private RectTransform box;
    [SerializeField] private float titleHeight = 50f;
    [SerializeField] private float rowStep = 56f;
    [SerializeField] private float bottomPadding = 12f;

    private bool HasReferences => spawner != null && titleText != null && rows != null && rows.Length > 0;

    private void Awake()
    {
        // In the editor just wait for the references to be filled in; never switch the component off there.
        if (Application.isPlaying && !HasReferences)
        {
            Debug.LogError("WaveInfoPanel is missing one of its references.", this);
            enabled = false;
        }
    }

    private void Update()
    {
        if (!Application.isPlaying && !HasReferences)
            return;

        if (Application.isPlaying && spawner.IsGameOver)
        {
            titleText.text = "GAME OVER";
            foreach (var r in rows)
                if (r != null && r.root != null)
                    r.root.SetActive(false);
            FitBox(0);
            return;
        }

        int index = spawner.RoundsCompleted;
        var wave = spawner.GetWave(index);
        // Flag the first wave of each new difficulty tier.
        bool harder = index > 0 && spawner.TierOf(index) != spawner.TierOf(index - 1);
        titleText.text = (spawner.RoundInProgress ? "WAVE " : "NEXT WAVE ") + (index + 1) + (harder ? " - HARDER!" : "");

        for (int i = 0; i < rows.Length; i++)
        {
            if (rows[i] == null || rows[i].root == null || rows[i].balloonIcon == null || rows[i].countText == null)
                continue;
            bool used = i < wave.groups.Length;
            rows[i].root.SetActive(used);
            if (!used) continue;

            var group = wave.groups[i];
            var type = spawner.GetBalloonType(group.typeIndex);
            if (type.icon != null)
            {
                // The icon already has the enemy's colours baked in, so show it untinted.
                rows[i].balloonIcon.sprite = type.icon;
                rows[i].balloonIcon.color = Color.white;
            }
            else if (type.material != null)
            {
                rows[i].balloonIcon.color = type.material.GetColor("_BaseColor");
            }
            rows[i].countText.text = "x" + group.count;
        }

        FitBox(Mathf.Min(wave.groups.Length, rows.Length));
    }

    private void FitBox(int visibleRows)
    {
        if (box == null)
            return;
        float h = titleHeight + visibleRows * rowStep + bottomPadding;
        if (!Mathf.Approximately(box.sizeDelta.y, h))
            box.sizeDelta = new Vector2(box.sizeDelta.x, h);
    }
}
