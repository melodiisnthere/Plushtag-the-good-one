using System;
using System.Collections.Generic;
using Mirror.VR;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Staff menu with one collapsible section per staff role. Each section lists that role's
/// cosmetics with the cosmetic name and Enable / Disable buttons.
///
/// SETUP
///   1. Create an empty GameObject as a child of the gorilla player's camera (next to the old Menu).
///   2. Add this component to it. Move/rotate that GameObject to where you want the panel.
///   3. Press Play. The panel builds itself and each section shows only if the player owns that
///      staff role in PlayFab (it reads the same Playfablogin.specialitems list your world objects use).
///
/// Role names must match the object names in Playfablogin.specialitems
/// (Owner, Co Owner, Admin, Moderator, NightGuard, Content).
/// Edit the roles and cosmetics in the Inspector. Enable calls MirrorVRManager.SetCosmetic(slot, name);
/// Disable calls it with an empty name, the same as the existing menu buttons.
/// </summary>
[DisallowMultipleComponent]
public class StaffMenu : MonoBehaviour
{
    [Serializable]
    public class CosmeticEntry
    {
        [Tooltip("Name shown in the menu.")]
        public string label = "New cosmetic";
        [Tooltip("The cosmetic's name exactly as MirrorVR knows it (same as CosmeticName on ChangeCosmeticButton).")]
        public string cosmeticName = "";
        public ChangeCosmeticButton.Slot slot = ChangeCosmeticButton.Slot.Body;

        public CosmeticEntry() { }

        public CosmeticEntry(string label, string cosmeticName, ChangeCosmeticButton.Slot slot)
        {
            this.label = label;
            this.cosmeticName = cosmeticName;
            this.slot = slot;
        }
    }

    [Serializable]
    public class StaffRole
    {
        [Tooltip("Must match the object name in Playfablogin.specialitems, which matches the PlayFab Staff item ID.")]
        public string roleName = "Admin";
        public Color accent = new Color(0.49f, 0.36f, 1f, 1f);
        [Tooltip("Start with this section expanded.")]
        public bool startOpen = false;
        public List<CosmeticEntry> cosmetics = new List<CosmeticEntry>();

        public StaffRole() { }

        public StaffRole(string roleName, Color accent, params CosmeticEntry[] cosmetics)
        {
            this.roleName = roleName;
            this.accent = accent;
            this.cosmetics = new List<CosmeticEntry>(cosmetics);
        }
    }

    [Header("Roles (top to bottom)")]
    public List<StaffRole> roles = DefaultRoles();

    [Header("Visibility")]
    [Tooltip("In the Unity editor, show every role so you can test the layout without logging in to PlayFab. Ignored in builds.")]
    public bool showAllRolesInEditor = true;
    [Tooltip("Hide the whole panel when the player has no staff role.")]
    public bool hideWhenNoRole = true;
    [Tooltip("Panel is open when the game starts. You can also call Toggle() or SetOpen() from a button.")]
    public bool startOpen = true;

    [Header("Size and placement")]
    [Tooltip("Panel size in canvas units.")]
    public Vector2 panelSize = new Vector2(520f, 760f);
    [Tooltip("World size of one canvas unit. 0.0006 makes the panel about 0.31 m wide.")]
    public float worldScale = 0.0006f;
    [Tooltip("Camera used to aim at the panel. Leave empty to use the main camera.")]
    public Camera eventCamera;

    [Header("Look")]
    public Color panelColor = new Color(0.078f, 0.086f, 0.122f, 0.96f);
    public Color sectionColor = new Color(0.114f, 0.129f, 0.188f, 1f);
    public Color rowColor = new Color(0.145f, 0.165f, 0.231f, 1f);
    public Color textColor = new Color(0.929f, 0.937f, 0.961f, 1f);
    public Color mutedTextColor = new Color(0.604f, 0.639f, 0.698f, 1f);
    public Color enableColor = new Color(0.184f, 0.749f, 0.443f, 1f);
    public Color disableColor = new Color(0.804f, 0.298f, 0.322f, 1f);
    [Min(20f)] public float rowHeight = 62f;

    private class Section
    {
        public StaffRole role;
        public GameObject root;
        public GameObject body;
        public RectTransform chevron;
        public bool open;
    }

