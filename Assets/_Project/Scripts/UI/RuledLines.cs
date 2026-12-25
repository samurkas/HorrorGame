using UnityEngine;
using UnityEngine.UI;

/// <summary>The ruling of a notebook page: thin lines a fixed distance apart, laid under the writing's own baselines.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public class RuledLines : MaskableGraphic
{
    private const float Thickness = 1.4f;

    private float _through;   // the height of one of the lines, from the top of this rect (negative)
    private float _pitch;

    public void Rule(float through, float pitch)
    {
        _through = through;
        _pitch = pitch;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (_pitch < 4f) return;
        Rect r = GetPixelAdjustedRect();
        float y = r.yMax + _through;
        while (y + _pitch < r.yMax) y += _pitch;
        int n = 0;
        for (; y > r.yMin; y -= _pitch, n += 4)
        {
            vh.AddVert(new Vector3(r.xMin, y - Thickness), color, Vector4.zero);
            vh.AddVert(new Vector3(r.xMin, y), color, Vector4.zero);
            vh.AddVert(new Vector3(r.xMax, y), color, Vector4.zero);
            vh.AddVert(new Vector3(r.xMax, y - Thickness), color, Vector4.zero);
            vh.AddTriangle(n, n + 1, n + 2);
            vh.AddTriangle(n + 2, n + 3, n);
        }
    }
}
