using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Hover a tower card in the shop to see a small stats box beside it: what the elemental does, its damage,
// attack speed, range and so on. The numbers come from the tower prefab (see ITowerStats), so they always match
// how the tower really behaves.
//
// Builds its UI from code and adds itself to any scene with a TowerShopPanel, so nothing has to be set up in the scene.
public class TowerShopTooltip : MonoBehaviour
{
    private const float Width = 330f;
    private const float Padding = 16f;
    private const float RowHeight = 28f;
    private const float LabelWidth = 118f;
    private const float GapFromCard = 14f;

    private static readonly Color Panel = new Color(0.047f, 0.07f, 0.11f, 0.96f);
    private static readonly Color PanelEdge = new Color(0.34f, 0.43f, 0.59f);
    private static readonly Color Gold = new Color(1f, 0.82f, 0.31f);
    private static readonly Color Muted = new Color(0.66f, 0.73f, 0.85f);
    private static readonly Color Body = new Color(0.92f, 0.94f, 0.98f);

    private TowerShopPanel shop;
    private readonly Dictionary<TowerCardHover, TowerShopPanel.TowerCard> cardsByHover = new Dictionary<TowerCardHover, TowerShopPanel.TowerCard>();
    private TowerCardHover hovered;

    private RectTransform canvasRect;
    private RectTransform box;
    private RectTransform content;
    private Text title;
    private Text price;
    private Text role;
    private readonly List<Text> labels = new List<Text>();
    private readonly List<Text> values = new List<Text>();

    private static Sprite roundedSprite;
    private static Font font;

    // ------------------------------------------------------------------ bootstrap

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        Create();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Create();

    private static void Create()
    {
        if (FindAnyObjectByType<TowerShopPanel>() == null || FindAnyObjectByType<TowerShopTooltip>() != null)
            return;
        new GameObject("Tower Shop Tooltip").AddComponent<TowerShopTooltip>();
    }

    // ------------------------------------------------------------------ lifecycle

    private void Awake()
    {
        shop = FindAnyObjectByType<TowerShopPanel>();
        BuildUi();
        box.gameObject.SetActive(false);

        if (shop == null || shop.Cards == null)
            return;
        foreach (var card in shop.Cards)
        {
            if (card == null || card.button == null)
                continue;
            var hover = card.button.gameObject.GetComponent<TowerCardHover>();
            if (hover == null)
                hover = card.button.gameObject.AddComponent<TowerCardHover>();
            hover.Entered += OnEnter;
            hover.Exited += OnExit;
            cardsByHover[hover] = card;
        }
    }

    private void OnDestroy()
    {
        foreach (var hover in cardsByHover.Keys)
        {
            if (hover == null)
                continue;
            hover.Entered -= OnEnter;
            hover.Exited -= OnExit;
        }
    }

    private void Update()
    {
        // Menus on top of the shop hide the tooltip.
        if (hovered != null && (HowToPlayMenu.IsOpen || GameOverScreen.IsShown))
            Hide();
    }

    private void OnEnter(TowerCardHover hover)
    {
        if (HowToPlayMenu.IsOpen || GameOverScreen.IsShown)
            return;
        if (!cardsByHover.TryGetValue(hover, out var card))
            return;
        hovered = hover;
        Fill(card);
        PlaceBeside((RectTransform)hover.transform);
        box.gameObject.SetActive(true);
    }

    private void OnExit(TowerCardHover hover)
    {
        if (hover == hovered)
            Hide();
    }

    private void Hide()
    {
        hovered = null;
        if (box != null)
            box.gameObject.SetActive(false);
    }

    // ------------------------------------------------------------------ content

    private void Fill(TowerShopPanel.TowerCard card)
    {
        title.text = card.displayName.ToUpperInvariant();
        price.text = "$" + card.price;

        var stats = card.towerPrefab != null ? card.towerPrefab.GetComponent<ITowerStats>() : null;
        role.text = stats != null ? stats.Role : "Coming soon.";

        float y = -Padding - 40f;
        role.rectTransform.anchoredPosition = new Vector2(Padding, y);
        y -= Mathf.Max(RowHeight, role.preferredHeight) + 8f;

        int row = 0;
        if (stats != null)
        {
            foreach (var (label, value) in stats.Stats)
            {
                EnsureRow(row);
                labels[row].text = label;
                values[row].text = value;
                labels[row].rectTransform.anchoredPosition = new Vector2(Padding, y);
                values[row].rectTransform.anchoredPosition = new Vector2(Padding + LabelWidth, y);
                float h = Mathf.Max(RowHeight, values[row].preferredHeight + 4f);
                y -= h;
                row++;
            }
        }
        for (int i = 0; i < labels.Count; i++)
        {
            labels[i].gameObject.SetActive(i < row);
            values[i].gameObject.SetActive(i < row);
        }

        box.sizeDelta = new Vector2(Width + 4f, -y + Padding + 4f);
        content.sizeDelta = box.sizeDelta - new Vector2(4f, 4f);
    }

