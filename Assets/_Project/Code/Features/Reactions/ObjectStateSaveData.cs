using System;
using System.Collections.Generic;

namespace Memories.Gameplay.Reactions
{
    [Serializable]
    internal sealed class ObjectStateSaveData
    {
        public List<ObjectStateSaveEntry> entries = new List<ObjectStateSaveEntry>();
    }
}
