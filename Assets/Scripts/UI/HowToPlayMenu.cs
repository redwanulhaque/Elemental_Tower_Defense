using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// The "How to Play" menu: the goal, the controls and what each elemental does.
// Opens by itself when the game is launched, and any time from the "?" button placed next to the compass
// in the HUD. Close it with the button, Esc or Enter. The game is frozen while it's open.
//
// Builds its whole UI (and the "?" button) from code and adds itself to any scene with a TowerPlacer,
// so nothing has to be set up in the scene.
public class HowToPlayMenu : MonoBehaviour
{
    private const float FadeTime = 0.2f;
    private const string HelpIconPath = "UI/HelpIcon"; // Resources/UI/HelpIcon.png

    private static readonly Color Panel = new Color(0.047f, 0.07f, 0.11f, 0.97f);
    private static readonly Color PanelEdge = new Color(0.34f, 0.43f, 0.59f);
    private static readonly Color Gold = new Color(1f, 0.82f, 0.31f);
    private static readonly Color Muted = new Color(0.72f, 0.78f, 0.88f);
    private static readonly Color Body = new Color(0.9f, 0.93f, 0.97f);

    // What the menu says about each elemental, matched to the shop cards by name.
    private struct ElementInfo
    {
        public string name;
        public Color color;
        public string buildsOn;
        public string text;
    }

    private static readonly ElementInfo[] Elements =
    {
        new ElementInfo
        {
            name = "Fire", color = new Color(1f, 0.47f, 0.2f), buildsOn = "Lava ponds",
            text = "Flings lava onto the road ahead of the ghosts. Every ghost that crosses a lava pool catches fire " +
                   "and keeps burning for a while.\n\nStarts paving the road before the round even begins.",
        },
        new ElementInfo
        {
            name = "Water", color = new Color(0.3f, 0.66f, 1f), buildsOn = "Water ponds",
            text = "Reaches the whole map. Its ice shards freeze ghosts to half speed for a few seconds.\n\n" +
                   "Deals no damage. It buys time for your other elementals.",
        },
        new ElementInfo
        {
            name = "Air", color = new Color(0.68f, 0.84f, 1f), buildsOn = "Drifting clouds (one per cloud)",
            text = "Every few seconds, lightning strikes every ghost on the map at once for a little damage.\n\n" +
                   "Great for chipping away at big crowds.",
        },
        new ElementInfo
        {
            name = "Earth", color = new Color(0.78f, 0.6f, 0.38f), buildsOn = "Ground (even on the road)",
            text = "Slow and heavy. Hurls boulders that smash every ghost in a small area where they land.\n\n" +
                   "Short range, so place it right beside the road.",
        },
    };

    public static bool IsOpen { get; private set; }

    // True while open and on the frame it closed, so the key press that closed it isn't also read as "pause".
    public static bool BlocksKeys => IsOpen || closedOnFrame == Time.frameCount;

    private static int closedOnFrame = -1;

    // Shown automatically once per launch; "Play Again" doesn't bring it back.
    private static bool shownThisSession;

    private GameObject root;
    private CanvasGroup group;
    private RectTransform card;
    private float openedAt;
    private float scaleBeforeOpen = 1f;

    private static Sprite roundedSprite;
    private static Font font;

    // ------------------------------------------------------------------ bootstrap

