using System.Collections.Generic;
using Memories.Gameplay.UI;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;

namespace Memories.Editor
{
    [CustomEditor(typeof(AudioZone))]
    public sealed class AudioZoneEditor : UnityEditor.Editor
    {
        private readonly BoxBoundsHandle bounds = new BoxBoundsHandle();
        private static readonly GUIContent PanLabel = new GUIContent("Панорама (Л / П)",
            "−1 — левый канал, 0 — центр, +1 — правый канал. Для фиксированной панорамы используйте 2D (Spatial Blend = 0).");
        private bool effects;
        private bool editBounds = true;

        private void OnEnable()
        {
            SerializedProperty layers = serializedObject.FindProperty("layers");
            if (layers.arraySize == 1) layers.GetArrayElementAtIndex(0).isExpanded = true;
        }

        [MenuItem("GameObject/Memories/Аудиозона", false, 10)]
        private static void Create(MenuCommand command)
        {
            GameObject parent = command.context as GameObject;
            GameObject obj = new GameObject("Аудиозона");
            GameObjectUtility.SetParentAndAlign(obj, parent);
            if (parent == null && SceneView.lastActiveSceneView != null)
                obj.transform.position = SceneView.lastActiveSceneView.pivot;
            obj.AddComponent<AudioZone>();
            GameObjectUtility.EnsureUniqueNameForSibling(obj);
            Undo.RegisterCreatedObjectUndo(obj, "Создать аудиозону");
            Selection.activeGameObject = obj;
        }

        private SerializedProperty Field(string key, string label)
        {
            SerializedProperty property = serializedObject.FindProperty(key);
            EditorGUILayout.PropertyField(property, new GUIContent(label));
            return property;
        }

