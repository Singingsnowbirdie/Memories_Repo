using UnityEngine;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Memories.Gameplay.Reactions
{
    public abstract class CustomReaction : MonoBehaviour
    {
        public abstract void Execute();
        public virtual UniTask ExecuteAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Execute();
            return UniTask.CompletedTask;
        }

        public static bool TryFind(Object owner, out CustomReaction reaction)
        {
            reaction = null;
            if (!(owner is Component component)) return false;
            foreach (CustomReaction candidate in component.GetComponents<CustomReaction>())
            {
                if (!candidate.isActiveAndEnabled) continue;
                if (reaction != null) { reaction = null; return false; }
                reaction = candidate;
            }
            return reaction != null;
        }
    }
}