    // The project skips Unity's domain reload when entering Play mode, so statics survive from the last run.
    // Reset them each time the game starts, so the menu shows again on every press of Play.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        shownThisSession = false;
        IsOpen = false;
        closedOnFrame = -1;
    }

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
        if (FindAnyObjectByType<TowerPlacer>() == null || FindAnyObjectByType<HowToPlayMenu>() != null)
            return;
        new GameObject("How To Play Menu").AddComponent<HowToPlayMenu>();
    }

    // ------------------------------------------------------------------ lifecycle

    private void Awake()
    {
        IsOpen = false;
        BuildUi();
        root.SetActive(false);
        try
        {
            AddHelpButton();
        }
        catch (System.Exception e)
        {
            Debug.LogError("HowToPlayMenu: couldn't add the ? button next to the compass: " + e, this);
        }
    }

    private void Start()
    {
        if (!shownThisSession)
        {
            shownThisSession = true;
            Open();
        }
    }

    private void OnDestroy()
    {
        IsOpen = false;
    }

    private void Update()
    {
        if (!IsOpen)
            return;

        if (GameOverScreen.IsShown)
        {
            Close();
            return;
        }

        float fade = Mathf.Clamp01((Time.unscaledTime - openedAt) / FadeTime);
        group.alpha = fade;
        card.localScale = Vector3.one * Mathf.Lerp(0.94f, 1f, 1f - (1f - fade) * (1f - fade));

        if (ClosePressed())
            Close();
    }

    // ------------------------------------------------------------------ open / close

    public void Open()
    {
        if (IsOpen || GameOverScreen.IsShown)
            return;

        IsOpen = true;
        openedAt = Time.unscaledTime;
        group.alpha = 0f;
        root.SetActive(true);

        // Freeze the game while reading; Close puts the speed back.
        scaleBeforeOpen = Time.timeScale;
        Time.timeScale = 0f;
    }

    public void Close()
    {
        if (!IsOpen)
            return;

        IsOpen = false;
        closedOnFrame = Time.frameCount;
        root.SetActive(false);
        if (!GameOverScreen.IsShown)
            Time.timeScale = PauseButton.IsPaused ? 0f : scaleBeforeOpen;
    }

    private static bool ClosePressed()
    {
#if ENABLE_INPUT_SYSTEM
        var keyboard = Keyboard.current;
        return keyboard != null && (keyboard.escapeKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame ||
                                    keyboard.numpadEnterKey.wasPressedThisFrame);
#else
        return Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
#endif
    }

    // ------------------------------------------------------------------ "?" button in the HUD

    // Clones the compass button (so it matches the HUD style), swaps its icon for the "?" and puts it just left
    // of the compass. The round counter beside it moves over to make room.
    private void AddHelpButton()
    {
        // Normally the scene already has it (added in the editor by HelpButtonInstaller).
        if (FindAnyObjectByType<HelpButton>() != null)
            return;

        var compass = FindCompassButton();
        if (compass == null)
        {
            Debug.LogWarning("HowToPlayMenu: couldn't find the compass button in the HUD, so the ? button wasn't added.", this);
            return;
        }
        if (compass.transform.parent != null && compass.transform.parent.Find("Help Button") != null)
            return; // already added

        var compassRect = (RectTransform)compass.transform;
        var parent = (RectTransform)compassRect.parent;
        float step = compassRect.sizeDelta.x + 10f;

        var help = Instantiate(compass, parent, false);
        help.name = "Help Button";
        var helpRect = (RectTransform)help.transform;
        helpRect.SetSiblingIndex(compassRect.GetSiblingIndex() + 1);
        helpRect.anchoredPosition = compassRect.anchoredPosition - new Vector2(step, 0f);

        var iconImage = FindIconImage(help);
        var sprite = LoadHelpSprite();
        if (iconImage != null && sprite != null)
        {
            iconImage.sprite = sprite;
            iconImage.preserveAspect = true;
            iconImage.color = Color.white;
        }
        else
        {
            Debug.LogWarning("HowToPlayMenu: couldn't set the ? icon (missing Resources/" + HelpIconPath + ".png?).", this);
        }

        // The clone still carries the compass's "reset camera" click; replace it.
        var button = help.GetComponent<Button>();
        button.onClick = new Button.ButtonClickedEvent();
        help.AddComponent<HelpButton>();

        // Slide the round counter left so the new button doesn't cover it.
        foreach (var name in new[] { "Round Label", "Round Value" })
        {
            var t = parent.Find(name) as RectTransform;
            if (t != null)
                t.anchoredPosition -= new Vector2(step, 0f);
        }
        parent.sizeDelta += new Vector2(step, 0f);
    }

    // The compass is the HUD button wired to CameraController.ResetView (found that way so renaming it doesn't matter),
    // or failing that, any button with "compass" in its name.
    private static GameObject FindCompassButton()
    {
        var buttons = FindObjectsByType<Button>();
        foreach (var b in buttons)
        {
            for (int i = 0; i < b.onClick.GetPersistentEventCount(); i++)
                if (b.onClick.GetPersistentMethodName(i) == "ResetView")
                    return b.gameObject;
        }
        foreach (var b in buttons)
            if (b.name.ToLowerInvariant().Contains("compass"))
                return b.gameObject;
        return null;
    }

    // The picture on the cloned compass button: the child called "Icon", else the child image showing the compass.
    private static Image FindIconImage(GameObject button)
    {
        var icon = button.transform.Find("Icon");
        if (icon != null && icon.GetComponent<Image>() != null)
            return icon.GetComponent<Image>();
        var background = button.GetComponent<Button>().targetGraphic;
        Image best = null;
        foreach (var image in button.GetComponentsInChildren<Image>(true))
        {
            if (image.gameObject == button || image == background || image.sprite == null)
                continue;
            if (image.sprite.name.ToLowerInvariant().Contains("compass"))
                return image;
            best = image; // the last (top-most) child image
        }
        return best;
    }

    private static Sprite LoadHelpSprite()
    {
        var sprite = Resources.Load<Sprite>(HelpIconPath);
        if (sprite != null)
            return sprite;
        // Imported as a plain texture instead of a sprite: wrap it.
        var tex = Resources.Load<Texture2D>(HelpIconPath);
        return tex != null ? Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f)) : null;
    }

    // ------------------------------------------------------------------ menu UI

    private void BuildUi()
    {
        if (font == null)
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (roundedSprite == null)
            roundedSprite = MakeRoundedSprite(64, 20);

        root = new GameObject("How To Play Canvas", typeof(RectTransform));
        root.transform.SetParent(transform, false);
        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 450; // above the HUD and sell popup, below the game over screen
        var scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        root.AddComponent<GraphicRaycaster>();
        group = root.AddComponent<CanvasGroup>();

        // Dim the game and block clicks on it.
        var dim = NewImage(root.transform, "Dim", new Color(0f, 0f, 0f, 0.7f), null);
        Stretch(dim.rectTransform);
        dim.raycastTarget = true;

        var frame = NewImage(root.transform, "Frame", PanelEdge, roundedSprite);
        Place(frame.rectTransform, Vector2.zero, new Vector2(1508f, 1018f));
        card = frame.rectTransform;
        var inner = NewImage(card, "Card", Panel, roundedSprite).transform;
        Place((RectTransform)inner, Vector2.zero, new Vector2(1500f, 1010f));

        // Title.
        var title = NewText(inner, "Title", "HOW TO PLAY", 64, Gold, TextAnchor.MiddleCenter, new Vector2(0f, 440f), new Vector2(1400f, 80f));
        title.fontStyle = FontStyle.Bold;
        var shadow = title.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.6f);
        shadow.effectDistance = new Vector2(3f, -4f);

        // Goal.
        var placer = FindAnyObjectByType<TowerPlacer>();
        int maxTowers = placer != null ? placer.MaxTowers : 20;
        NewText(inner, "Goal",
            "Ghosts float down the road toward the end of the map. Pop them before they get there! Every ghost that escapes " +
            "costs you lives (tougher ghosts cost more), and when your lives run out it's game over. The rounds never end, " +
            "so see how far you can get.",
            26, Body, TextAnchor.UpperCenter, new Vector2(0f, 335f), new Vector2(1360f, 100f), wrap: true);

        // Left column: numbered steps. Each step is its own text so wrapped lines stay indented under the words.
        const float columnTop = 268f;
        float leftX = -700f, leftWidth = 680f;
        TopLeftText(inner, "Steps Header", "GETTING STARTED", 20, Muted, leftX, columnTop, leftWidth).fontStyle = FontStyle.Bold;
        string[] steps =
        {
            "Pick an elemental in the shop, then click the map to place it. A <color=#73FF73>green</color> ring means " +
            "you can build there, <color=#FF5A50>red</color> means you can't. Hold <b>Shift</b> to place several.",
            "Press <b>START</b> to send the next wave. Popping ghosts earns money.",
            "Click a placed elemental to <b>sell</b> it for half its price.",
        };
        float y = columnTop - 34f;
        for (int i = 0; i < steps.Length; i++)
        {
            TopLeftText(inner, "Step Number", (i + 1) + ".", 22, Gold, leftX, y, 30f).fontStyle = FontStyle.Bold;
            var step = TopLeftText(inner, "Step", steps[i], 22, Body, leftX + 34f, y, leftWidth - 34f);
            y -= Mathf.Max(26f, step.preferredHeight) + 10f;
        }

        // Right column: controls as an aligned two-column table (key, then what it does).
        float rightX = 40f, keyWidth = 125f, rightWidth = 660f;
        TopLeftText(inner, "Controls Header", "CONTROLS", 20, Muted, rightX, columnTop, rightWidth).fontStyle = FontStyle.Bold;
        string[,] controls =
        {
            { "Drag",        "Turn & tilt camera" },
            { "Scroll",      "Zoom in / out" },
            { "Compass",     "Reset camera" },
            { "P / Esc",     "Pause" },
            { "Speed",       "Up to 4x faster" },
            { "Right-click", "Cancel placing" },
        };
        // Two table columns of three rows each, so it fits beside the steps.
        const float rowHeight = 30f;
        float pairWidth = rightWidth * 0.5f;
        int rows = (controls.GetLength(0) + 1) / 2;
        for (int i = 0; i < controls.GetLength(0); i++)
        {
            float x = rightX + (i / rows) * pairWidth;
            float rowY = columnTop - 34f - (i % rows) * rowHeight;
            TopLeftText(inner, "Key", controls[i, 0], 22, Gold, x, rowY, keyWidth).fontStyle = FontStyle.Bold;
            TopLeftText(inner, "Action", controls[i, 1], 22, Body, x + keyWidth, rowY, pairWidth - keyWidth - 10f);
        }
        TopLeftText(inner, "Tower Limit", "You can have up to <b>" + maxTowers + "</b> elementals on the map at once.",
            22, Muted, rightX, columnTop - 34f - rows * rowHeight - 12f, rightWidth);

        var header = NewText(inner, "Elementals Header", "THE ELEMENTALS", 30, Muted, TextAnchor.MiddleCenter, new Vector2(0f, 25f), new Vector2(800f, 44f));
        header.fontStyle = FontStyle.Bold;

        // One card per elemental, in shop order, with the shop's icon and price.
        var shop = FindAnyObjectByType<TowerShopPanel>();
        const float cardW = 335f, gap = 20f;
        float startX = -(Elements.Length - 1) * (cardW + gap) * 0.5f;
        for (int i = 0; i < Elements.Length; i++)
        {
            var info = Elements[i];
            var shopCard = FindShopCard(shop, info.name);
            BuildElementCard(inner, info, shopCard, new Vector2(startX + i * (cardW + gap), -195f), new Vector2(cardW, 390f));
        }

        // Close.
        var buttonImage = NewImage(inner, "Close Button", new Color(0.25f, 0.78f, 0.38f), roundedSprite);
        Place(buttonImage.rectTransform, new Vector2(0f, -445f), new Vector2(380f, 76f));
        buttonImage.raycastTarget = true; // NewImage turns raycasts off; the button needs them to be clickable
        var button = buttonImage.gameObject.AddComponent<Button>();
        button.targetGraphic = buttonImage;
        var colors = button.colors;
        colors.normalColor = new Color(0.92f, 0.92f, 0.92f);
        colors.highlightedColor = Color.white;
        colors.pressedColor = new Color(0.72f, 0.72f, 0.72f);
        colors.selectedColor = colors.normalColor;
        colors.fadeDuration = 0.08f;
        button.colors = colors;
        button.onClick.AddListener(() =>
        {
            Sfx.Play("ui_click", 0.5f);
            Close();
        });
        var buttonText = NewText(buttonImage.transform, "Label", "LET'S PLAY!", 36, Color.white, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(380f, 76f));
        buttonText.fontStyle = FontStyle.Bold;
        var buttonShadow = buttonText.gameObject.AddComponent<Shadow>();
        buttonShadow.effectColor = new Color(0f, 0.2f, 0.05f, 0.6f);
        buttonShadow.effectDistance = new Vector2(2f, -2f);
    }

    private void BuildElementCard(Transform parent, ElementInfo info, TowerShopPanel.TowerCard shopCard, Vector2 pos, Vector2 size)
    {
        var edge = NewImage(parent, info.name + " Card", info.color * new Color(1f, 1f, 1f, 0.85f), roundedSprite);
        Place(edge.rectTransform, pos, size);
        var body = NewImage(edge.transform, "Body", new Color(0.08f, 0.11f, 0.17f, 1f), roundedSprite).transform;
        Place((RectTransform)body, Vector2.zero, size - new Vector2(6f, 6f));

        float top = size.y * 0.5f;
        float left = -size.x * 0.5f;

        // Icon (taken from the shop card, if it has one).
        var iconSprite = FindIconSprite(shopCard);
        float nameX = left + 22f;
        if (iconSprite != null)
        {
            var icon = NewImage(body, "Icon", Color.white, null);
            icon.sprite = iconSprite;
            icon.preserveAspect = true;
            Place(icon.rectTransform, new Vector2(left + 52f, top - 50f), new Vector2(72f, 72f));
            nameX = left + 100f;
        }

        var name = NewText(body, "Name", info.name.ToUpperInvariant(), 32, info.color, TextAnchor.MiddleLeft,
            Vector2.zero, new Vector2(200f, 40f));
        name.fontStyle = FontStyle.Bold;
        name.rectTransform.pivot = new Vector2(0f, 0.5f);
        name.rectTransform.anchoredPosition = new Vector2(nameX, top - 36f);

        if (shopCard != null)
        {
            var price = NewText(body, "Price", "$" + shopCard.price, 24, Gold, TextAnchor.MiddleLeft, Vector2.zero, new Vector2(200f, 30f));
            price.rectTransform.pivot = new Vector2(0f, 0.5f);
            price.rectTransform.anchoredPosition = new Vector2(nameX, top - 68f);
        }

        var builds = NewText(body, "Builds On", "<color=#B8C7E0>Builds on:</color> " + info.buildsOn, 20, Body, TextAnchor.UpperLeft,
            Vector2.zero, new Vector2(size.x - 40f, 30f), wrap: true);
        builds.rectTransform.pivot = new Vector2(0f, 1f);
        builds.rectTransform.anchoredPosition = new Vector2(left + 20f, top - 100f);

        // "Builds on" can wrap to two lines; start the description just below wherever it ends.
        float textTop = 100f + Mathf.Max(30f, builds.preferredHeight) + 12f;
        var text = NewText(body, "Description", info.text, 20, Muted, TextAnchor.UpperLeft, Vector2.zero,
            new Vector2(size.x - 40f, size.y - textTop - 18f), wrap: true);
        text.rectTransform.pivot = new Vector2(0f, 1f);
        text.rectTransform.anchoredPosition = new Vector2(left + 20f, top - textTop);
        // Never spill out of the card: shrink the text if it doesn't fit.
        text.verticalOverflow = VerticalWrapMode.Truncate;
        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = 14;
        text.resizeTextMaxSize = 20;
    }

    private static TowerShopPanel.TowerCard FindShopCard(TowerShopPanel shop, string name)
    {
        if (shop == null || shop.Cards == null)
            return null;
        foreach (var c in shop.Cards)
            if (c != null && string.Equals(c.displayName, name, System.StringComparison.OrdinalIgnoreCase))
                return c;
        return null;
    }

    // The tower picture on a shop card: an image under its button other than the button's own background or frame.
    private static Sprite FindIconSprite(TowerShopPanel.TowerCard shopCard)
    {
        if (shopCard == null || shopCard.button == null)
            return null;
        Sprite fallback = null;
        foreach (var image in shopCard.button.GetComponentsInChildren<Image>(true))
        {
            if (image.sprite == null || image == shopCard.button.targetGraphic || image == shopCard.selectionFrame)
                continue;
            string n = image.sprite.name;
            if (n.StartsWith("Tower_") || image.name.ToLowerInvariant().Contains("icon"))
                return image.sprite;
            if (fallback == null && !n.StartsWith("Rounded") && !n.StartsWith("Panel") && !n.StartsWith("Soft") && !n.StartsWith("Coin"))
                fallback = image.sprite;
        }
        return fallback;
    }

    // ------------------------------------------------------------------ UI helpers

    private static Image NewImage(Transform parent, string name, Color color, Sprite sprite)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var image = go.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        if (sprite != null)
        {
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
        }
        return image;
    }

    private static Text NewText(Transform parent, string name, string text, int size, Color color, TextAnchor align,
        Vector2 pos, Vector2 boxSize, bool wrap = false)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<Text>();
        t.font = font;
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.supportRichText = true;
        t.raycastTarget = false;
        t.lineSpacing = 1.1f;
        t.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        Place(t.rectTransform, pos, boxSize);
        return t;
    }

    // Wrapped text whose top-left corner sits at (x, top), for laying out rows that stack downwards.
    private static Text TopLeftText(Transform parent, string name, string text, int size, Color color, float x, float top, float width)
    {
        var t = NewText(parent, name, text, size, color, TextAnchor.UpperLeft, Vector2.zero, new Vector2(width, size + 8f), wrap: true);
        t.rectTransform.pivot = new Vector2(0f, 1f);
        t.rectTransform.anchoredPosition = new Vector2(x, top);
        return t;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private static void Place(RectTransform rt, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    // A white rounded square with a 9-slice border, drawn here so the menu needs no art assets.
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

#if UNITY_EDITOR
    [UnityEditor.MenuItem("Tools/UI/Show How To Play Menu")]
    private static void Preview()
    {
        var menu = FindAnyObjectByType<HowToPlayMenu>();
        if (menu != null)
            menu.Open();
    }

    [UnityEditor.MenuItem("Tools/UI/Show How To Play Menu", true)]
    private static bool PreviewValidate() => Application.isPlaying;
#endif
}