        public override void OnInspectorGUI()
        {
            AudioZone zone = (AudioZone)target;
            serializedObject.Update();
            using (new EditorGUILayout.HorizontalScope())
            {
                editBounds = GUILayout.Toggle(editBounds, "Изменить границы", "Button");
                using (new EditorGUI.DisabledScope(!CanListen(zone)))
                    if (GUILayout.Button("Слушать зону")) AudioSourcePreviewWindow.Listen(zone);
                if (GUILayout.Button("Стоп", GUILayout.Width(54))) AudioSourcePreviewWindow.StopPreview();
            }
            if (EditorUtility.audioMasterMute)
                EditorGUILayout.HelpBox("Звук редактора отключён (Mute Audio).", MessageType.Info);
            Field("color", "Цвет зоны");
            Field("center", "Центр");
            Field("size", "Размер");
            Field("transition", "Переход снаружи, м");
            Field("fadeIn", "Появление, с");
            Field("fadeOut", "Затухание, с");
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Сведение", EditorStyles.boldLabel);
            Field("volume", "Громкость зоны");
            if (Field("output", "Группа микшера").objectReferenceValue == null)
                EditorGUILayout.HelpBox("Группа не выбрана. Для окружения используйте MainAudioMixer / Ambience.", MessageType.Warning);
            Field("priority", "Приоритет");
            SerializedProperty blend = Field("blend", "При пересечении");
            if (blend.enumValueIndex == (int)AudioZone.Blend.Duck)
                Field("lowerVolume", "Оставить от фона");
            if (blend.enumValueIndex != 0)
                EditorGUILayout.HelpBox("Влияет только на аудиозоны с меньшим приоритетом.", MessageType.None);

            EditorGUILayout.Space();
            SerializedProperty layers = serializedObject.FindProperty("layers");
            EditorGUILayout.LabelField("Звуковые слои  ·  " + layers.arraySize, EditorStyles.boldLabel);
            for (int i = 0; i < layers.arraySize; i++)
            {
                SerializedProperty item = layers.GetArrayElementAtIndex(i);
                if (item.FindPropertyRelative("playback").enumValueIndex != (int)AudioZone.Playback.RandomSet) continue;
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    EditorGUILayout.LabelField("Случайные наборы", EditorStyles.boldLabel);
                    EditorGUILayout.HelpBox("Слои с одним номером звучат вместе. После окончания самого длинного звука и паузы зона выбирает следующий набор.", MessageType.None);
                    if (!Field("setsWithoutPause", "Без паузы").boolValue)
                        Field("setInterval", "Пауза, от / до, с");
                    Field("avoidRepeatSet", "Не повторять набор");
                }
                break;
            }
            for (int i = 0; i < layers.arraySize; i++)
            {
                SerializedProperty layer = layers.GetArrayElementAtIndex(i);
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        layer.isExpanded = EditorGUI.Foldout(GUILayoutUtility.GetRect(16, 18, GUILayout.Width(16)), layer.isExpanded, GUIContent.none, true);
                        SerializedProperty enabled = layer.FindPropertyRelative("enabled");
                        enabled.boolValue = GUILayout.Toggle(enabled.boolValue, GUIContent.none, GUILayout.Width(17));
                        EditorGUILayout.PropertyField(layer.FindPropertyRelative("title"), GUIContent.none, GUILayout.MinWidth(65));
                        if (layer.FindPropertyRelative("playback").enumValueIndex == (int)AudioZone.Playback.RandomSet)
                            GUILayout.Label("№ " + layer.FindPropertyRelative("setNumber").intValue, EditorStyles.miniLabel, GUILayout.ExpandWidth(false));
                        using (new EditorGUI.DisabledScope(!CanListen(zone) || !enabled.boolValue))
                            if (GUILayout.Button(new GUIContent("▶", "Слушать только этот слой без привязки к камере"), GUILayout.Width(32)))
                                AudioSourcePreviewWindow.Listen(zone, i);
                        if (GUILayout.Button(new GUIContent("Копия", "Дублировать слой"), GUILayout.Width(52)))
                        {
                            DuplicateLayer(layers, i);
                            break;
                        }
                        if (GUILayout.Button(new GUIContent("×", "Удалить слой"), GUILayout.Width(25)))
                        {
                            layers.DeleteArrayElementAtIndex(i);
                            break;
                        }
                    }
                    if (layer.isExpanded) DrawLayer(layer);
                }
            }
            if (GUILayout.Button("+ Добавить слой"))
            {
                int index = layers.arraySize;
                layers.arraySize++;
                SerializedProperty added = layers.GetArrayElementAtIndex(index);
                added.boxedValue = new AudioZone.Layer();
                added.isExpanded = true;
            }

            effects = EditorGUILayout.Foldout(effects, "Эффекты зоны", true);
            if (effects)
            {
                if (Field("echo", "Эхо").boolValue)
                {
                    Field("echoDelay", "Задержка, мс");
                    Field("echoDecay", "Повтор");
                    Field("echoDryMix", "Dry Mix");
                    Field("echoWetMix", "Wet Mix");
                }
                DrawReverb();
                if (Field("lowPass", "Фильтр низких частот").boolValue) Field("cutoff", "Частота среза, Гц");
                if (Field("highPass", "Фильтр высоких частот").boolValue) Field("highPassCutoff", "Частота среза, Гц");
                if (Field("chorus", "Хорус").boolValue)
                {
                    Field("chorusDryMix", "Исходный сигнал");
                    Field("chorusWetMix1", "Голос 1");
                    Field("chorusWetMix2", "Голос 2");
                    Field("chorusWetMix3", "Голос 3");
                    Field("chorusDelay", "Задержка, мс");
                    Field("chorusRate", "Частота модуляции, Гц");
                    Field("chorusDepth", "Глубина модуляции");
                }
                EditorGUILayout.HelpBox("В WebGL эти фильтры отключены.", MessageType.Info);
            }
            if (serializedObject.ApplyModifiedProperties()) SceneView.RepaintAll();
        }

        private void DrawReverb()
        {
            SerializedProperty preset = Field("reverb", "Реверберация");
            AudioReverbPreset selected = (AudioReverbPreset)preset.intValue;
            if (selected == AudioReverbPreset.Off) return;

            SerializedProperty settings = serializedObject.FindProperty("customReverb");
            using (new EditorGUI.IndentLevelScope())
            {
                if (selected != AudioReverbPreset.User)
                {
                    if (GUILayout.Button(new GUIContent("Взять за основу",
                        "Скопировать пресет в User, заменив ручные настройки этой зоны.")))
                    {
                        settings.boxedValue = ReadPreset(selected);
                        preset.intValue = (int)AudioReverbPreset.User;
                    }
                    return;
                }

                void Slider(string key, string label) =>
                    EditorGUILayout.PropertyField(settings.FindPropertyRelative(key), new GUIContent(label));

                Slider("dryLevel", "Прямой сигнал, мБ");
                Slider("room", "Уровень комнаты, мБ");
                Slider("roomHF", "Высокие частоты, мБ");
                Slider("roomLF", "Низкие частоты, мБ");
                Slider("decayTime", "Время затухания, с");
                Slider("decayHFRatio", "Затухание ВЧ / НЧ");
                Slider("reflectionsLevel", "Ранние отражения, мБ");
                Slider("reflectionsDelay", "Задержка отражений, с");
                Slider("reverbLevel", "Поздний отклик, мБ");
                Slider("reverbDelay", "Задержка отклика, с");
                Slider("hfReference", "Опорная частота ВЧ, Гц");
                Slider("lfReference", "Опорная частота НЧ, Гц");
                Slider("diffusion", "Диффузия, %");
                Slider("density", "Плотность, %");
            }
        }

        private static AudioZone.ReverbSettings ReadPreset(AudioReverbPreset preset)
        {
            GameObject temporary = new GameObject("AudioZone Reverb") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                temporary.AddComponent<AudioSource>().playOnAwake = false;
                AudioReverbFilter filter = temporary.AddComponent<AudioReverbFilter>();
                filter.reverbPreset = preset;
                return new AudioZone.ReverbSettings
                {
                    dryLevel = filter.dryLevel,
                    room = filter.room,
                    roomHF = filter.roomHF,
                    roomLF = filter.roomLF,
                    decayTime = filter.decayTime,
                    decayHFRatio = filter.decayHFRatio,
                    reflectionsLevel = filter.reflectionsLevel,
                    reflectionsDelay = filter.reflectionsDelay,
                    reverbLevel = filter.reverbLevel,
                    reverbDelay = filter.reverbDelay,
                    hfReference = filter.hfReference,
                    lfReference = filter.lfReference,
                    diffusion = filter.diffusion,
                    density = filter.density
                };
            }
            finally
            {
                Object.DestroyImmediate(temporary);
            }
        }

        private static void DuplicateLayer(SerializedProperty layers, int index)
        {
            AudioZone.Layer original = (AudioZone.Layer)layers.GetArrayElementAtIndex(index).boxedValue;
            layers.InsertArrayElementAtIndex(index + 1);
            SerializedProperty copy = layers.GetArrayElementAtIndex(index + 1);
            copy.boxedValue = original;
            copy.FindPropertyRelative("title").stringValue = original.title + " (копия)";
            copy.isExpanded = true;
        }

        private static bool CanListen(AudioZone zone) => !EditorApplication.isPlayingOrWillChangePlaymode &&
            !EditorUtility.audioMasterMute && zone.isActiveAndEnabled && !EditorUtility.IsPersistent(zone);

        private static void DrawLayer(SerializedProperty layer)
        {
            SerializedProperty mode = layer.FindPropertyRelative("playback");
            EditorGUILayout.PropertyField(mode, new GUIContent("Режим"));
            if (mode.enumValueIndex == (int)AudioZone.Playback.Sequential)
                EditorGUILayout.PropertyField(layer.FindPropertyRelative("repeatSequence"), new GUIContent("Повторять"));
            if (mode.enumValueIndex == (int)AudioZone.Playback.RandomSet)
                EditorGUILayout.PropertyField(layer.FindPropertyRelative("setNumber"), new GUIContent("Номер набора"));
            if (mode.enumValueIndex == (int)AudioZone.Playback.Random)
            {
                EditorGUILayout.HelpBox("Один случайный клип за раз. Пауза начинается после окончания звука.", MessageType.None);
                SerializedProperty withoutPause = layer.FindPropertyRelative("withoutPause");
                EditorGUILayout.PropertyField(withoutPause, new GUIContent("Без паузы"));
                if (!withoutPause.boolValue)
                    EditorGUILayout.PropertyField(layer.FindPropertyRelative("interval"), new GUIContent("Пауза, от / до, с"));
            }
            if (mode.enumValueIndex == (int)AudioZone.Playback.Random || mode.enumValueIndex == (int)AudioZone.Playback.RandomSet)
            {
                EditorGUILayout.PropertyField(layer.FindPropertyRelative("avoidRepeat"), new GUIContent("Не повторять клип"));
                EditorGUILayout.PropertyField(layer.FindPropertyRelative("volumeRange"),
                    new GUIContent("Множитель громкости", "От / до. Умножает громкость выбранного клипа или слоя. 1 оставляет её без изменений."));
            }
            SerializedProperty clips = layer.FindPropertyRelative("clips");
            SerializedProperty settings = layer.FindPropertyRelative("clipSettings");
            EditorGUILayout.LabelField("Клипы  ·  " + clips.arraySize, EditorStyles.boldLabel);
            for (int i = 0; i < clips.arraySize; i++)
            {
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    SerializedProperty clip = clips.GetArrayElementAtIndex(i);
                    SerializedProperty entry = i < settings.arraySize ? settings.GetArrayElementAtIndex(i) : null;
                    SerializedProperty individual = entry?.FindPropertyRelative("individual");
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUILayout.PropertyField(clip, GUIContent.none, GUILayout.MinWidth(50));
                        using (new EditorGUI.DisabledScope(i == 0))
                            if (GUILayout.Button("↑", GUILayout.Width(23)))
                            {
                                EnsureSlots(layer, settings, clips.arraySize);
                                clips.MoveArrayElement(i, i - 1);
                                settings.MoveArrayElement(i, i - 1);
                                break;
                            }
                        using (new EditorGUI.DisabledScope(i == clips.arraySize - 1))
                            if (GUILayout.Button("↓", GUILayout.Width(23)))
                            {
                                EnsureSlots(layer, settings, clips.arraySize);
                                clips.MoveArrayElement(i, i + 1);
                                settings.MoveArrayElement(i, i + 1);
                                break;
                            }
                        if (GUILayout.Button("×", GUILayout.Width(23)))
                        {
                            clip.objectReferenceValue = null;
                            clips.DeleteArrayElementAtIndex(i);
                            if (entry != null) settings.DeleteArrayElementAtIndex(i);
                            break;
                        }
                    }
                    if (mode.enumValueIndex == (int)AudioZone.Playback.Sequential)
                    {
                        SerializedProperty delay = entry?.FindPropertyRelative("sequenceDelay");
                        GUIContent label = new GUIContent("Задержка, с", "Пауза перед каждым воспроизведением этого клипа.");
                        if (delay != null) EditorGUILayout.PropertyField(delay, label);
                        else
                        {
                            float seconds = EditorGUILayout.FloatField(label, 0f);
                            if (seconds > 0)
                            {
                                EnsureSlots(layer, settings, i + 1);
                                settings.GetArrayElementAtIndex(i).FindPropertyRelative("sequenceDelay").floatValue = seconds;
                            }
                        }
                    }
                    bool active = individual != null && individual.boolValue;
                    if (EditorGUILayout.ToggleLeft("Свои настройки клипа", active) != active)
                    {
                        EnsureSlots(layer, settings, i + 1);
                        entry = settings.GetArrayElementAtIndex(i);
                        entry.FindPropertyRelative("individual").boolValue = !active;
                        entry.isExpanded = !active;
                        active = !active;
                    }
                    if (active)
                    {
                        entry.isExpanded = EditorGUILayout.Foldout(entry.isExpanded, "Звук и расстояние", true);
                        if (entry.isExpanded) DrawClipSettings(entry);
                    }
                }
            }
            if (GUILayout.Button("+ Добавить клип"))
            {
                clips.arraySize++;
                clips.GetArrayElementAtIndex(clips.arraySize - 1).objectReferenceValue = null;
            }
            Rect drop = GUILayoutUtility.GetRect(0, 30, GUILayout.ExpandWidth(true));
            GUI.Box(drop, "Перетащите сюда один или несколько клипов", EditorStyles.helpBox);
            Event current = Event.current;
            if (drop.Contains(current.mousePosition) &&
                (current.type == EventType.DragUpdated || current.type == EventType.DragPerform))
            {
                bool accepted = false;
                foreach (Object asset in DragAndDrop.objectReferences)
                {
                    if (!(asset is AudioClip clip)) continue;
                    accepted = true;
                    if (current.type != EventType.DragPerform) continue;
                    int slot = 0;
                    while (slot < clips.arraySize && clips.GetArrayElementAtIndex(slot).objectReferenceValue != null) slot++;
                    if (slot == clips.arraySize) clips.arraySize++;
                    clips.GetArrayElementAtIndex(slot).objectReferenceValue = clip;
                    clips.isExpanded = true;
                }
                DragAndDrop.visualMode = accepted ? DragAndDropVisualMode.Copy : DragAndDropVisualMode.Rejected;
                if (accepted && current.type == EventType.DragPerform) DragAndDrop.AcceptDrag();
                current.Use();
            }
            if (mode.enumValueIndex == 0 && clips.arraySize > 1)
                EditorGUILayout.HelpBox("При входе случайно выбирается один клип для цикла.", MessageType.None);
            EditorGUILayout.LabelField("Для клипов без своих настроек", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(layer.FindPropertyRelative("volume"), new GUIContent("Громкость"));
            EditorGUILayout.PropertyField(layer.FindPropertyRelative("pitch"), new GUIContent("Pitch, от / до"));
            EditorGUILayout.PropertyField(layer.FindPropertyRelative("panStereo"), PanLabel);
            SerializedProperty spatial = layer.FindPropertyRelative("spatial");
            EditorGUILayout.PropertyField(spatial, new GUIContent("3D-звук"));
            if (spatial.boolValue)
            {
                EditorGUILayout.PropertyField(layer.FindPropertyRelative("anchor"), new GUIContent("Источник", "По умолчанию в центре зоны"));
                EditorGUILayout.PropertyField(layer.FindPropertyRelative("minDistance"), new GUIContent("Полная громкость, м"));
                EditorGUILayout.PropertyField(layer.FindPropertyRelative("maxDistance"), new GUIContent("Дальность, м"));
            }
        }

        private static void EnsureSlots(SerializedProperty layer, SerializedProperty settings, int count)
        {
            while (settings.arraySize < count)
            {
                int index = settings.arraySize++;
                settings.GetArrayElementAtIndex(index).boxedValue = new AudioZone.ClipSettings
                {
                    volume = layer.FindPropertyRelative("volume").floatValue,
                    pitch = layer.FindPropertyRelative("pitch").vector2Value,
                    panStereo = layer.FindPropertyRelative("panStereo").floatValue,
                    spatialBlend = layer.FindPropertyRelative("spatial").boolValue ? 1 : 0,
                    anchor = layer.FindPropertyRelative("anchor").objectReferenceValue as Transform,
                    minDistance = layer.FindPropertyRelative("minDistance").floatValue,
                    maxDistance = layer.FindPropertyRelative("maxDistance").floatValue
                };
            }
        }

        private static void DrawClipSettings(SerializedProperty entry)
        {
            SerializedProperty Draw(string key, string label)
            {
                SerializedProperty value = entry.FindPropertyRelative(key);
                EditorGUILayout.PropertyField(value, new GUIContent(label));
                return value;
            }

            Draw("volume", "Громкость");
            Draw("pitch", "Pitch, от / до");
            EditorGUILayout.PropertyField(entry.FindPropertyRelative("panStereo"), PanLabel);
            Draw("anchor", "Источник");
            float blend = Draw("spatialBlend", "Spatial Blend (2D → 3D)").floatValue;
            float reverb = Draw("reverbZoneMix", "Reverb Zone Mix").floatValue;
            Draw("dopplerLevel", "Doppler Level");
            float spread = Draw("spread", "Spread, °").floatValue;
            AudioRolloffMode mode = (AudioRolloffMode)Draw("rolloff", "Volume Rolloff").intValue;
            float min = Draw("minDistance", "Min Distance, м").floatValue;
            float max = Mathf.Max(min + 0.01f, Draw("maxDistance", "Max Distance, м").floatValue);
            AnimationCurve curve = null;
            if (mode == AudioRolloffMode.Custom)
            {
                SerializedProperty custom = entry.FindPropertyRelative("curve");
                EditorGUILayout.PropertyField(custom, new GUIContent("Кривая (0 → Max)"));
                curve = custom.animationCurveValue;
            }
            Rect rect = GUILayoutUtility.GetRect(0, 94, GUILayout.ExpandWidth(true));
            if (Event.current.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(rect, new Color(0, 0, 0, 0.25f));
                rect = new Rect(rect.x + 3, rect.y + 3, rect.width - 6, rect.height - 6);
                Vector3 Point(float x, float y) => new Vector3(rect.x + x * rect.width, rect.yMax - Mathf.Clamp01(y) * rect.height);
                Vector3[] points = new Vector3[81];
                for (int i = 0; i < points.Length; i++)
                {
                    float x = i / 80f;
                    float distance = x * max;
                    float volume = mode == AudioRolloffMode.Custom ? curve.Evaluate(x) :
                        mode == AudioRolloffMode.Linear ? 1 - Mathf.InverseLerp(min, max, distance) :
                        min / Mathf.Max(min, distance);
                    points[i] = Point(x, volume);
                }
                using (new Handles.DrawingScope(Color.red)) Handles.DrawAAPolyLine(2, points);
                using (new Handles.DrawingScope(Color.green)) Handles.DrawLine(Point(0, blend), Point(1, blend));
                using (new Handles.DrawingScope(Color.cyan)) Handles.DrawLine(Point(0, spread / 360), Point(1, spread / 360));
                using (new Handles.DrawingScope(Color.yellow)) Handles.DrawLine(Point(0, reverb / 1.1f), Point(1, reverb / 1.1f));
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label("0 м", EditorStyles.miniLabel);
                GUILayout.FlexibleSpace();
                GUILayout.Label(max.ToString("0.##") + " м", EditorStyles.miniLabel);
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                Legend(Color.red, "Громкость");
                Legend(Color.green, "Spatial Blend");
                Legend(Color.cyan, "Spread");
                Legend(Color.yellow, "Reverb");
            }
        }

        private static void Legend(Color color, string label)
        {
            Rect marker = GUILayoutUtility.GetRect(7, 7, GUILayout.Width(7));
            marker.y += 5;
            EditorGUI.DrawRect(marker, color);
            GUILayout.Label(label, EditorStyles.miniLabel);
        }

        private void OnSceneGUI()
        {
            if (!editBounds) return;
            AudioZone zone = (AudioZone)target;
            using (new Handles.DrawingScope(zone.color, zone.transform.localToWorldMatrix))
            {
                bounds.center = zone.center;
                bounds.size = zone.size;
                EditorGUI.BeginChangeCheck();
                bounds.DrawHandle();
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(zone, "Изменить границы аудиозоны");
                    zone.center = bounds.center;
                    zone.size = Vector3.Max(bounds.size, Vector3.one * 0.01f);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(zone);
                }
            }
        }

        private static readonly List<Rect> zoneLabels = new List<Rect>();

        [InitializeOnLoadMethod]
        private static void RegisterLabelLayout()
        {
            SceneView.beforeSceneGui += view => zoneLabels.Clear();
        }

        private static Rect PlaceLabel(Rect label, float viewHeight)
        {
            float start = label.y;
            float above = start;
            float below = start;
            foreach (Rect other in zoneLabels)
            {
                if (label.xMax <= other.xMin || label.xMin >= other.xMax) continue;
                if (below < other.yMax && below + label.height > other.yMin)
                    below = other.yMax + 2;
            }
            for (int i = zoneLabels.Count - 1; i >= 0; i--)
            {
                Rect other = zoneLabels[i];
                if (label.xMax <= other.xMin || label.xMin >= other.xMax) continue;
                if (above < other.yMax && above + label.height > other.yMin)
                    above = other.yMin - label.height - 2;
            }
            label.y = above >= 0 && (start - above < below - start || below + label.height > viewHeight)
                ? above : below;

            // Держим строки в порядке сверху вниз, чтобы учитывать цепочки пересечений.
            int index = zoneLabels.Count;
            while (index > 0 && zoneLabels[index - 1].y > label.y) index--;
            zoneLabels.Insert(index, label);
            return label;
        }

        private static void DrawZoneLabel(Vector3 position, string caption, GUIStyle style)
        {
            if (Event.current.type != EventType.Repaint) return;
            Vector3 point = HandleUtility.WorldToGUIPointWithDepth(position);
            if (point.z <= 0) return;
            GUIContent text = new GUIContent(caption);
            Rect label = new Rect((Vector2)point, style.CalcSize(text));
            Vector2 size = Camera.current.pixelRect.size / EditorGUIUtility.pixelsPerPoint;
            if (!label.Overlaps(new Rect(Vector2.zero, size))) return;
            Handles.BeginGUI();
            GUI.Label(PlaceLabel(label, size.y), text, style);
            Handles.EndGUI();
        }

        [DrawGizmo(GizmoType.Selected | GizmoType.NonSelected)]
        private static void DrawZone(AudioZone zone, GizmoType type)
        {
            if (Camera.current == null || Camera.current.cameraType != CameraType.SceneView) return;
            Color color = zone.color;
            float gain = AudioSourcePreviewWindow.PreviewGain(zone);
            Color oldColor = Gizmos.color;
            Matrix4x4 oldMatrix = Gizmos.matrix;
            Gizmos.matrix = Matrix4x4.TRS(zone.WorldCenter, zone.transform.rotation, Vector3.one);
            Gizmos.color = new Color(color.r, color.g, color.b, gain > 0 ? 0.14f : 0.035f);
            Gizmos.DrawCube(Vector3.zero, zone.WorldSize);
            Gizmos.color = color;
            Gizmos.DrawWireCube(Vector3.zero, zone.WorldSize);
            Gizmos.color = new Color(color.r, color.g, color.b, 0.4f);
            if (zone.transition > 0) Gizmos.DrawWireCube(Vector3.zero, zone.WorldSize + Vector3.one * (2 * zone.transition));
            Gizmos.matrix = oldMatrix;
            Gizmos.color = oldColor;
            DrawZoneLabel(zone.WorldCenter, $"{zone.name} ({zone.priority})" + (gain >= 0 ? "   " + gain.ToString("P0") : ""),
                EditorStyles.whiteBoldLabel);
            if ((type & GizmoType.Selected) == 0) return;
            using (new Handles.DrawingScope(color))
                foreach (AudioZone.Layer layer in zone.layers)
                    if (layer != null && layer.enabled)
                    {
                        bool useLayer = layer.clips.Length == 0;
                        for (int i = 0; i < layer.clips.Length; i++)
                        {
                            AudioZone.ClipSettings settings = layer.SettingsAt(i);
                            if (settings == null) { useLayer = true; continue; }
                            if (settings.spatialBlend <= 0 || layer.clips[i] == null) continue;
                            Vector3 origin = settings.anchor != null ? settings.anchor.position : zone.WorldCenter;
                            Handles.DrawWireDisc(origin, Vector3.up, settings.minDistance);
                            Handles.DrawWireDisc(origin, Vector3.up, settings.maxDistance);
                            DrawZoneLabel(origin + Vector3.up * 0.3f, layer.title, EditorStyles.whiteLabel);
                        }
                        if (useLayer && layer.spatial)
                        {
                            Vector3 point = layer.anchor != null ? layer.anchor.position : zone.WorldCenter;
                            Handles.DrawWireDisc(point, Vector3.up, layer.maxDistance);
                            DrawZoneLabel(point + Vector3.up * 0.3f, layer.title, EditorStyles.whiteLabel);
                        }
                    }
        }
    }
}
