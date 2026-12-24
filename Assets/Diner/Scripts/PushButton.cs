using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class PushButton : Button
{
    [System.NonSerialized] public Text label;
    public float Grow { get; set; } = 1.05f;
    Image border;
    Color rest;
    bool lit;

    public void Set(Image borderImage, Image fill)
    {
        border = borderImage;
        rest = border.color;
        fill.raycastTarget = true;
        targetGraphic = fill;
        var c = colors;
        c.highlightedColor = c.selectedColor = Color.white;
        c.pressedColor = new Color(0.82f, 0.82f, 0.82f);
        c.disabledColor = new Color(0.5f, 0.5f, 0.55f);
        c.fadeDuration = 0.05f;
        colors = c;
    }

    public override void OnPointerEnter(PointerEventData e)
    {
        base.OnPointerEnter(e);
        if (IsInteractable() && EventSystem.current) EventSystem.current.SetSelectedGameObject(gameObject);
    }

    public override void OnSelect(BaseEventData e)
    {
        base.OnSelect(e);
        lit = true;
    }

    public override void OnDeselect(BaseEventData e)
    {
        base.OnDeselect(e);
        lit = false;
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        lit = false;
        transform.localScale = Vector3.one;
    }

    void Update()
    {
        if (!border) return;
        border.color = lit && IsInteractable() ? Ui.Mustard : rest;
        transform.localScale = Vector3.one * Mathf.Lerp(transform.localScale.x, lit ? Grow : 1f, Time.unscaledDeltaTime * 16f);
    }
}
