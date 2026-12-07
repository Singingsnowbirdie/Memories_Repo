using UnityEngine;
using UnityEngine.UI;

namespace Memories.Gameplay.UI
{
    // A simple house silhouette, rendered by the calibration camera through the same brightness pass as the game.
    public sealed class BrightnessCalibrationGraphic : Graphic
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = GetPixelAdjustedRect();
            Vector2[] points =
            {
                new Vector2(0.15f, 0), new Vector2(0.85f, 0),
                new Vector2(0.85f, 0.6f), new Vector2(0.15f, 0.6f),
                new Vector2(0, 0.55f), new Vector2(1, 0.55f), new Vector2(0.5f, 1)
            };
            foreach (Vector2 point in points)
                mesh.AddVert(new Vector3(rect.xMin + point.x * rect.width, rect.yMin + point.y * rect.height), color, Vector2.zero);
            mesh.AddTriangle(0, 1, 2);
            mesh.AddTriangle(2, 3, 0);
            mesh.AddTriangle(4, 5, 6);
        }
    }
}