    private GameObject panelRoot;
    private Canvas canvas;
    private RectTransform contentRect;
    private TMP_Text subtitle;
    private readonly List<Section> sections = new List<Section>();
    private bool isOpen;
    private float nextCheck;
    private string lastSubtitle;
    private static Sprite roundedSprite;

    // ------------------------------------------------------------------ defaults

    private static List<StaffRole> DefaultRoles()
    {
        ChangeCosmeticButton.Slot face = ChangeCosmeticButton.Slot.Face;
        ChangeCosmeticButton.Slot rightHand = ChangeCosmeticButton.Slot.RightHand;
        ChangeCosmeticButton.Slot body = ChangeCosmeticButton.Slot.Body;

        // Cosmetic names (the second value in each entry) are copied exactly from your existing
        // menu buttons and world pickups, including their spelling.
        return new List<StaffRole>
        {
            new StaffRole("Owner", new Color(0.961f, 0.722f, 0.239f, 1f),
                new CosmeticEntry("Owner Sythe", "Owner", rightHand),
                new CosmeticEntry("Owner Tag", "Owner", body)),

            new StaffRole("Co Owner", new Color(1f, 0.478f, 0.349f, 1f),
                new CosmeticEntry("Doggo", "Doggo", body)),

            new StaffRole("Admin", new Color(0.898f, 0.282f, 0.302f, 1f),
                new CosmeticEntry("Admin Sythe", "Admin", rightHand),
                new CosmeticEntry("Admin Tag", "Admin", body),
                new CosmeticEntry("Phantom", "phantom", rightHand)),

            new StaffRole("Moderator", new Color(0.247f, 0.663f, 0.961f, 1f),
                new CosmeticEntry("Lobotomy", "Lobotomy", face),
                new CosmeticEntry("Abomination", "Abomination", face),
                new CosmeticEntry("Boogie man", "Boogey", face),
                new CosmeticEntry("Warper", "Warper", face),
                new CosmeticEntry("Stare", "stare", face),
                new CosmeticEntry("BoiledOne", "Boiled one", face),
                new CosmeticEntry("Mod Sythe", "Mod", rightHand),
                new CosmeticEntry("Sythe Boog", "Boogey", rightHand),
                new CosmeticEntry("Mod Tag", "Mod", body)),

            new StaffRole("NightGuard", new Color(0.486f, 0.361f, 1f, 1f),
                new CosmeticEntry("SkinWalker", "Skinwalker", face),
                new CosmeticEntry("Stalker", "Stalker", face),
                new CosmeticEntry("NG Sythe", "NightGaurd", rightHand),
                new CosmeticEntry("Tag NG", "Nightgaurd", body)),

            // No cosmetics found for this role in the scene yet. Add them in the Inspector.
            new StaffRole("Content", new Color(0.184f, 0.749f, 0.443f, 1f)),
        };
    }

    // ------------------------------------------------------------------ lifecycle

    private void Start()
    {
        isOpen = startOpen;
        Build();
    }

    private void OnDestroy()
    {
        if (panelRoot != null) Destroy(panelRoot);
    }

    private void Update()
    {
        if (panelRoot == null) return;
        if (Time.unscaledTime < nextCheck) return;
        nextCheck = Time.unscaledTime + 0.5f;
        Refresh();
    }

    /// <summary>Open or close the whole panel. Hook this to a button if you like.</summary>
    public void SetOpen(bool open)
    {
        isOpen = open;
        Refresh();
    }

    public void Toggle()
    {
        SetOpen(!isOpen);
    }

    // ------------------------------------------------------------------ build

