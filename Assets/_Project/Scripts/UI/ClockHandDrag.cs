using System;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>Lets the mouse turn the hands of <see cref="ClockDialUI"/>: near the middle the hour hand, farther out the minute hand.</summary>
public class ClockHandDrag : MonoBehaviour, IPointerDownHandler, IDragHandler
{
    /// <summary>Called with "the hour hand" and the angle in degrees, clockwise from twelve.</summary>
    public Action<bool, float> Dragged;
    public float InnerRadius = 140f;

    private bool _hour;

    public void OnPointerDown(PointerEventData e)
    {
        if (!At(e, out Vector2 p)) return;
        _hour = p.magnitude < InnerRadius;
        Turn(p);
    }

    public void OnDrag(PointerEventData e)
    {
        if (At(e, out Vector2 p)) Turn(p);
    }

    private void Turn(Vector2 p)
    {
        if (p.sqrMagnitude < 100f) return;   // on the pin there is no direction
        Dragged?.Invoke(_hour, Mathf.Repeat(Mathf.Atan2(p.x, p.y) * Mathf.Rad2Deg, 360f));
    }

    private bool At(PointerEventData e, out Vector2 p) =>
        RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, e.position, e.pressEventCamera, out p);
}
