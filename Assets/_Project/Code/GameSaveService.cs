using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Memories.Gameplay.Interaction;
using Memories.Gameplay.Memories;
using Memories.Gameplay.Reactions;
using UnityEngine;

namespace Memories.Gameplay
{
    // Один снимок на сессию. Игровые действия изменяют данные сразу, запись объединяется в конце кадра.
    public sealed class GameSaveService
    {
        [Serializable]
        private sealed class Progress
        {
            public string location = "";
            public int checkpoint = -1;
            public bool storyPanelShown;
            public QuestInventorySave.SavedInventory inventory = new QuestInventorySave.SavedInventory();
            public List<CustomVariableStore.Entry> variables = new List<CustomVariableStore.Entry>();
            public ObjectStateSaveData objects = new ObjectStateSaveData();
            public List<MemoryCollection.SavedMemory> memories = new List<MemoryCollection.SavedMemory>();
            public int version;
        }

        private const int Version = 1;
        private readonly string directory, primary, backup, temporary;
        private Progress data = new Progress { version = Version };
        private bool dirty, stopped, recovered, writeFailed, deferred;

        public static string DefaultDirectory => Path.Combine(Application.persistentDataPath, "Saves");
        public string Location => data.location;
        public int Checkpoint => data.checkpoint;
        public bool StoryPanelShown => data.storyPanelShown;
        internal QuestInventorySave.SavedInventory Inventory => data.inventory;
        internal List<CustomVariableStore.Entry> Variables => data.variables;
        internal List<ObjectStateSaveEntry> Objects => data.objects.entries;
        internal List<MemoryCollection.SavedMemory> Memories => data.memories;

        // Без каталога данные остаются только в памяти (запуск открытой сцены из редактора).
        public GameSaveService(string directory = null, bool newCheckpoint = false)
        {
            this.directory = directory;
            if (directory == null) return;
            if (string.IsNullOrWhiteSpace(directory)) throw new ArgumentException(nameof(directory));
            primary = Path.Combine(directory, "progress.json");
            backup = Path.Combine(directory, "progress.backup.json");
            temporary = Path.Combine(directory, "progress.tmp");
            deferred = newCheckpoint;
            if (newCheckpoint) return;

            try
            {
                if (TryRead(primary, out Progress current)) data = current;
                else if (TryRead(backup, out Progress previous))
                {
                    data = previous;
                    recovered = true;
                    Debug.LogWarning("Загружена резервная копия прогресса: " + backup);
                }
                else if (File.Exists(primary) || File.Exists(backup))
                    DisableSaving("Нет читаемой копии прогресса.");
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is NotSupportedException)
            {
                DisableSaving(error.Message);
            }
        }

        private static bool TryRead(string path, out Progress result)
        {
            result = null;
            if (!File.Exists(path)) return false;
            string json = File.ReadAllText(path, Encoding.UTF8);
            try
            {
                // Unity создаёт пустой список и при отсутствии поля. FromJsonOverwrite заменяет
                // контрольные записи даже для [], но оставляет их при пропуске раздела.
                Progress value = new Progress { checkpoint = int.MinValue, location = "\0" };
                value.inventory.ids.Add("");
                value.inventory.consumedIds.Add("");
                value.variables.Add(null);
                value.objects.entries.Add(null);
                value.memories.Add(null);
                JsonUtility.FromJsonOverwrite(json, value);
                if (value.version == 0) return false;
                if (value.version != Version) throw new NotSupportedException("Неизвестная версия сохранения: " + value.version);
                if (value.location == null || value.location == "\0" || value.checkpoint < -1 || value.inventory?.ids == null || value.inventory.consumedIds == null ||
                    value.variables == null || value.objects?.entries == null || value.memories == null) return false;
                HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
                foreach (string id in value.inventory.consumedIds)
                    if (string.IsNullOrWhiteSpace(id) || !ids.Add(id)) return false;
                foreach (string id in value.inventory.ids)
                    if (string.IsNullOrWhiteSpace(id) || !ids.Add(id)) return false;
                ids.Clear();
                foreach (ObjectStateSaveEntry entry in value.objects.entries)
                {
                    if (entry == null || string.IsNullOrEmpty(entry.id) || !ids.Add(entry.id) || string.IsNullOrEmpty(entry.state)) return false;
                    ObjectStateSnapshot snapshot = new ObjectStateSnapshot();
                    snapshot.parts.Add(null);
                    JsonUtility.FromJsonOverwrite(entry.state, snapshot);
                    if (snapshot.parts == null || snapshot.parts.Exists(part => part == null || string.IsNullOrEmpty(part.key))) return false;
                }
                ids.Clear();
                foreach (CustomVariableStore.Entry entry in value.variables)
                    if (entry == null || string.IsNullOrEmpty(entry.id) || !ids.Add(entry.id)) return false;
                ids.Clear();
                foreach (MemoryCollection.SavedMemory entry in value.memories)
                    if (entry == null || string.IsNullOrWhiteSpace(entry.id) || !ids.Add(entry.id)) return false;
                result = value;
                return true;
            }
            catch (ArgumentException) { return false; }
        }

