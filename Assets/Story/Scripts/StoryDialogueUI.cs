using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;

/// <summary>
/// Dialogue box, objective hint and banner for story mode. Put it on the player's camera (builder does it).
/// Press right A / right trigger (or Space / click in the editor) to skip the typing and go to the next line.
/// </summary>
public class StoryDialogueUI : MonoBehaviour
{
    public Vector3 dialogueOffset = new Vector3(0f, -0.22f, 1.0f);
    public Vector3 hintOffset = new Vector3(-0.38f, 0.30f, 1.0f);
    public Vector3 bannerOffset = new Vector3(0f, 0.18f, 1.1f);
    public float worldScale = 0.0006f;
    public float charsPerSecond = 45f;

    private GameObject dialogueRoot, hintRoot, bannerRoot;
    private TextMeshProUGUI speakerText, bodyText, hintText, bannerText;
    private string[] lines;
    private int lineIndex;
    private Action onDone;
    private bool typing, skipRequested, lastPressed, active;
    private Coroutine typingRoutine, bannerRoutine;

    private void Awake()
    {
        if (!Application.isPlaying) return;
        dialogueRoot = BuildPanel("Dialogue", dialogueOffset, new Vector2(1000f, 260f), out speakerText, out bodyText, true);
        hintRoot = BuildPanel("Objective", hintOffset, new Vector2(520f, 90f), out _, out hintText, false);
        bannerRoot = BuildPanel("Banner", bannerOffset, new Vector2(1000f, 120f), out _, out bannerText, false);
        bannerText.fontSize = 44;
        bannerText.alignment = TextAlignmentOptions.Center;
        dialogueRoot.SetActive(false);
        hintRoot.SetActive(false);
        bannerRoot.SetActive(false);
    }

    private void Update()
    {
        bool pressed = ReadAdvance();
        bool edge = pressed && !lastPressed;
        lastPressed = pressed;

        if (!active || !edge) return;

        if (typing) skipRequested = true;
        else NextLine();
    }

    private static bool ReadAdvance()
    {
        bool pressed = false;
        InputDevice right = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        if (right.isValid)
        {
            if (right.TryGetFeatureValue(CommonUsages.primaryButton, out bool a) && a) pressed = true;
            if (right.TryGetFeatureValue(CommonUsages.triggerButton, out bool t) && t) pressed = true;
        }
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKey(KeyCode.Space) || Input.GetMouseButton(0)) pressed = true;
#endif
        return pressed;
    }

    // ------------------------------------------------------------------ public

    public void Show(string speaker, string[] newLines, Action done)
    {
        lines = newLines;
        lineIndex = -1;
        onDone = done;
        active = true;
        speakerText.text = speaker;
        dialogueRoot.SetActive(true);
        NextLine();
    }

    public void SetObjective(string hint)
    {
        if (hintRoot == null) return;
        hintRoot.SetActive(!string.IsNullOrEmpty(hint));
        hintText.text = hint;
    }

    public void ShowBanner(string message)
    {
        if (bannerRoot == null) return;
        if (bannerRoutine != null) StopCoroutine(bannerRoutine);
        bannerRoutine = StartCoroutine(BannerRoutine(message));
    }

    // ------------------------------------------------------------------ internals

    private void NextLine()
    {
        lineIndex++;
        if (lines == null || lineIndex >= lines.Length)
        {
            active = false;
            dialogueRoot.SetActive(false);
            Action cb = onDone;
            onDone = null;
            if (cb != null) cb();
            return;
        }

        if (typingRoutine != null) StopCoroutine(typingRoutine);
        typingRoutine = StartCoroutine(Type(lines[lineIndex]));
    }

    private IEnumerator Type(string text)
    {
        typing = true;
        skipRequested = false;
        bodyText.text = text;
        bodyText.maxVisibleCharacters = 0;
        bodyText.ForceMeshUpdate();

        int total = bodyText.textInfo.characterCount;
        float shown = 0f;
        while (shown < total && !skipRequested)
        {
            shown += charsPerSecond * Time.deltaTime;
            bodyText.maxVisibleCharacters = Mathf.FloorToInt(shown);
            yield return null;
        }

        bodyText.maxVisibleCharacters = 99999;
        typing = false;
    }

    private IEnumerator BannerRoutine(string message)
    {
        bannerText.text = message;
        bannerRoot.SetActive(true);
        yield return new WaitForSeconds(3.5f);
        bannerRoot.SetActive(false);
    }

    private GameObject BuildPanel(string name, Vector3 offset, Vector2 size, out TextMeshProUGUI title, out TextMeshProUGUI body, bool hasTitle)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(transform, false);
        go.transform.localPosition = offset;
        go.transform.localScale = Vector3.one * worldScale;
        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        go.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 6f;
        ((RectTransform)go.transform).sizeDelta = size;

        Image bg = new GameObject("Back", typeof(RectTransform)).AddComponent<Image>();
        bg.transform.SetParent(go.transform, false);
        bg.color = new Color(0.04f, 0.05f, 0.09f, 0.88f);
        bg.raycastTarget = false;
        Stretch(bg.rectTransform);

        title = null;
        if (hasTitle)
        {
            title = MakeText("Speaker", go.transform, 34, FontStyles.Bold, TextAlignmentOptions.TopLeft);
            title.color = new Color(1f, 0.85f, 0.35f);
            title.rectTransform.anchorMin = new Vector2(0f, 1f);
            title.rectTransform.anchorMax = new Vector2(1f, 1f);
            title.rectTransform.pivot = new Vector2(0.5f, 1f);
            title.rectTransform.anchoredPosition = new Vector2(0f, -14f);
            title.rectTransform.sizeDelta = new Vector2(-60f, 44f);
        }

        body = MakeText("Text", go.transform, hasTitle ? 32 : 26, FontStyles.Normal, TextAlignmentOptions.TopLeft);
        body.rectTransform.anchorMin = Vector2.zero;
        body.rectTransform.anchorMax = Vector2.one;
        body.rectTransform.offsetMin = new Vector2(30f, 14f);
        body.rectTransform.offsetMax = new Vector2(-30f, hasTitle ? -62f : -10f);
        if (!hasTitle) body.alignment = TextAlignmentOptions.MidlineLeft;
        return go;
    }

    private static TextMeshProUGUI MakeText(string name, Transform parent, float size, FontStyles style, TextAlignmentOptions align)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        t.fontSize = size;
        t.fontStyle = style;
        t.alignment = align;
        t.color = Color.white;
        t.raycastTarget = false;
        return t;
    }

    private static void Stretch(RectTransform r)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;
    }
}