    [ContextMenu("Rebuild UI (Play mode only)")]
    public void Build()
    {
        if (!Application.isPlaying)
        {
            Debug.Log("[StaffMenu] The panel is built when you press Play. Nothing is created in edit mode.");
            return;
        }

        if (panelRoot != null) Destroy(panelRoot);
        sections.Clear();

        panelRoot = new GameObject("Staff Menu Canvas", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
        panelRoot.transform.SetParent(transform, false);

        RectTransform rootRect = (RectTransform)panelRoot.transform;
        rootRect.sizeDelta = panelSize;
        rootRect.localScale = Vector3.one * worldScale;

        canvas = panelRoot.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = eventCamera != null ? eventCamera : Camera.main;

        // Background
        Image bg = MakeImage("Background", panelRoot.transform, panelColor);
        Stretch(bg.rectTransform, 0, 0, 0, 0);

        // Header
        RectTransform header = MakeRect("Header", panelRoot.transform);
        header.anchorMin = new Vector2(0f, 1f);
        header.anchorMax = new Vector2(1f, 1f);
        header.pivot = new Vector2(0.5f, 1f);
        header.sizeDelta = new Vector2(-48f, 78f);
        header.anchoredPosition = new Vector2(0f, -18f);

        TMP_Text title = MakeText("Title", header, "STAFF TOOLS", 34f, textColor, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
        title.rectTransform.anchorMin = new Vector2(0f, 0.48f);
        title.rectTransform.anchorMax = new Vector2(1f, 1f);
        title.rectTransform.offsetMin = Vector2.zero;
        title.rectTransform.offsetMax = Vector2.zero;

        subtitle = MakeText("Subtitle", header, "", 20f, mutedTextColor, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
        subtitle.enableAutoSizing = true;   // long role lists shrink to fit instead of wrapping onto the divider
        subtitle.fontSizeMin = 12f;
        subtitle.fontSizeMax = 20f;
        subtitle.rectTransform.anchorMin = new Vector2(0f, 0f);
        subtitle.rectTransform.anchorMax = new Vector2(1f, 0.48f);
        subtitle.rectTransform.offsetMin = Vector2.zero;
        subtitle.rectTransform.offsetMax = Vector2.zero;

        Image divider = MakeImage("Divider", header, rowColor);
        divider.sprite = null;
        divider.type = Image.Type.Simple;
        divider.rectTransform.anchorMin = new Vector2(0f, 0f);
        divider.rectTransform.anchorMax = new Vector2(1f, 0f);
        divider.rectTransform.pivot = new Vector2(0.5f, 0f);
        divider.rectTransform.sizeDelta = new Vector2(0f, 2f);
        divider.rectTransform.anchoredPosition = Vector2.zero;

        BuildScrollArea(panelRoot.transform);

        foreach (StaffRole role in roles)
        {
            if (role == null || string.IsNullOrEmpty(role.roleName)) continue;
            sections.Add(BuildSection(role, contentRect));
        }

        Refresh();
        LayoutRebuilder.ForceRebuildLayoutImmediate(contentRect);
    }

    private void BuildScrollArea(Transform parent)
    {
        // Scroll view root. The transparent image lets you drag the list from empty space.
        GameObject scrollGO = new GameObject("Scroll View", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
        scrollGO.transform.SetParent(parent, false);
        RectTransform scrollRect = (RectTransform)scrollGO.transform;
        scrollRect.anchorMin = Vector2.zero;
        scrollRect.anchorMax = Vector2.one;
        scrollRect.offsetMin = new Vector2(16f, 16f);
        scrollRect.offsetMax = new Vector2(-16f, -104f);
        Image scrollImage = scrollGO.GetComponent<Image>();
        scrollImage.color = new Color(0f, 0f, 0f, 0f);

        // Viewport
        GameObject viewportGO = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
        viewportGO.transform.SetParent(scrollGO.transform, false);
        RectTransform viewport = (RectTransform)viewportGO.transform;
        viewport.anchorMin = Vector2.zero;
        viewport.anchorMax = Vector2.one;
        viewport.offsetMin = Vector2.zero;
        viewport.offsetMax = new Vector2(-18f, 0f);   // room for the scrollbar

        // Content
        GameObject contentGO = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        contentGO.transform.SetParent(viewportGO.transform, false);
        contentRect = (RectTransform)contentGO.transform;
        contentRect.anchorMin = new Vector2(0f, 1f);
        contentRect.anchorMax = new Vector2(1f, 1f);
        contentRect.pivot = new Vector2(0.5f, 1f);
        contentRect.anchoredPosition = Vector2.zero;
        contentRect.sizeDelta = Vector2.zero;

        VerticalLayoutGroup list = contentGO.GetComponent<VerticalLayoutGroup>();
        list.spacing = 12f;
        list.padding = new RectOffset(0, 0, 4, 12);
        list.childAlignment = TextAnchor.UpperCenter;
        list.childControlWidth = true;
        list.childControlHeight = true;
        list.childForceExpandWidth = true;
        list.childForceExpandHeight = false;

        ContentSizeFitter fitter = contentGO.GetComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;

        // Scrollbar
        GameObject barGO = new GameObject("Scrollbar", typeof(RectTransform), typeof(Image), typeof(Scrollbar));
        barGO.transform.SetParent(scrollGO.transform, false);
        RectTransform barRect = (RectTransform)barGO.transform;
        barRect.anchorMin = new Vector2(1f, 0f);
        barRect.anchorMax = new Vector2(1f, 1f);
        barRect.pivot = new Vector2(1f, 0.5f);
        barRect.sizeDelta = new Vector2(10f, 0f);
        barRect.anchoredPosition = Vector2.zero;
        Image barImage = barGO.GetComponent<Image>();
        barImage.sprite = GetRoundedSprite();
        barImage.type = Image.Type.Sliced;
        barImage.color = rowColor;

        RectTransform slide = MakeRect("Sliding Area", barGO.transform);
        Stretch(slide, 0, 0, 0, 0);

        Image handle = MakeImage("Handle", slide, mutedTextColor);
        handle.rectTransform.sizeDelta = Vector2.zero;

        Scrollbar bar = barGO.GetComponent<Scrollbar>();
        bar.handleRect = handle.rectTransform;
        bar.targetGraphic = handle;
        bar.direction = Scrollbar.Direction.BottomToTop;

        ScrollRect scroll = scrollGO.GetComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = contentRect;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 40f;
        scroll.verticalScrollbar = bar;
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
    }

    private Section BuildSection(StaffRole role, Transform parent)
    {
        Section section = new Section { role = role, open = role.startOpen };

        // Card: header on top, body below.
        GameObject rootGO = new GameObject(role.roleName + " Section", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup));
        rootGO.transform.SetParent(parent, false);
        Image cardImage = rootGO.GetComponent<Image>();
        cardImage.sprite = GetRoundedSprite();
        cardImage.type = Image.Type.Sliced;
        cardImage.color = sectionColor;
        cardImage.raycastTarget = false;

        VerticalLayoutGroup card = rootGO.GetComponent<VerticalLayoutGroup>();
        card.spacing = 0f;
        card.padding = new RectOffset(0, 0, 0, 0);
        card.childControlWidth = true;
        card.childControlHeight = true;
        card.childForceExpandWidth = true;
        card.childForceExpandHeight = false;
        section.root = rootGO;

        // Header (clickable)
        GameObject headerGO = new GameObject("Header", typeof(RectTransform), typeof(Image), typeof(Button),
            typeof(HorizontalLayoutGroup), typeof(LayoutElement));
        headerGO.transform.SetParent(rootGO.transform, false);
        Image headerImage = headerGO.GetComponent<Image>();
        headerImage.sprite = GetRoundedSprite();
        headerImage.type = Image.Type.Sliced;
        headerImage.color = sectionColor;
        headerGO.GetComponent<LayoutElement>().preferredHeight = 62f;

        HorizontalLayoutGroup headerRow = headerGO.GetComponent<HorizontalLayoutGroup>();
        headerRow.padding = new RectOffset(14, 14, 10, 10);
        headerRow.spacing = 12f;
        headerRow.childAlignment = TextAnchor.MiddleLeft;
        headerRow.childControlWidth = true;
        headerRow.childControlHeight = true;
        headerRow.childForceExpandWidth = false;
        headerRow.childForceExpandHeight = true;

        Image accentBar = MakeImage("Accent", headerGO.transform, role.accent);
        accentBar.raycastTarget = false;
        LayoutElement accentLE = accentBar.gameObject.AddComponent<LayoutElement>();
        accentLE.preferredWidth = 6f;
        accentLE.minWidth = 6f;

        TMP_Text roleLabel = MakeText("Role", headerGO.transform, role.roleName, 28f, textColor, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
        roleLabel.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

        int count = role.cosmetics != null ? role.cosmetics.Count : 0;
        TMP_Text countLabel = MakeText("Count", headerGO.transform, count.ToString(), 22f, mutedTextColor, FontStyles.Normal, TextAlignmentOptions.MidlineRight);
        LayoutElement countLE = countLabel.gameObject.AddComponent<LayoutElement>();
        countLE.preferredWidth = 36f;

        TMP_Text chevron = MakeText("Chevron", headerGO.transform, ">", 30f, role.accent, FontStyles.Bold, TextAlignmentOptions.Center);
        LayoutElement chevLE = chevron.gameObject.AddComponent<LayoutElement>();
        chevLE.preferredWidth = 32f;
        section.chevron = chevron.rectTransform;

        // Body
        GameObject bodyGO = new GameObject("Body", typeof(RectTransform), typeof(VerticalLayoutGroup));
        bodyGO.transform.SetParent(rootGO.transform, false);
        VerticalLayoutGroup bodyList = bodyGO.GetComponent<VerticalLayoutGroup>();
        bodyList.spacing = 8f;
        bodyList.padding = new RectOffset(12, 12, 4, 14);
        bodyList.childControlWidth = true;
        bodyList.childControlHeight = true;
        bodyList.childForceExpandWidth = true;
        bodyList.childForceExpandHeight = false;
        section.body = bodyGO;

        if (count == 0)
        {
            TMP_Text empty = MakeText("Empty", bodyGO.transform, "No cosmetics added for this role yet.", 20f, mutedTextColor,
                FontStyles.Italic, TextAlignmentOptions.MidlineLeft);
            empty.gameObject.AddComponent<LayoutElement>().preferredHeight = 40f;
        }
        else
        {
            foreach (CosmeticEntry entry in role.cosmetics)
            {
                if (entry != null) BuildRow(entry, bodyGO.transform);
            }
        }

        headerGO.GetComponent<Button>().targetGraphic = headerImage;
        StyleButton(headerGO.GetComponent<Button>());
        headerGO.GetComponent<Button>().onClick.AddListener(() => SetSectionOpen(section, !section.open));

        ApplySectionState(section);
        return section;
    }

    private void BuildRow(CosmeticEntry entry, Transform parent)
    {
        GameObject rowGO = new GameObject(entry.label + " Row", typeof(RectTransform), typeof(Image),
            typeof(HorizontalLayoutGroup), typeof(LayoutElement));
        rowGO.transform.SetParent(parent, false);
        Image rowImage = rowGO.GetComponent<Image>();
        rowImage.sprite = GetRoundedSprite();
        rowImage.type = Image.Type.Sliced;
        rowImage.color = rowColor;
        rowImage.raycastTarget = false;
        rowGO.GetComponent<LayoutElement>().preferredHeight = rowHeight;

        HorizontalLayoutGroup row = rowGO.GetComponent<HorizontalLayoutGroup>();
        row.padding = new RectOffset(16, 10, 8, 8);
        row.spacing = 8f;
        row.childAlignment = TextAnchor.MiddleLeft;
        row.childControlWidth = true;
        row.childControlHeight = true;
        row.childForceExpandWidth = false;
        row.childForceExpandHeight = true;

        string muted = ColorUtility.ToHtmlStringRGB(mutedTextColor);
        string text = entry.label + "\n<size=68%><color=#" + muted + ">" + SlotName(entry.slot).ToUpperInvariant() + "</color></size>";
        TMP_Text nameLabel = MakeText("Name", rowGO.transform, text, 24f, textColor, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
        nameLabel.enableAutoSizing = true;
        nameLabel.fontSizeMin = 14f;
        nameLabel.fontSizeMax = 24f;
        nameLabel.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

        string cosmeticName = entry.cosmeticName;
        string slotName = entry.slot.ToString();

        MakeButton("Enable", rowGO.transform, "Enable", enableColor, 92f,
            () => MirrorVRManager.SetCosmetic(slotName, cosmeticName));
        MakeButton("Disable", rowGO.transform, "Disable", disableColor, 92f,
            () => MirrorVRManager.SetCosmetic(slotName, string.Empty));
    }

    // ------------------------------------------------------------------ behaviour

    private void SetSectionOpen(Section section, bool open)
    {
        section.open = open;
        ApplySectionState(section);
        if (contentRect != null) LayoutRebuilder.ForceRebuildLayoutImmediate(contentRect);
    }

    private static void ApplySectionState(Section section)
    {
        if (section.body != null) section.body.SetActive(section.open);
        if (section.chevron != null) section.chevron.localRotation = Quaternion.Euler(0f, 0f, section.open ? -90f : 0f);
    }

    private void Refresh()
    {
        if (panelRoot == null) return;

        bool anyRole = false;
        List<string> owned = new List<string>();
        foreach (Section section in sections)
        {
            bool has = HasRole(section.role.roleName);
            if (has)
            {
                anyRole = true;
                owned.Add(section.role.roleName);
            }
            if (section.root != null && section.root.activeSelf != has) section.root.SetActive(has);
        }

        if (subtitle != null)
        {
            string line = owned.Count > 0 ? string.Join("   •   ", owned) : "No staff roles on this account";
            if (line != lastSubtitle)
            {
                lastSubtitle = line;
                subtitle.text = line;
            }
        }

        if (canvas != null && canvas.worldCamera == null)
        {
            canvas.worldCamera = eventCamera != null ? eventCamera : Camera.main;
        }

        bool visible = isOpen && (anyRole || !hideWhenNoRole);
        if (panelRoot.activeSelf != visible) panelRoot.SetActive(visible);
    }

    private bool HasRole(string roleName)
    {
#if UNITY_EDITOR
        if (showAllRolesInEditor) return true;
#endif
        Playfablogin login = Playfablogin.instance;
        if (login == null || login.specialitems == null) return false;

        foreach (GameObject item in login.specialitems)
        {
            if (item != null && item.name == roleName && item.activeSelf) return true;
        }
        return false;
    }

    private static string SlotName(ChangeCosmeticButton.Slot slot)
    {
        switch (slot)
        {
            case ChangeCosmeticButton.Slot.LeftHand: return "Left hand";
            case ChangeCosmeticButton.Slot.RightHand: return "Right hand";
            default: return slot.ToString();
        }
    }

    // ------------------------------------------------------------------ ui helpers

    private static RectTransform MakeRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static void Stretch(RectTransform rect, float left, float right, float top, float bottom)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(left, bottom);
        rect.offsetMax = new Vector2(-right, -top);
    }

    private static Image MakeImage(string name, Transform parent, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        Image image = go.GetComponent<Image>();
        image.sprite = GetRoundedSprite();
        image.type = Image.Type.Sliced;
        image.color = color;
        return image;
    }

    private static TMP_Text MakeText(string name, Transform parent, string text, float size, Color color,
        FontStyles style, TextAlignmentOptions alignment)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = size;
        tmp.color = color;
        tmp.fontStyle = style;
        tmp.alignment = alignment;
        tmp.overflowMode = TextOverflowModes.Ellipsis;
        tmp.raycastTarget = false;
        return tmp;
    }

    private Button MakeButton(string name, Transform parent, string label, Color color, float width, Action onClick)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
        go.transform.SetParent(parent, false);

        Image image = go.GetComponent<Image>();
        image.sprite = GetRoundedSprite();
        image.type = Image.Type.Sliced;
        image.color = color;

        LayoutElement le = go.GetComponent<LayoutElement>();
        le.preferredWidth = width;
        le.minWidth = width;

        Button button = go.GetComponent<Button>();
        button.targetGraphic = image;
        StyleButton(button);
        button.onClick.AddListener(() => onClick());

        TMP_Text text = MakeText("Label", go.transform, label, 20f, Color.white, FontStyles.Bold, TextAlignmentOptions.Center);
        Stretch(text.rectTransform, 4, 4, 0, 0);
        return button;
    }

    /// <summary>Tint states multiply the image colour, so "normal" is slightly dim and "highlighted" is full strength.</summary>
    private static void StyleButton(Button button)
    {
        button.transition = Selectable.Transition.ColorTint;
        ColorBlock colors = button.colors;
        colors.normalColor = new Color(0.92f, 0.92f, 0.92f, 1f);
        colors.highlightedColor = Color.white;
        colors.selectedColor = new Color(0.92f, 0.92f, 0.92f, 1f);
        colors.pressedColor = new Color(0.68f, 0.68f, 0.68f, 1f);
        colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.6f);
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0.08f;
        button.colors = colors;
    }

    /// <summary>Rounded rectangle made at runtime, 9-sliced, so no sprite asset is needed.</summary>
    private static Sprite GetRoundedSprite()
    {
        if (roundedSprite != null) return roundedSprite;

        const int size = 64;
        const int radius = 20;

        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;

        Color32[] pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float px = x + 0.5f;
                float py = y + 0.5f;
                float cx = Mathf.Clamp(px, radius, size - radius);
                float cy = Mathf.Clamp(py, radius, size - radius);
                float distance = Mathf.Sqrt((px - cx) * (px - cx) + (py - cy) * (py - cy));
                float alpha = Mathf.Clamp01(radius - distance + 0.5f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
            }
        }
        texture.SetPixels32(pixels);
        texture.Apply();

        roundedSprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
        roundedSprite.name = "StaffMenu_Rounded";
        return roundedSprite;
    }
}
