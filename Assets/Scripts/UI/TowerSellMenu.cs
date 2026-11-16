using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Click a placed elemental to select it: its range ring appears and a small popup above it offers
// "SELL $X" (half what it cost). Click the button, or press S / Delete, to sell it.
// Right click, Esc or clicking empty ground closes the popup.
//
// Builds its UI from code and adds itself to any scene with a TowerPlacer, so nothing has to be set up in the scene.
// Runs before TowerPlacer so the click that places a tower doesn't also select it.
[DefaultExecutionOrder(-10)]
public class TowerSellMenu : MonoBehaviour
{
    private const float PickRadiusFraction = 0.05f;  // of screen height
    private const float PickHeight = 0.8f;           // world units above the tower's feet that count as its centre
    private const float PopupHeight = 2.2f;          // world units above the tower's feet where the popup sits
    private const int RingSegments = 64;

    private static readonly Color Panel = new Color(0.047f, 0.07f, 0.11f, 0.94f);
    private static readonly Color PanelEdge = new Color(0.34f, 0.43f, 0.59f);
    private static readonly Color SellColor = new Color(0.86f, 0.33f, 0.27f);
    private static readonly Color Gold = new Color(1f, 0.82f, 0.31f);
    private static readonly Color RingColor = new Color(1f, 1f, 1f, 0.75f);

    private TowerPlacer placer;
    private Camera cam;
    private PlacedTower selected;

    private RectTransform canvasRect;
    private RectTransform popup;
    private Text nameText;
    private Text sellText;
    private LineRenderer ring;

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
        if (FindAnyObjectByType<TowerPlacer>() == null || FindAnyObjectByType<TowerSellMenu>() != null)
            return;
        new GameObject("Tower Sell Menu").AddComponent<TowerSellMenu>();
    }

    // ------------------------------------------------------------------ lifecycle

    private void Awake()
    {
        placer = FindAnyObjectByType<TowerPlacer>();
        BuildUi();
        BuildRing();
        Deselect();
    }

    private void Update()
    {
        if (cam == null)
            cam = Camera.main;
        if (placer == null || cam == null)
            return;

        // Placing a new tower or the game ending closes the popup.
        if (placer.IsPlacing || GameOverScreen.IsShown || (selected == null && popup.gameObject.activeSelf))
            Deselect();

        if (!placer.IsPlacing && !GameOverScreen.IsShown && !HowToPlayMenu.IsOpen && ReadInput(out var mousePos, out bool click, out bool cancel, out bool sellKey))
        {
            if (selected != null && sellKey)
            {
                SellSelected();
            }
            else if (cancel)
            {
                Deselect();
            }
            else if (click && !(EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()))
            {
                var picked = Pick(mousePos);
                if (picked != null && picked != selected)
                    Select(picked);
                else
                    Deselect(); // clicking empty ground, or the selected tower again, closes the popup
            }
        }

        if (selected != null)
            Follow();
    }

    // ------------------------------------------------------------------ selection

    private PlacedTower Pick(Vector2 screenPos)
    {
        float best = Screen.height * PickRadiusFraction;
        best *= best;
        PlacedTower result = null;
        foreach (var t in placer.Towers)
        {
            var placed = t.GetComponent<PlacedTower>();
            if (placed == null)
                continue;
            var sp = cam.WorldToScreenPoint(t.position + Vector3.up * PickHeight);
            if (sp.z <= 0f)
                continue;
            float d = ((Vector2)sp - screenPos).sqrMagnitude;
            if (d < best)
            {
                best = d;
                result = placed;
            }
        }
        return result;
    }

    private void Select(PlacedTower tower)
    {
        selected = tower;
        nameText.text = tower.DisplayName;
        sellText.text = "SELL  $" + tower.SellValue;
        popup.gameObject.SetActive(true);
        Follow();
    }

    private void Deselect()
    {
        selected = null;
        if (popup != null)
            popup.gameObject.SetActive(false);
        if (ring != null)
            ring.enabled = false;
    }

    private void SellSelected()
    {
        if (selected == null)
            return;
        placer.Sell(selected);
        Deselect();
    }

    // Keeps the popup and range ring on the tower (cloud towers drift, the camera moves).
    private void Follow()
    {
        var pos = selected.transform.position;

        var tower = selected.GetComponent<ITower>();
        float range = tower != null ? tower.Range : 0f;
        ring.enabled = range > 0f;
        if (ring.enabled)
        {
            for (int i = 0; i < RingSegments; i++)
            {
                float a = i * Mathf.PI * 2f / RingSegments;
                ring.SetPosition(i, pos + new Vector3(Mathf.Cos(a) * range, 0.05f, Mathf.Sin(a) * range));
            }
        }

        var sp = cam.WorldToScreenPoint(pos + Vector3.up * PopupHeight);
        if (sp.z <= 0f || !RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, sp, null, out var local))
            return;

        // Keep the whole popup on screen.
        var half = canvasRect.rect.size * 0.5f;
        var size = popup.sizeDelta;
        local.x = Mathf.Clamp(local.x, -half.x + size.x * 0.5f + 8f, half.x - size.x * 0.5f - 8f);
        local.y = Mathf.Clamp(local.y, -half.y + 8f, half.y - size.y - 8f);
        popup.anchoredPosition = local;
    }

    private static bool ReadInput(out Vector2 mousePos, out bool click, out bool cancel, out bool sellKey)
    {
#if ENABLE_INPUT_SYSTEM
        var mouse = Mouse.current;
        var keyboard = Keyboard.current;
        mousePos = default;
        click = cancel = sellKey = false;
        if (mouse == null)
            return false;
        mousePos = mouse.position.ReadValue();
        click = mouse.leftButton.wasPressedThisFrame;
        cancel = mouse.rightButton.wasPressedThisFrame || (keyboard != null && keyboard.escapeKey.wasPressedThisFrame);
        sellKey = keyboard != null && (keyboard.sKey.wasPressedThisFrame || keyboard.deleteKey.wasPressedThisFrame);
#else
        mousePos = Input.mousePosition;
        click = Input.GetMouseButtonDown(0);
        cancel = Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.Escape);
        sellKey = Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.Delete);
