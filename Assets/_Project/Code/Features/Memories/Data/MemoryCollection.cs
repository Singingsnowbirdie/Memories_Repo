using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Memories.Gameplay.Memories
{
    public sealed class MemoryCollection
    {
        public event Action<string> Collected;
        public sealed class FoundMemory
        {
            public string Id { get; }
            public MemoryGraph Graph { get; }
            public string Title => Graph.DisplayTitle;
            public Texture2D Cover => Graph.nodes.OfType<MemoryFrameNode>().FirstOrDefault()?.Image;
            public FoundMemory(string id, MemoryGraph graph) { Id = id; Graph = graph; }
        }
        [Serializable]
        internal sealed class SavedMemory { public string id; public string graphKey; }
        [Serializable]
        private sealed class SaveData { public int version = 1; public List<SavedMemory> memories = new List<SavedMemory>(); }

        private readonly HashSet<string> collected = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<FoundMemory> memories = new List<FoundMemory>();
        private readonly GameSaveService save;
        private readonly Dictionary<string, MemoryGraph> graphs = new Dictionary<string, MemoryGraph>(StringComparer.Ordinal);

        public IReadOnlyList<FoundMemory> Memories => memories.AsReadOnly();

        public MemoryCollection(IEnumerable<MemoryCatalog.Entry> catalog, GameSaveService save)
        {
            this.save = save;
            if (catalog != null)
                foreach (MemoryCatalog.Entry entry in catalog)
                    if (entry?.graph != null && !string.IsNullOrWhiteSpace(entry.key)) graphs[entry.key] = entry.graph;
            foreach (SavedMemory entry in save.Memories)
            {
                collected.Add(entry.id);
                if (!string.IsNullOrEmpty(entry.graphKey) && graphs.TryGetValue(entry.graphKey, out MemoryGraph graph))
                    memories.Add(new FoundMemory(entry.id, graph));
            }
        }

        public bool Contains(string id) => collected.Contains(id);
        public bool Collect(string id, MemoryGraph graph = null)
        {
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("Memory ID is required.", nameof(id));
            bool added = collected.Add(id);
            SavedMemory entry = save.Memories.Find(item => item.id == id);
            if (entry == null) { entry = new SavedMemory { id = id }; save.Memories.Add(entry); }
            string previousKey = entry.graphKey;
            if (graph != null)
            {
                entry.graphKey = graphs.FirstOrDefault(pair => pair.Value == graph).Key;
                if (!memories.Any(item => item.Id == id)) memories.Add(new FoundMemory(id, graph));
            }
            if (added || previousKey != entry.graphKey) save.MarkDirty();
            if (added) Collected?.Invoke(id);
            return added;
        }
    }
}
