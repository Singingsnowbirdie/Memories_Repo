using UnityEngine;
using UnityEngine.UI;

namespace Memories.Gameplay.UI
{
    public sealed class MainMenuShade : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect area = rectTransform.rect;
            Color clear = new Color(color.r, color.g, color.b, 0f);
            mesh.AddVert(new Vector2(area.xMin, area.yMin), color, Vector2.zero);
            mesh.AddVert(new Vector2(area.xMin, area.yMax), color, Vector2.zero);
            mesh.AddVert(new Vector2(area.xMax, area.yMax), clear, Vector2.zero);
            mesh.AddVert(new Vector2(area.xMax, area.yMin), clear, Vector2.zero);
            mesh.AddTriangle(0, 1, 2);
            mesh.AddTriangle(0, 2, 3);
        }
    }
}
