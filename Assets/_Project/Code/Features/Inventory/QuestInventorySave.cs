using System;
using System.Collections.Generic;

namespace Memories.Gameplay.Interaction
{
    public sealed class QuestInventorySave : IDisposable
    {
        [Serializable]
        internal sealed class SavedInventory
        {
            public List<string> ids = new List<string>();
            public List<string> consumedIds = new List<string>();
        }

        private readonly QuestInventory inventory;
        private readonly GameSaveService save;
        private readonly List<string> unresolved = new List<string>();

        public QuestInventorySave(QuestInventory inventory, IEnumerable<QuestItem> catalog, GameSaveService save)
        {
            this.inventory = inventory;
            this.save = save;
            Dictionary<string, QuestItem> itemsById = new Dictionary<string, QuestItem>(StringComparer.Ordinal);
            foreach (QuestItem item in catalog)
                if (item != null && item.IsValid) itemsById[item.Id] = item;
            foreach (string id in save.Inventory.consumedIds) inventory.RestoreConsumed(id);
            foreach (string id in save.Inventory.ids)
            {
                if (itemsById.TryGetValue(id, out QuestItem item)) inventory.TryAdd(item);
                else if (!unresolved.Contains(id)) unresolved.Add(id);
            }
            inventory.Changed += Capture;
        }

        public void Capture()
        {
            SavedInventory saved = save.Inventory;
            saved.ids.Clear();
            saved.consumedIds.Clear();
            foreach (QuestItem item in inventory.Items) saved.ids.Add(item.Id);
            foreach (string id in inventory.ConsumedIds) saved.consumedIds.Add(id);
            foreach (string id in unresolved)
                if (!saved.ids.Contains(id)) saved.ids.Add(id);
            save.MarkDirty();
        }

        public void Dispose() => inventory.Changed -= Capture;
    }
}
