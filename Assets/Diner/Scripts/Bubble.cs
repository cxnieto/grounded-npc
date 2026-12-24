using UnityEngine;
using UnityEngine.UI;

/// What somebody says, over their head.
public class Bubble
{
    const float Width = 460f;
    readonly Transform speaker;
    readonly RectTransform root, box;
    readonly Text text;
    float left;

    public Bubble(Ui ui, Transform speaker)
    {
        this.speaker = speaker;
        root = ui.Box(ui.Root, "Bubble", Vector2.zero, Vector2.zero, new Vector2(Width, 100f));
        root.pivot = new Vector2(0.5f, 0f);
        root.SetAsFirstSibling();
        box = ui.Fill(root, Ui.Middle, Vector2.zero, new Vector2(Width, 100f), Ui.Paper).rectTransform;
        text = ui.Label(box, "", 26, Ui.Middle, Vector2.zero, Ui.Ink, false, TextAnchor.MiddleCenter, Width - 40f);
        text.supportRichText = false;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        root.gameObject.SetActive(false);
    }

    public void Say(string line, float seconds)
    {
        text.text = line;
        left = seconds;
    }

    public void Tick(bool thinking, float right)
    {
        left -= Time.deltaTime;
        if (thinking) text.text = new string('.', 1 + (int)(Time.time * 3f) % 3);
        bool on = thinking || left > 0f;
        if (root.gameObject.activeSelf != on) root.gameObject.SetActive(on);
        if (!on) return;
        float wide = Mathf.Min(Width, text.preferredWidth + 48f);
        text.rectTransform.sizeDelta = new Vector2(wide - 40f, text.rectTransform.sizeDelta.y);
        float high = text.preferredHeight + 30f;
        text.rectTransform.sizeDelta = new Vector2(wide - 40f, high);
        root.sizeDelta = box.sizeDelta = new Vector2(wide, high);
        Vector3 at = Camera.main.WorldToScreenPoint(speaker.position + Vector3.up * 2.35f);
        float scale = root.lossyScale.x;
        root.position = new Vector3(Mathf.Clamp(at.x, wide * 0.5f * scale + 10f, Screen.width - right * scale - wide * 0.5f * scale - 10f), Mathf.Min(at.y, Screen.height - high * scale - 10f), 0f);
    }
}