#endif
        return true;
    }

    // ------------------------------------------------------------------ UI

    private void BuildRing()
    {
        ring = gameObject.AddComponent<LineRenderer>();
        ring.loop = true;
        ring.useWorldSpace = true;
        ring.positionCount = RingSegments;
        ring.widthMultiplier = 0.06f;
        ring.sharedMaterial = placer != null ? placer.RangeRingMaterial : null;
        ring.startColor = ring.endColor = RingColor;
        ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ring.receiveShadows = false;
        ring.enabled = false;
    }

    private void BuildUi()
    {
        if (font == null)
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (roundedSprite == null)
            roundedSprite = MakeRoundedSprite(32, 10);

        var root = new GameObject("Tower Sell Canvas", typeof(RectTransform));
        root.transform.SetParent(transform, false);
        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 400; // above the HUD, below the game over screen
        var scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = 0.5f;
        root.AddComponent<GraphicRaycaster>();
        canvasRect = (RectTransform)root.transform;

        // Frame, pivoted at its bottom centre so it sits above the tower.
        var frame = NewImage(root.transform, "Popup", PanelEdge);
        popup = frame.rectTransform;
        popup.anchorMin = popup.anchorMax = new Vector2(0.5f, 0.5f);
        popup.pivot = new Vector2(0.5f, 0f);
        popup.sizeDelta = new Vector2(164f, 84f);

        var card = NewImage(popup, "Card", Panel);
        Place(card.rectTransform, Vector2.zero, new Vector2(160f, 80f));

        nameText = NewText(card.transform, "Name", "", 17, Gold, new Vector2(0f, 21f), new Vector2(150f, 26f));
        nameText.fontStyle = FontStyle.Bold;

        var buttonImage = NewImage(card.transform, "Sell Button", SellColor);
        Place(buttonImage.rectTransform, new Vector2(0f, -12f), new Vector2(140f, 38f));
        var button = buttonImage.gameObject.AddComponent<Button>();
        button.targetGraphic = buttonImage;
        var colors = button.colors;
        colors.normalColor = new Color(0.92f, 0.92f, 0.92f);
        colors.highlightedColor = Color.white;
        colors.pressedColor = new Color(0.72f, 0.72f, 0.72f);
        colors.selectedColor = colors.normalColor;
        colors.fadeDuration = 0.08f;
        button.colors = colors;
        button.onClick.AddListener(SellSelected);

        sellText = NewText(buttonImage.transform, "Label", "SELL", 20, Color.white, Vector2.zero, new Vector2(140f, 38f));
        sellText.fontStyle = FontStyle.Bold;
        var shadow = sellText.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0.25f, 0f, 0f, 0.6f);
        shadow.effectDistance = new Vector2(1.5f, -1.5f);
    }

    private static Image NewImage(Transform parent, string name, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var image = go.AddComponent<Image>();
        image.color = color;
        image.sprite = roundedSprite;
        image.type = Image.Type.Sliced;
        return image;
    }

    private static Text NewText(Transform parent, string name, string text, int size, Color color, Vector2 pos, Vector2 boxSize)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<Text>();
        t.font = font;
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = TextAnchor.MiddleCenter;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        Place(t.rectTransform, pos, boxSize);
        return t;
    }

    private static void Place(RectTransform rt, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    // A white rounded square with a 9-slice border, drawn here so the popup needs no art assets.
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