    // To the left of the card (the shop sits on the right edge), vertically centred on it and kept on screen.
    private void PlaceBeside(RectTransform card)
    {
        var corners = new Vector3[4];
        card.GetWorldCorners(corners); // overlay canvas: world = screen pixels
        Vector2 leftMid = (corners[0] + corners[1]) * 0.5f;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, leftMid, null, out var local);

        var half = canvasRect.rect.size * 0.5f;
        float h = box.sizeDelta.y;
        local.x -= GapFromCard;
        local.y = Mathf.Clamp(local.y, -half.y + h * 0.5f + 8f, half.y - h * 0.5f - 8f);
        box.anchoredPosition = local;
    }

    // ------------------------------------------------------------------ UI

    private void BuildUi()
    {
        if (font == null)
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (roundedSprite == null)
            roundedSprite = MakeRoundedSprite(32, 10);

        var root = new GameObject("Tower Tooltip Canvas", typeof(RectTransform));
        root.transform.SetParent(transform, false);
        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 420; // above the HUD, below the How to Play and Game Over screens
        var scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasRect = (RectTransform)root.transform;
        // No GraphicRaycaster: the tooltip never blocks the mouse (so it can't steal the hover from the card).

        var frame = NewImage(root.transform, "Tooltip", PanelEdge);
        box = frame.rectTransform;
        box.anchorMin = box.anchorMax = new Vector2(0.5f, 0.5f);
        box.pivot = new Vector2(1f, 0.5f); // right edge sits next to the card

        var inner = NewImage(box, "Body", Panel);
        content = inner.rectTransform;
        content.anchorMin = content.anchorMax = new Vector2(0.5f, 0.5f);
        content.pivot = new Vector2(0.5f, 0.5f);
        content.anchoredPosition = Vector2.zero;

        title = NewText(content, "Title", 28, Gold, Width - Padding * 2f);
        title.fontStyle = FontStyle.Bold;
        title.rectTransform.anchoredPosition = new Vector2(Padding, -Padding);

        price = NewText(content, "Price", 24, Gold, 120f);
        price.alignment = TextAnchor.UpperRight;
        price.rectTransform.pivot = new Vector2(1f, 1f);
        price.rectTransform.anchorMin = price.rectTransform.anchorMax = new Vector2(1f, 1f);
        price.rectTransform.anchoredPosition = new Vector2(-Padding, -Padding - 2f);

        role = NewText(content, "Role", 19, Muted, Width - Padding * 2f);
        role.fontStyle = FontStyle.Italic;
    }

    private void EnsureRow(int index)
    {
        while (labels.Count <= index)
        {
            var label = NewText(content, "Label", 20, Muted, LabelWidth - 6f);
            var value = NewText(content, "Value", 20, Body, Width - Padding * 2f - LabelWidth);
            value.fontStyle = FontStyle.Bold;
            labels.Add(label);
            values.Add(value);
        }
    }

    private static Image NewImage(Transform parent, string name, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var image = go.AddComponent<Image>();
        image.color = color;
        image.sprite = roundedSprite;
        image.type = Image.Type.Sliced;
        image.raycastTarget = false;
        return image;
    }

    // Wrapped, top-left anchored text inside the tooltip body.
    private static Text NewText(RectTransform parent, string name, int size, Color color, float width)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<Text>();
        t.font = font;
        t.fontSize = size;
        t.color = color;
        t.alignment = TextAnchor.UpperLeft;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        var rt = t.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.sizeDelta = new Vector2(width, size + 8f);
        return t;
    }

    // A white rounded square with a 9-slice border, drawn here so the tooltip needs no art assets.
    private static Sprite MakeRoundedSprite(int size, int radius)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave,
        };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                var nearest = new Vector2(Mathf.Clamp(p.x, radius, size - radius), Mathf.Clamp(p.y, radius, size - radius));
                float distance = Vector2.Distance(p, nearest) - radius;
                byte alpha = (byte)(Mathf.Clamp01(0.5f - distance) * 255f);
                pixels[y * size + x] = new Color32(255, 255, 255, alpha);
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
            new Vector4(radius, radius, radius, radius));
    }
}
