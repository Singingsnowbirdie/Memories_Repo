#if MEMORIES_PARK_BENCHMARK && !UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Memories.Gameplay.Diagnostics
{
    public sealed class ParkBenchmarkRecorder : MonoBehaviour
    {
        [Serializable]
        private sealed class DeviceInfo
        {
            public string startedUtc, unity, operatingSystem, cpu, gpu, graphicsApi, quality, logDirectory;
            public int cpuThreads, ramMB, vramMB, width, height, vSync;
            public bool developmentBuild, frameTimingEnabled;
            public string[] counters;
            public bool[] counterAvailable;
        }

        [Serializable]
        private sealed class Results
        {
            public string updatedUtc, status;
            public int measuredFrames, over16ms, over33ms, over50ms;
            public double measuredSeconds, averageFps, averageMs, medianMs, p95Ms, p99Ms, maxMs;
            public double warmupSeconds = 10;
        }

        private readonly string[] counterNames = { "Main Thread", "Render Thread", "Batches Count", "SetPass Calls Count", "Triangles Count", "Shadow Casters Count", "GC Allocated In Frame", "Total Used Memory" };
        private readonly List<ProfilerRecorder> counters = new List<ProfilerRecorder>();
        private readonly List<double> frameTimes = new List<double>(32768);
        private readonly FrameTiming[] timing = new FrameTiming[1];
        private readonly StringBuilder row = new StringBuilder(512);
        private StreamWriter frames, events;
        private string directory;
        private Camera view;
        private double parkStarted = -1, nextFlush, nextSummary;
        private bool stopped;
        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Initialize()
        {
            GameObject root = new GameObject("Park benchmark statistics");
            DontDestroyOnLoad(root);
            root.AddComponent<ParkBenchmarkRecorder>();
        }

        private void Awake()
        {
            try
            {
                directory = Path.Combine(Application.persistentDataPath, "PerformanceLogs", DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff", Invariant));
                Directory.CreateDirectory(directory);
                frames = new StreamWriter(Path.Combine(directory, "frames.csv"), false, new UTF8Encoding(false), 65536);
                events = new StreamWriter(Path.Combine(directory, "events.csv"), false, new UTF8Encoding(false));
                frames.WriteLine("frame,realtime_s,frame_ms,focused,in_park,width,height,quality,main_thread_ns,render_thread_ns,batches,setpass,triangles,shadow_casters,gc_alloc_bytes,total_used_bytes,timing_cpu_ms,timing_gpu_ms,timing_timestamp,camera_x,camera_y,camera_z");
                events.WriteLine("realtime_s,event");
                bool[] available = new bool[counterNames.Length];
                for (int i = 0; i < counterNames.Length; i++)
                {
                    ProfilerCategory category = i < 2 ? ProfilerCategory.Internal : i < 6 ? ProfilerCategory.Render : ProfilerCategory.Memory;
                    ProfilerRecorder recorder = ProfilerRecorder.StartNew(category, counterNames[i], 1);
                    counters.Add(recorder);
                    available[i] = recorder.Valid;
                }
                DeviceInfo info = new DeviceInfo
                {
                    startedUtc = DateTime.UtcNow.ToString("O"), unity = Application.unityVersion,
                    operatingSystem = SystemInfo.operatingSystem, cpu = SystemInfo.processorType,
                    cpuThreads = SystemInfo.processorCount, gpu = SystemInfo.graphicsDeviceName,
                    graphicsApi = SystemInfo.graphicsDeviceType.ToString(), ramMB = SystemInfo.systemMemorySize,
                    vramMB = SystemInfo.graphicsMemorySize, width = Screen.width, height = Screen.height,
                    quality = QualitySettings.names[QualitySettings.GetQualityLevel()], vSync = QualitySettings.vSyncCount,
                    developmentBuild = Debug.isDebugBuild, frameTimingEnabled = FrameTimingManager.IsFeatureEnabled(),
                    logDirectory = directory, counters = counterNames, counterAvailable = available
                };
                File.WriteAllText(Path.Combine(directory, "device.json"), JsonUtility.ToJson(info, true), Encoding.UTF8);
                SceneManager.sceneLoaded += OnSceneLoaded;
                Event("capture_started");
                Debug.Log("Park benchmark statistics: " + directory);
                enabled = true;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                Stop("write_error");
                enabled = false;
            }
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            Event("scene_loaded:" + scene.name);
            if (scene.path == "Assets/_Project/Locations/Park.unity" && parkStarted < 0)
            {
                parkStarted = Time.realtimeSinceStartupAsDouble;
                view = Camera.main;
            }
        }

        private void LateUpdate()
        {
            if (stopped || frames == null) return;
            try
            {
                double now = Time.realtimeSinceStartupAsDouble;
                bool inPark = parkStarted >= 0;
                double milliseconds = Time.unscaledDeltaTime * 1000.0;
                if (inPark && Application.isFocused && now - parkStarted >= 10) frameTimes.Add(milliseconds);
                row.Clear();
                row.Append(Time.frameCount).Append(',').Append(now.ToString("F6", Invariant)).Append(',').Append(milliseconds.ToString("F4", Invariant));
                row.Append(',').Append(Application.isFocused ? 1 : 0).Append(',').Append(inPark ? 1 : 0);
                row.Append(',').Append(Screen.width).Append(',').Append(Screen.height).Append(',').Append(QualitySettings.GetQualityLevel());
                foreach (ProfilerRecorder counter in counters)
                {
                    row.Append(',');
                    if (counter.Valid && counter.Count > 0) row.Append(counter.LastValue);
                }
                FrameTimingManager.CaptureFrameTimings();
                uint timingCount = FrameTimingManager.GetLatestTimings(1, timing);
                if (timingCount > 0)
                {
                    row.Append(',');
                    if (timing[0].cpuFrameTime > 0) row.Append(timing[0].cpuFrameTime.ToString("F4", Invariant));
                    row.Append(',');
                    if (timing[0].gpuFrameTime > 0) row.Append(timing[0].gpuFrameTime.ToString("F4", Invariant));
                    row.Append(',').Append(timing[0].frameStartTimestamp);
                }
                else row.Append(",,,");
                if (view == null && inPark) view = Camera.main;
                if (view != null)
                {
                    Vector3 position = view.transform.position;
                    row.Append(',').Append(position.x.ToString("F3", Invariant)).Append(',').Append(position.y.ToString("F3", Invariant)).Append(',').Append(position.z.ToString("F3", Invariant));
                }
                else row.Append(",,,");
                frames.WriteLine(row.ToString());
                if (now >= nextFlush) { frames.Flush(); events.Flush(); nextFlush = now + 1; }
                if (now >= nextSummary) { WriteSummary("running"); nextSummary = now + 10; }
            }
            catch (Exception exception) { Debug.LogException(exception); Stop("write_error"); enabled = false; }
        }

        private void Event(string label)
        {
            if (events != null) events.WriteLine(Time.realtimeSinceStartupAsDouble.ToString("F6", Invariant) + "," + label);
        }
        private void OnApplicationFocus(bool focused) { Event(focused ? "focus_gained" : "focus_lost"); }
        private void OnApplicationPause(bool paused) { Event(paused ? "application_paused" : "application_resumed"); }
        private void OnApplicationQuit() { Stop("completed"); }
        private void OnDestroy() { Stop("destroyed"); }
        private void Stop(string status)
        {
            if (stopped) return;
            stopped = true;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            try { Event("capture_stopped:" + status); if (directory != null) WriteSummary(status); }
            catch (Exception exception) { Debug.LogException(exception); }
            finally
            {
                frames?.Dispose(); events?.Dispose(); frames = null; events = null;
                foreach (ProfilerRecorder counter in counters) counter.Dispose();
                counters.Clear();
            }
        }
        private void WriteSummary(string status)
        {
            Results result = new Results { updatedUtc = DateTime.UtcNow.ToString("O"), status = status, measuredFrames = frameTimes.Count };
            if (frameTimes.Count > 0)
            {
                double[] sorted = frameTimes.ToArray();
                Array.Sort(sorted);
                double sum = 0;
                foreach (double value in sorted)
                {
                    sum += value;
                    if (value > 1000.0 / 60) result.over16ms++;
                    if (value > 1000.0 / 30) result.over33ms++;
                    if (value > 50) result.over50ms++;
                }
                result.measuredSeconds = sum / 1000;
                result.averageMs = sum / sorted.Length;
                result.averageFps = 1000 / result.averageMs;
                result.medianMs = sorted[(int)((sorted.Length - 1) * .5)];
                result.p95Ms = sorted[(int)((sorted.Length - 1) * .95)];
                result.p99Ms = sorted[(int)((sorted.Length - 1) * .99)];
                result.maxMs = sorted[sorted.Length - 1];
            }
            File.WriteAllText(Path.Combine(directory, "summary.json"), JsonUtility.ToJson(result, true), Encoding.UTF8);
        }
    }
}
#endif
