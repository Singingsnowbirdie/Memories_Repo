using System;
using System.Collections.Generic;

namespace Memories.Gameplay.Reactions
{
    [Serializable]
    internal sealed class ObjectStateSnapshot
    {
        public bool active;
        public bool interactionEnabled;
        public List<ObjectStatePart> parts = new List<ObjectStatePart>();
    }
}
