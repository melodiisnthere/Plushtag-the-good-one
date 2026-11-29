using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// A small world-space "Choose your character" panel. Builds itself when you press Play.
///
/// SETUP: add this component to the same object as StaffMenu (Gorilla Rig/GorillaPlayer/Main Camera),
/// or to any empty child of the camera. Move/scale it with the Offset fields below.
/// Open or close it with Toggle() (hook it to a button) or press F8 in the editor.
/// The list shows every entry in CharacterSwitcher's Characters list, so adding a character there
/// adds a button here automatically.
/// </summary>
public class CharacterMenu : MonoBehaviour
{
    [Header("Placement (relative to the object this is on)")]
    public Vector3 offset = new Vector3(0f, -0.05f, 0.9f);
    public Vector2 panelSize = new Vector2(420f, 520f);
    public float worldScale = 0.0006f;
    public bool startOpen = false;
    public Camera eventCamera;

    [Header("Colours")]
    public Color panelColor = new Color(0.08f, 0.08f, 0.11f, 0.94f);
    public Color buttonColor = new Color(0.20f, 0.21f, 0.28f, 1f);
    public Color selectedColor = new Color(0.30f, 0.62f, 0.38f, 1f);
    public Color textColor = Color.white;

    private Canvas canvas;
    private Transform listRoot;
    private Button[] buttons = new Button[0];
    private Image[] buttonImages = new Image[0];
    private CharacterSwitcher builtFor;
    private bool open;

    private void Start()
    {
        if (!Application.isPlaying) return;
        BuildShell();
        SetOpen(startOpen);
    }

    private void OnEnable()
    {
        CharacterSwitcher.LocalCharacterChanged += OnChanged;
    }

    private void OnDisable()
    {
        CharacterSwitcher.LocalCharacterChanged -= OnChanged;
    }

    public void Toggle() { SetOpen(!open); }

    public void SetOpen(bool value)
    {
        open = value;
        if (canvas != null) canvas.gameObject.SetActive(open);
        if (open) Rebuild();
    }

    private void Update()
    {
#if UNITY_EDITOR && ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.F8)) Toggle();
#endif
        // The local player spawns after the menu does, so build the list once it exists.
        if (open && CharacterSwitcher.Local != builtFor) Rebuild();
    }

    private void OnChanged(int index)
    {
        Highlight(index);
    }

    private void BuildShell()
    {
        GameObject canvasObject = new GameObject("Character Menu Canvas", typeof(RectTransform));
        canvasObject.transform.SetParent(transform, false);
        canvasObject.transform.localPosition = offset;
        canvasObject.transform.localRotation = Quaternion.identity;
        canvasObject.transform.localScale = Vector3.one * worldScale;

        canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = eventCamera != null ? eventCamera : Camera.main;
        canvasObject.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 6f;
        canvasObject.AddComponent<GraphicRaycaster>();

        RectTransform rect = canvas.GetComponent<RectTransform>();
        rect.sizeDelta = panelSize;

        Image background = NewImage("Background", canvasObject.transform, panelColor);
        Stretch(background.rectTransform);

        TextMeshProUGUI title = NewText("Title", canvasObject.transform, "CHOOSE YOUR CHARACTER", 34, FontStyles.Bold);
        title.rectTransform.anchorMin = new Vector2(0f, 1f);
        title.rectTransform.anchorMax = new Vector2(1f, 1f);
        title.rectTransform.pivot = new Vector2(0.5f, 1f);
        title.rectTransform.anchoredPosition = new Vector2(0f, -20f);
        title.rectTransform.sizeDelta = new Vector2(-40f, 50f);

        GameObject list = new GameObject("List", typeof(RectTransform));
        list.transform.SetParent(canvasObject.transform, false);
        RectTransform listRect = (RectTransform)list.transform;
        listRect.anchorMin = Vector2.zero;
        listRect.anchorMax = Vector2.one;
        listRect.offsetMin = new Vector2(24f, 24f);
        listRect.offsetMax = new Vector2(-24f, -84f);
        VerticalLayoutGroup layout = list.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 10f;
        layout.childControlWidth = true;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        listRoot = list.transform;
    }

    private void Rebuild()
    {
        if (listRoot == null) return;

        for (int i = listRoot.childCount - 1; i >= 0; i--) Destroy(listRoot.GetChild(i).gameObject);

        CharacterSwitcher switcher = CharacterSwitcher.Local;
        builtFor = switcher;

        if (switcher == null)
        {
            buttons = new Button[0];
            buttonImages = new Image[0];
            TextMeshProUGUI waiting = NewText("Waiting", listRoot, "Join a game to pick a character.", 26, FontStyles.Italic);
            waiting.gameObject.AddComponent<LayoutElement>().preferredHeight = 60f;
            return;
        }

        int count = switcher.characters.Count;
        buttons = new Button[count];
        buttonImages = new Image[count];

        for (int i = 0; i < count; i++)
        {
            int captured = i;
            string label = switcher.characters[i] != null ? switcher.characters[i].displayName : "Character " + i;

            Image image = NewImage("Button " + label, listRoot, buttonColor);
            image.gameObject.AddComponent<LayoutElement>().preferredHeight = 64f;
            Button button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() =>
            {
                if (CharacterSwitcher.Local != null) CharacterSwitcher.Local.SetCharacter(captured);
            });

            TextMeshProUGUI text = NewText("Label", image.transform, label, 30, FontStyles.Bold);
            Stretch(text.rectTransform);

            buttons[i] = button;
            buttonImages[i] = image;
        }

        Highlight(switcher.CurrentIndex);
    }

    private void Highlight(int selected)
    {
        for (int i = 0; i < buttonImages.Length; i++)
        {
            if (buttonImages[i] != null) buttonImages[i].color = i == selected ? selectedColor : buttonColor;
        }
    }

    // ---------------------------------------------------------------- tiny UI helpers

    private Image NewImage(string name, Transform parent, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        Image image = go.AddComponent<Image>();
        image.color = color;
        return image;
    }

    private TextMeshProUGUI NewText(string name, Transform parent, string content, float size, FontStyles style)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
        text.text = content;
        text.fontSize = size;
        text.fontStyle = style;
        text.color = textColor;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        return text;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
