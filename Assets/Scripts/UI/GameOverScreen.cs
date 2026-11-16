using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// The end screen. When the player runs out of lives, a moment later the game freezes under a dimmed full-screen
// overlay: "GAME OVER", how far they got (round reached, ghosts popped, elementals placed, best round) and a
// PLAY AGAIN button (or press R / Enter) that reloads the scene.
//
// It builds its whole UI from code and adds itself to any scene that has a PlayerLives, so nothing has to be set
// up in the scene. Best round is remembered between sessions (PlayerPrefs).
public class GameOverScreen : MonoBehaviour
{
    private const string BestRoundKey = "EndlessBestRound";
    private const float ShowDelay = 1f;      // real seconds between the last life being lost and the screen
    private const float FadeTime = 0.35f;
    private const float CountDelay = 0.3f;
    private const float CountTime = 0.9f;

    private static readonly Color Gold = new Color(1f, 0.82f, 0.31f);
    private static readonly Color Red = new Color(1f, 0.38f, 0.32f);
    private static readonly Color Panel = new Color(0.047f, 0.07f, 0.11f, 0.96f);
    private static readonly Color PanelEdge = new Color(0.34f, 0.43f, 0.59f);
    private static readonly Color Muted = new Color(0.72f, 0.78f, 0.88f);

    public static bool IsShown { get; private set; }

