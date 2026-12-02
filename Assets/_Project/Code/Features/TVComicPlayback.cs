using UnityEngine;

namespace Memories.Gameplay
{
    [RequireComponent(typeof(Renderer))]
    public sealed class TVComicPlayback : MonoBehaviour
    {
        private static readonly int StartTime = Shader.PropertyToID("_StartTime");
        private void OnEnable()
        {
            Renderer screen = GetComponent<Renderer>();
            MaterialPropertyBlock properties = new MaterialPropertyBlock();
            screen.GetPropertyBlock(properties);
            properties.SetFloat(StartTime, Time.time);
            screen.SetPropertyBlock(properties);
        }
    }
}
