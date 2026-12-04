using System.Collections.Generic;
using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using Object = UnityEngine.Object;
#if UNITY_EDITOR
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
#endif

namespace Memories.Bootstrap
{
    internal static class SegmentAssetPreparation
    {
        private static int budgetUsers;
        private static UnityEngine.ThreadPriority previousPriority;

        public static IDisposable UseLoadingBudget()
        {
            if (budgetUsers++ == 0)
            {
                previousPriority = Application.backgroundLoadingPriority;
                Application.backgroundLoadingPriority = UnityEngine.ThreadPriority.Low;
            }
            return new BudgetLease();
        }

        private sealed class BudgetLease : IDisposable
        {
            private bool released;
            public void Dispose()
            {
                if (released) return;
                released = true;
                if (--budgetUsers == 0) Application.backgroundLoadingPriority = previousPriority;
            }
        }

        // Player scene data is streamed by Unity. In the Editor, cold AssetDatabase
        // dependencies can otherwise be resolved synchronously in one scene-load frame.
        public static async UniTask<List<Object>> PrepareAsync(string scenePath, CancellationToken token)
        {
            List<Object> retained = new List<Object>();
#if UNITY_EDITOR
            await UniTask.NextFrame(cancellationToken: token);
            using IDisposable budget = UseLoadingBudget();
            // Read only serialized references off-thread. Unity's object APIs stay on
            // the main thread; native async operations stream their dependencies.
            // Let the file job return to the main thread before observing cancellation,
            // so disposing the loading budget never touches Unity from a worker thread.
            List<(string Guid, long LocalId)> references = await UniTask.RunOnThreadPool(
                () => ReadReferences(scenePath));
            token.ThrowIfCancellationRequested();
            Dictionary<string, long> prefabRoots = new Dictionary<string, long>();
            HashSet<(string Path, long LocalId)> scheduled = new HashSet<(string Path, long LocalId)>();
            double sliceStarted = Time.realtimeSinceStartupAsDouble;
            foreach ((string Guid, long LocalId) reference in references)
            {
                token.ThrowIfCancellationRequested();
                string path = AssetDatabase.GUIDToAssetPath(reference.Guid);
                if (string.IsNullOrEmpty(path) || path.EndsWith(".cs") || path.EndsWith(".unity")) continue;
                long localId = reference.LocalId;
                if (path.EndsWith(".prefab"))
                {
                    // Scene overrides can reference inherited or obsolete component
                    // IDs. Prepare the prefab root, never those individual targets.
                    if (!prefabRoots.TryGetValue(path, out localId))
                    {
                        localId = await UniTask.RunOnThreadPool(() => PrefabRootId(path));
                        prefabRoots.Add(path, localId);
                    }
                }
                token.ThrowIfCancellationRequested();
                if (!scheduled.Add((path, localId))) continue;
                AssetDatabaseLoadOperation operation = AssetDatabase.LoadObjectAsync(path, localId);
                operation.priority = -1;
                await UniTask.WaitUntil(() => operation.isDone, cancellationToken: token, cancelImmediately: true);
                if (operation.LoadedObject != null) retained.Add(operation.LoadedObject);
                if (Time.realtimeSinceStartupAsDouble - sliceStarted < .002) continue;
                await UniTask.NextFrame(cancellationToken: token);
                sliceStarted = Time.realtimeSinceStartupAsDouble;
            }
#else
            await UniTask.NextFrame(cancellationToken: token);
#endif
            return retained;
        }

#if UNITY_EDITOR
        private static List<(string Guid, long LocalId)> ReadReferences(string path)
        {
            HashSet<(string Guid, long LocalId)> references = new HashSet<(string Guid, long LocalId)>();
            foreach (Match match in Regex.Matches(File.ReadAllText(path, System.Text.Encoding.UTF8),
                @"\{fileID: (-?\d+), guid: ([0-9a-f]{32}), type: \d+\}"))
                references.Add((match.Groups[2].Value, long.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)));
            return new List<(string Guid, long LocalId)>(references);
        }

        private static long PrefabRootId(string path)
        {
            string content = File.ReadAllText(path, System.Text.Encoding.UTF8);
            foreach (Match transform in Regex.Matches(content,
                @"(?ms)^--- !u!(?:4|224) &-?\d+[^\r\n]*\r?\n.*?(?=^---|\z)"))
            {
                if (!Regex.IsMatch(transform.Value, @"(?m)^  m_Father: \{fileID: 0\}\r?$")) continue;
                Match root = Regex.Match(transform.Value, @"(?m)^  m_GameObject: \{fileID: (-?\d+)\}");
                if (root.Success) return long.Parse(root.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
            }
            // Variants can inherit their entire root from another prefab.
            return 100100000;
        }
#endif
    }
}