    private GameObject root;
    private CanvasGroup group;
    private RectTransform panel;
    private Text title;
    private Text subtitle;
    private readonly Text[] values = new Text[4];
    private readonly int[] finals = new int[4];
    private float waited;
    private float shownAt;
    private bool restarting;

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
        if (PlayerLives.Instance == null || FindAnyObjectByType<GameOverScreen>() != null)
            return;
        new GameObject("Game Over Screen").AddComponent<GameOverScreen>();
    }

    // ------------------------------------------------------------------ lifecycle

    private void Awake()
    {
        IsShown = false;
        BalloonPathFollower.ResetStats();
        BuildUi();
        root.SetActive(false);
    }

    private void OnDestroy()
    {
        IsShown = false;
    }

    private void Update()
    {
        if (!IsShown)
        {
            // Give the last escape a moment to sink in before the screen takes over.
            if (PlayerLives.Instance != null && PlayerLives.Instance.CurrentLives <= 0)
            {
                waited += Time.unscaledDeltaTime;
                if (waited >= ShowDelay)
                    Show();
            }
            return;
        }

        float since = Time.unscaledTime - shownAt;

        float fade = Mathf.Clamp01(since / FadeTime);
        group.alpha = fade;
        panel.localScale = Vector3.one * Mathf.LerpUnclamped(0.8f, 1f, EaseOutBack(fade));

        // Numbers count up from zero.
        float count = Mathf.Clamp01((since - CountDelay) / CountTime);
        float eased = 1f - Mathf.Pow(1f - count, 3f);
        for (int i = 0; i < values.Length; i++)
            values[i].text = Mathf.RoundToInt(finals[i] * eased).ToString();

        if (RestartPressed())
            Restart();
    }

    // ------------------------------------------------------------------ show / restart

    public void Show()
    {
        if (IsShown)
            return;

        var spawner = FindAnyObjectByType<WaveSpawner>();
        var placer = FindAnyObjectByType<TowerPlacer>();
        int round = RoundDisplay.Instance != null ? RoundDisplay.Instance.CurrentRound
            : spawner != null ? spawner.RoundsCompleted + 1 : 1;

        int best = PlayerPrefs.GetInt(BestRoundKey, 0);
        bool newBest = round > best;
        if (newBest)
        {
            best = round;
            PlayerPrefs.SetInt(BestRoundKey, best);
            PlayerPrefs.Save();
        }

        finals[0] = round;
        finals[1] = BalloonPathFollower.PoppedCount;
        finals[2] = placer != null ? placer.TowerCount : 0;
        finals[3] = best;

        title.text = "GAME OVER";
        subtitle.text = newBest ? "NEW BEST ROUND!" : "The ghosts broke through!";
        subtitle.color = newBest ? Gold : Muted;

        for (int i = 0; i < values.Length; i++)
            values[i].text = "0";

        IsShown = true;
        Sfx.Play("game_over", 0.9f, 0f);
        shownAt = Time.unscaledTime;
        group.alpha = 0f;
        root.SetActive(true);
        Time.timeScale = 0f;
    }

    public void Restart()
    {
        if (restarting)
            return;
        restarting = true;

        Time.timeScale = 1f;
        var scene = SceneManager.GetActiveScene();
        if (scene.buildIndex >= 0)
            SceneManager.LoadScene(scene.buildIndex);
        else
            SceneManager.LoadScene(scene.name);
    }

    private static bool RestartPressed()
    {
#if ENABLE_INPUT_SYSTEM
        var keyboard = Keyboard.current;
        return keyboard != null && (keyboard.rKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame);
#else
        return Input.GetKeyDown(KeyCode.R) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
#endif
    }

    private static float EaseOutBack(float x)
    {
        const float c1 = 1.70158f, c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
    }

    // ------------------------------------------------------------------ UI

    private void BuildUi()
    {
        if (font == null)
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (roundedSprite == null)
            roundedSprite = MakeRoundedSprite(64, 20);

        root = new GameObject("Game Over Canvas", typeof(RectTransform));
        root.transform.SetParent(transform, false);
        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500; // above everything else in the HUD
        var scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = 0.5f;
        root.AddComponent<GraphicRaycaster>();
        group = root.AddComponent<CanvasGroup>();

        // Dim everything behind (and block clicks on the game underneath).
        var dim = NewImage(root.transform, "Dim", new Color(0f, 0f, 0f, 0.72f), null);
        Stretch(dim.rectTransform);

        // The card, with a lighter frame behind it.
        var frame = NewImage(root.transform, "Frame", PanelEdge, roundedSprite);
        Center(frame.rectTransform, Vector2.zero, new Vector2(708f, 628f));
        panel = frame.rectTransform;
        var card = NewImage(panel, "Card", Panel, roundedSprite);
        Center(card.rectTransform, Vector2.zero, new Vector2(700f, 620f));

        title = NewText(card.transform, "Title", "GAME OVER", 88, Red, TextAnchor.MiddleCenter, new Vector2(0f, 232f), new Vector2(640f, 110f));
        title.fontStyle = FontStyle.Bold;
        var shadow = title.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.6f);
        shadow.effectDistance = new Vector2(3f, -4f);

        subtitle = NewText(card.transform, "Subtitle", "", 30, Muted, TextAnchor.MiddleCenter, new Vector2(0f, 158f), new Vector2(640f, 44f));

        string[] labels = { "Round reached", "Ghosts popped", "Elementals placed", "Best round" };
        for (int i = 0; i < labels.Length; i++)
        {
            float y = 80f - i * 64f;
            var label = NewText(card.transform, "Label", labels[i], 32, Muted, TextAnchor.MiddleLeft, new Vector2(-280f, y), new Vector2(340f, 52f));
            label.rectTransform.pivot = new Vector2(0f, 0.5f);
            label.rectTransform.anchoredPosition = new Vector2(-280f, y);

            var value = NewText(card.transform, "Value", "0", 44, Gold, TextAnchor.MiddleRight, new Vector2(280f, y), new Vector2(240f, 52f));
            value.fontStyle = FontStyle.Bold;
            value.rectTransform.pivot = new Vector2(1f, 0.5f);
            value.rectTransform.anchoredPosition = new Vector2(280f, y);
            values[i] = value;

            if (i < labels.Length - 1)
            {
                var line = NewImage(card.transform, "Divider", new Color(1f, 1f, 1f, 0.08f), null);
                Center(line.rectTransform, new Vector2(0f, y - 32f), new Vector2(560f, 2f));
            }
        }

        // PLAY AGAIN.
        var buttonImage = NewImage(card.transform, "Play Again Button", new Color(0.25f, 0.78f, 0.38f), roundedSprite);
        Center(buttonImage.rectTransform, new Vector2(0f, -232f), new Vector2(380f, 86f));
        var button = buttonImage.gameObject.AddComponent<Button>();
        button.targetGraphic = buttonImage;
        var colors = button.colors;
        colors.normalColor = new Color(0.92f, 0.92f, 0.92f);
        colors.highlightedColor = Color.white;
        colors.pressedColor = new Color(0.72f, 0.72f, 0.72f);
        colors.selectedColor = colors.normalColor;
        colors.fadeDuration = 0.08f;
        button.colors = colors;
        button.onClick.AddListener(Restart);
        var buttonText = NewText(buttonImage.transform, "Label", "PLAY AGAIN", 40, Color.white, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(380f, 86f));
        buttonText.fontStyle = FontStyle.Bold;
        var buttonShadow = buttonText.gameObject.AddComponent<Shadow>();
        buttonShadow.effectColor = new Color(0f, 0.2f, 0.05f, 0.6f);
        buttonShadow.effectDistance = new Vector2(2f, -2f);
    }

    private static Image NewImage(Transform parent, string name, Color color, Sprite sprite)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var image = go.AddComponent<Image>();
        image.color = color;
        if (sprite != null)
        {
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
        }
        return image;
    }

    private static Text NewText(Transform parent, string name, string text, int size, Color color, TextAnchor align, Vector2 pos, Vector2 boxSize)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<Text>();
        t.font = font;
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        Center(t.rectTransform, pos, boxSize);
        return t;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private static void Center(RectTransform rt, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    // A white rounded square with a 9-slice border, drawn here so the screen needs no art assets.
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
                float distance = Vector2.Distance(p, nearest) - radius; // < 0 inside the rounded rectangle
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
    // Lets you see the screen without losing a game: press Play, then Tools > UI > Preview Game Over Screen.
    [UnityEditor.MenuItem("Tools/UI/Preview Game Over Screen")]
    private static void Preview()
    {
        var screen = FindAnyObjectByType<GameOverScreen>();
        if (screen != null)
            screen.Show();
    }

    [UnityEditor.MenuItem("Tools/UI/Preview Game Over Screen", true)]
    private static bool PreviewValidate() => Application.isPlaying;
#endif
}
