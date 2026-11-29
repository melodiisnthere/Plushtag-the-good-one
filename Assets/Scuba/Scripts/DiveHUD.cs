using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Head-locked world-space HUD: oxygen, health, depth, mangos, trash and chests, plus pop-up messages.
/// Add it to the player's camera (the builder does this). It builds its own UI when you press Play.
/// </summary>
public class DiveHUD : MonoBehaviour
{
    public Vector3 hudOffset = new Vector3(0f, -0.30f, 0.9f);
    public Vector3 toastOffset = new Vector3(0f, 0.22f, 1.0f);
    public float worldScale = 0.0006f;

    private RectTransform oxygenFill, healthFill, progressFill;
    private TextMeshProUGUI info, toastText;
    private GameObject progressRoot;
    private float toastTimer;
    private DiveManager hookedManager;

    private void Start()
    {
        if (!Application.isPlaying) return;
        BuildHud();
        BuildToast();
    }

    private void OnDestroy()
    {
        if (hookedManager != null) hookedManager.ToastRaised -= ShowToast;
    }

    private void Update()
    {
        DiveManager m = DiveManager.Instance;
        if (m == null || info == null) return;

        if (hookedManager != m)
        {
            hookedManager = m;
            m.ToastRaised += ShowToast;
        }

        DiverStats s = m.diverStats;
        if (s != null)
        {
            SetFill(oxygenFill, s.Oxygen / s.maxOxygen);
            SetFill(healthFill, s.Health / s.maxHealth);
            info.text = "Depth " + Mathf.RoundToInt(s.Depth) + " m   |   Light " + (s.IsLightOn ? "on" : "off")
                + "\nMangos " + MangoWallet.Balance + "  (+" + m.PendingMangos + " pending)"
                + "\nTrash " + m.TrashCleaned + "/" + m.TrashTotal + "   Chests " + m.ChestsOpened + "/" + m.ChestsTotal;
        }

        bool holding = m.InteractProgress > 0.02f;
        progressRoot.SetActive(holding);
        if (holding) SetFill(progressFill, m.InteractProgress);

        if (toastTimer > 0f)
        {
            toastTimer -= Time.deltaTime;
            if (toastTimer <= 0f) toastText.text = "";
        }
    }

    private void ShowToast(string message)
    {
        if (toastText == null) return;
        toastText.text = message;
        toastTimer = 3.5f;
    }

    // ------------------------------------------------------------------ building

    private Canvas MakeCanvas(string name, Vector3 offset, Vector2 size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(transform, false);
        go.transform.localPosition = offset;
        go.transform.localScale = Vector3.one * worldScale;
        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        go.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 6f;
        ((RectTransform)go.transform).sizeDelta = size;
        return canvas;
    }

    private void BuildHud()
    {
        Canvas canvas = MakeCanvas("Dive HUD", hudOffset, new Vector2(520f, 200f));
        Transform root = canvas.transform;

        Image bg = NewImage("Back", root, new Color(0f, 0.05f, 0.1f, 0.55f));
        Stretch(bg.rectTransform);

        oxygenFill = NewBar(root, "Oxygen", new Vector2(0f, 80f), new Color(0.3f, 0.8f, 1f), "O2");
        healthFill = NewBar(root, "Health", new Vector2(0f, 48f), new Color(1f, 0.35f, 0.35f), "HP");

        info = NewText("Info", root, "", 22, TextAlignmentOptions.TopLeft);
        info.rectTransform.anchorMin = new Vector2(0f, 0f);
        info.rectTransform.anchorMax = new Vector2(1f, 0f);
        info.rectTransform.pivot = new Vector2(0f, 0f);
        info.rectTransform.anchoredPosition = new Vector2(20f, 10f);
        info.rectTransform.sizeDelta = new Vector2(-40f, 90f);
    }

    private void BuildToast()
    {
        Canvas canvas = MakeCanvas("Dive Toast", toastOffset, new Vector2(900f, 120f));
        toastText = NewText("Toast", canvas.transform, "", 40, TextAlignmentOptions.Center);
        Stretch(toastText.rectTransform);
        toastText.fontStyle = FontStyles.Bold;

        // Hold-to-open progress ring replaced with a bar under the toast.
        progressRoot = new GameObject("Progress", typeof(RectTransform));
        progressRoot.transform.SetParent(canvas.transform, false);
        RectTransform pr = (RectTransform)progressRoot.transform;
        pr.anchorMin = new Vector2(0.25f, 0f);
        pr.anchorMax = new Vector2(0.75f, 0f);
        pr.pivot = new Vector2(0.5f, 1f);
        pr.anchoredPosition = new Vector2(0f, -4f);
        pr.sizeDelta = new Vector2(0f, 18f);
        Image back = NewImage("Back", pr, new Color(0f, 0f, 0f, 0.6f));
        Stretch(back.rectTransform);
        Image fill = NewImage("Fill", pr, new Color(1f, 0.85f, 0.2f));
        progressFill = fill.rectTransform;
        progressRoot.SetActive(false);
    }

    private RectTransform NewBar(Transform parent, string name, Vector2 pos, Color color, string label)
    {
        GameObject holder = new GameObject(name, typeof(RectTransform));
        holder.transform.SetParent(parent, false);
        RectTransform hr = (RectTransform)holder.transform;
        hr.anchorMin = new Vector2(0f, 0f);
        hr.anchorMax = new Vector2(1f, 0f);
        hr.pivot = new Vector2(0.5f, 0f);
        hr.anchoredPosition = pos + new Vector2(0f, 20f);
        hr.sizeDelta = new Vector2(-100f, 24f);

        Image back = NewImage("Back", hr, new Color(0f, 0f, 0f, 0.6f));
        Stretch(back.rectTransform);
        Image fill = NewImage("Fill", hr, color);

        TextMeshProUGUI tag = NewText("Label", hr, label, 20, TextAlignmentOptions.MidlineRight);
        tag.rectTransform.anchorMin = new Vector2(0f, 0f);
        tag.rectTransform.anchorMax = new Vector2(0f, 1f);
        tag.rectTransform.pivot = new Vector2(1f, 0.5f);
        tag.rectTransform.anchoredPosition = new Vector2(-8f, 0f);
        tag.rectTransform.sizeDelta = new Vector2(60f, 0f);

        return fill.rectTransform;
    }

    private static void SetFill(RectTransform fill, float value)
    {
        if (fill == null) return;
        fill.anchorMin = Vector2.zero;
        fill.anchorMax = new Vector2(Mathf.Clamp01(value), 1f);
        fill.offsetMin = Vector2.zero;
        fill.offsetMax = Vector2.zero;
    }

    private static Image NewImage(string name, Transform parent, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        Image image = go.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static TextMeshProUGUI NewText(string name, Transform parent, string content, float size, TextAlignmentOptions align)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
        text.text = content;
        text.fontSize = size;
        text.alignment = align;
        text.color = Color.white;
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