        // Новая сессия до первой контрольной точки начинает с чистого состояния в памяти.
        public void BeginIntro()
        {
            data = new Progress { version = Version };
        }

        public void DisableSaving(string reason)
        {
            stopped = true;
            Debug.LogError(reason + " Автосохранение отключено. Файлы сохранены в " + directory);
        }

        internal void MarkDirty()
        {
            if (stopped || directory == null) return;
            dirty = true;
            writeFailed = false;
        }

        public void MarkStoryPanelShown()
        {
            if (data.storyPanelShown) return;
            data.storyPanelShown = true;
            MarkDirty();
        }

        public void SetLocation(string scenePath, int checkpoint = -1)
        {
            if (string.IsNullOrWhiteSpace(scenePath)) throw new ArgumentException(nameof(scenePath));
            if (data.location == scenePath && data.checkpoint == checkpoint) return;
            data.location = scenePath;
            data.checkpoint = checkpoint;
            deferred = false;
            MarkDirty();
        }

        internal void FlushPending()
        {
            if (dirty && !writeFailed) Flush();
        }

        public void Flush()
        {
            if (!dirty || stopped || deferred) return;
            try
            {
                Directory.CreateDirectory(directory);
                string json = JsonUtility.ToJson(data);
                File.WriteAllText(temporary, json, new UTF8Encoding(false));
                if (!string.Equals(File.ReadAllText(temporary, Encoding.UTF8), json, StringComparison.Ordinal))
                    throw new IOException("Не удалось проверить временный файл прогресса.");

                // После восстановления не заменяем исправную копию повреждённым оригиналом.
                if (!File.Exists(primary)) File.Move(temporary, primary);
                else
                {
#if UNITY_WEBGL && !UNITY_EDITOR
                    if (!recovered) File.Copy(primary, backup, true);
                    File.Delete(primary);
                    File.Move(temporary, primary);
#else
                    File.Replace(temporary, primary, recovered ? null : backup);
#endif
                }
                SyncFileSystem();
                recovered = dirty = writeFailed = false;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is NotSupportedException)
            {
                if (!writeFailed) Debug.LogError("Не удалось записать прогресс: " + error.Message);
                writeFailed = true;
            }
        }

        // Только явный перезапуск. Поздние вызовы из завершающейся сессии не должны вернуть старые данные.
        public void StopAndClear()
        {
            stopped = true;
            Clear(directory ?? DefaultDirectory);
        }

        public static void Clear(string directory)
        {
            if (!Directory.Exists(directory)) return;
            File.Delete(Path.Combine(directory, "progress.tmp"));
            File.Delete(Path.Combine(directory, "progress.backup.json"));
            File.Delete(Path.Combine(directory, "progress.json"));
            SyncFileSystem();
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")]
        private static extern void JS_FileSystem_Sync();
#endif
        private static void SyncFileSystem()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            JS_FileSystem_Sync();
#endif
        }
    }
}
