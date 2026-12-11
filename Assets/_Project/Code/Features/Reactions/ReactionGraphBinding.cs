using System.Linq;
using UnityEngine;

namespace Memories.Gameplay.Reactions
{
    // Bindings for a graph invoked explicitly by a trigger or another graph through ReactionManager.
    [DisallowMultipleComponent]
    [AddComponentMenu("Memories/Reactions/Reaction Graph Binding")]
    public sealed class ReactionGraphBinding : MonoBehaviour
    {
        [SerializeField] private ReactionGraph graph;
        [SerializeField] private ReactionObjectBinding[] objectBindings = new ReactionObjectBinding[0];
        [SerializeField] private CustomReactionBinding[] customReactions = new CustomReactionBinding[0];
        private ReactionObjectBinding[] connectedObjects;
        public ReactionGraph Graph => graph;

        public void Initialize(ReactionManager manager, ReactionObjectBinding[] connectedObjects = null)
        {
            this.connectedObjects = connectedObjects;
            manager.RegisterGraph(this, graph, GetObjects(), customReactions);
        }

        internal void BindSource(ReactionManager manager, Object source, ReactionObjectBinding[] additionalObjects = null) =>
            manager.Bind(source, graph, additionalObjects == null ? GetObjects() : GetObjects().Concat(additionalObjects).ToArray(), customReactions);

        private ReactionObjectBinding[] GetObjects() => connectedObjects == null
            ? objectBindings : objectBindings.Concat(connectedObjects).ToArray();
    }
}
