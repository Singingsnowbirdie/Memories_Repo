using Memories.Gameplay.Interaction;
using System.Linq;
using Memories.Gameplay.Reactions;
using Memories.Gameplay.Story;
using UnityEditor;
using UnityEngine;
using XNodeEditor;

namespace Memories.Editor
{
    [CustomNodeEditor(typeof(ReactionNode))]
    public sealed class ReactionNodeEditor : NodeEditor
    {
        private static readonly (ReactionKind Kind, string Label)[] ReactionOptions =
        {
            (ReactionKind.PreloadSegment, "Начать фоновую подгрузку сегмента"),
            (ReactionKind.StoryText, "Показать текст"),
            (ReactionKind.Memory, "Показать воспоминание"),
            (ReactionKind.WaitForMemoryEnd, "Дождаться окончания воспоминания"),
            (ReactionKind.ChangeLocation, "Сменить сцену локации"),
            (ReactionKind.CustomReaction, "Запустить реакцию объекта"),
            (ReactionKind.SetCustomVariable, "Установить кастомную переменную"),
            (ReactionKind.ObjectActivity, "Активность объекта"),
            (ReactionKind.AddInventoryItem, "Инвентарный предмет"),
            (ReactionKind.StartHints, "Запустить подсказки"),
            (ReactionKind.StopHints, "Остановить подсказки"),
            (ReactionKind.ObjectInteractivity, "Интерактивность предмета"),
            (ReactionKind.RunGraph, "Запустить граф реакций"),
            (ReactionKind.LookAtObject, "Посмотреть на объект"),
            (ReactionKind.ChangeLighting, "Изменить освещение"),
            (ReactionKind.LoadSegment, "Подгрузить сегмент локации"),
            (ReactionKind.Pause, "Пауза"),
            (ReactionKind.StopAnimation, "Остановить анимацию"),
            (ReactionKind.PlayAnimation, "Запустить анимацию"),
            (ReactionKind.SwitchEnvironment, "Переключить окружение"),
            (ReactionKind.ReleaseControls, "Освободить управление"),
            (ReactionKind.RunBoundGraph, "Вызвать граф с его привязками"),
        };

        private static readonly string[] ReactionLabels = ReactionOptions.Select(option => option.Label).ToArray();
        private static readonly int[] ReactionValues = ReactionOptions.Select(option => (int)option.Kind).ToArray();

        private static void OpenHintGraph(ReactionGraph source, string hintId)
        {
            System.Collections.Generic.HashSet<ReactionGraph> matches = new System.Collections.Generic.HashSet<ReactionGraph>();
            System.Collections.Generic.HashSet<ReactionGraph> visited = new System.Collections.Generic.HashSet<ReactionGraph>();
            void Collect(ReactionGraph graph)
            {
                if (graph == null || !visited.Add(graph)) return;
                foreach (XNode.Node node in graph.nodes)
                {
                    if (!(node is ReactionNode action)) continue;
                    if (action.Kind == ReactionKind.StartHints && action.HintId == hintId && action.HintGraph != null)
                        matches.Add(action.HintGraph);
                    if (action.Kind == ReactionKind.RunGraph) Collect(action.ReactionGraph);
                }
            }

            // Сначала ищем в вызывающем графе и его подграфах: ID подсказок относятся к их владельцу.
            Collect(source);
            if (matches.Count == 0)
                foreach (string guid in AssetDatabase.FindAssets("t:ReactionGraph", new[] { "Assets" }))
                    Collect(AssetDatabase.LoadAssetAtPath<ReactionGraph>(AssetDatabase.GUIDToAssetPath(guid)));

            if (matches.Count == 0)
            {
                EditorUtility.DisplayDialog("Граф подсказки не найден",
                    "Не найдено действие «Запустить подсказки» с ID «" + hintId + "» и назначенным графом.", "ОК");
                return;
            }
            if (matches.Count == 1)
            {
                foreach (ReactionGraph graph in matches) NodeEditorWindow.Open(graph);
                return;
            }
            // Один ID может использоваться разными владельцами. Даём дизайнеру выбрать граф.
            System.Collections.Generic.List<ReactionGraph> choices = new System.Collections.Generic.List<ReactionGraph>(matches);
            choices.Sort((a, b) => string.CompareOrdinal(AssetDatabase.GetAssetPath(a), AssetDatabase.GetAssetPath(b)));
            GenericMenu menu = new GenericMenu();
            foreach (ReactionGraph graph in choices)
            {
                ReactionGraph destination = graph;
                menu.AddItem(new GUIContent(AssetDatabase.GetAssetPath(graph)), false,
                    () => { if (destination != null) NodeEditorWindow.Open(destination); });
            }
            menu.ShowAsContext();
        }

        private void DrawCustomReaction(ReactionGraph graph, SerializedProperty key)
        {
            System.Collections.Generic.List<string> names = new System.Collections.Generic.List<string>();
            System.Collections.Generic.List<string> prefabNames = new System.Collections.Generic.List<string>();
            bool ownerFound = false;
            void Collect(Component owner)
            {
                using (SerializedObject settings = new SerializedObject(owner))
                {
                    SerializedProperty graphProperty = settings.FindProperty("graph") ?? settings.FindProperty("interactionGraph");
                    if (graphProperty?.objectReferenceValue != graph) return;
                    ownerFound = true;
                    SerializedProperty bindings = settings.FindProperty("customReactions");
                    if (bindings == null) return;
                    System.Collections.Generic.List<string> result = EditorUtility.IsPersistent(owner) ? prefabNames : names;
                    for (int i = 0; i < bindings.arraySize; i++)
                    {
                        SerializedProperty binding = bindings.GetArrayElementAtIndex(i);
                        if (binding.FindPropertyRelative("reaction").objectReferenceValue == null) continue;
                        string name = binding.FindPropertyRelative("key").stringValue;
                        if (!result.Contains(name)) result.Add(name);
                    }
                }
            }
            foreach (ReactionInteractable owner in Resources.FindObjectsOfTypeAll<ReactionInteractable>()) Collect(owner);
            foreach (ReactionGraphBinding owner in Resources.FindObjectsOfTypeAll<ReactionGraphBinding>()) Collect(owner);
            if (names.Count == 0) names = prefabNames;

            EditorGUILayout.LabelField("Кастомная реакция");
            string selected = key.stringValue;
            bool found = names.Contains(selected);
            string label = !string.IsNullOrEmpty(selected) ? selected : found ? "Основная реакция" : "Выберите реакцию";
            using (new EditorGUI.DisabledScope(names.Count == 0))
                if (EditorGUILayout.DropdownButton(new GUIContent(label), FocusType.Keyboard))
                {
                    GenericMenu menu = new GenericMenu();
                    foreach (string name in names)
                    {
                        string chosen = name;
                        menu.AddItem(new GUIContent(string.IsNullOrEmpty(name) ? "Основная реакция" : name), name == selected, () =>
                        {
                            if (target == null) return;
                            using (SerializedObject settings = new SerializedObject(target))
                            {
                                settings.FindProperty("objectKey").stringValue = chosen;
                                settings.ApplyModifiedProperties();
                            }
                            NodeEditorWindow.RepaintAll();
                        });
                    }
                    menu.ShowAsContext();
                }
            if (!ownerFound)
                EditorGUILayout.HelpBox("Объект с этим графом не загружен. Откройте его сцену или префаб, чтобы проверить привязку и выбрать реакцию.", MessageType.Info);
            else if (!found)
                EditorGUILayout.HelpBox(names.Count == 0
                    ? "У загруженного объекта с этим графом нет назначенных кастомных реакций."
                    : "Сохранённая привязка не найдена у загруженных объектов. Выберите назначенную реакцию.", MessageType.Warning);
        }

        public override void OnHeaderGUI() => GUILayout.Label("Реакция", NodeEditorResources.styles.nodeHeader, GUILayout.Height(30));
        // Обновляет данные, рисует настройки и применяет изменения перед проверкой.
        public override void OnBodyGUI()
        {
            serializedObject.Update();
            DrawPorts();
            SerializedProperty kind = serializedObject.FindProperty("kind");
            DrawReactionKind(kind);
            DrawReactionSettings(kind);
            serializedObject.ApplyModifiedProperties();
            DrawValidation();
        }

        // Рисует входной и выходной порты.
        private void DrawPorts()
        {
            NodeEditorGUILayout.PortField(new GUIContent("Вход"), target.GetInputPort("previous"));
            NodeEditorGUILayout.PortField(new GUIContent("Далее"), target.GetOutputPort("next"));
        }

        // Рисует выбор действия с сохранением значений инвентарных операций.
        private void DrawReactionKind(SerializedProperty kind)
        {
            EditorGUILayout.LabelField("Действие");
            // Сохраняем сериализованные действия добавления и удаления, показывая единое действие инвентаря.
            int displayedKind = kind.intValue == (int)ReactionKind.ConsumeInventoryItem
                ? (int)ReactionKind.AddInventoryItem : kind.intValue;
            EditorGUI.BeginChangeCheck();
            int chosenKind = EditorGUILayout.IntPopup(displayedKind, ReactionLabels, ReactionValues);
            if (EditorGUI.EndChangeCheck()) kind.intValue = chosenKind;
            EditorGUILayout.Space(8);
        }

        private void DrawPauseSettings()
        {
            EditorGUILayout.LabelField("Длительность, сек.");
            EditorGUILayout.PropertyField(serializedObject.FindProperty("pauseDuration"), GUIContent.none);
            EditorGUILayout.HelpBox("Ожидание по игровому времени. После паузы граф продолжится; остановка графа отменяет ожидание.", MessageType.Info);
        }

        private void DrawBoundGraphSettings()
        {
            EditorGUILayout.PropertyField(serializedObject.FindProperty("reactionGraph"), new GUIContent("Вызываемый граф"));
            EditorGUILayout.HelpBox("Запускает отдельное выполнение через ReactionManager. Объекты и реакции берутся из компонента привязок вызываемого графа. Следующая нода выполняется сразу. Для графа должен быть зарегистрирован ровно один активный набор привязок.", MessageType.Info);
        }

        private void DrawGraphSettings()
        {
            EditorGUILayout.LabelField("Граф реакций");
            EditorGUILayout.PropertyField(serializedObject.FindProperty("reactionGraph"), GUIContent.none);
            EditorGUILayout.Space(8);
            EditorGUILayout.HelpBox("Выполняется до конца, затем продолжается текущая цепочка. Объекты передаются по именам из привязок вызывающего объекта.", MessageType.Info);
        }

        private void DrawTextSettings()
        {
            EditorGUILayout.LabelField("Граф текста");
            SerializedProperty textGraph = serializedObject.FindProperty("textGraph");
            EditorGUILayout.PropertyField(textGraph, GUIContent.none);
            if (!(textGraph.objectReferenceValue is StoryTextGraph graph) || graph.nodes == null) return;

            foreach (XNode.Node node in graph.nodes)
            {
                if (!(node is StoryTextStartNode start) || start == null) continue;
                XNode.NodePort next = start.GetOutputPort("next");
                if (next != null && next.ConnectionCount == 1 &&
                    next.GetConnection(0)?.node is StoryTextNode first && first != null &&
                    first.graph == graph && !string.IsNullOrWhiteSpace(first.Text))
                    EditorGUILayout.HelpBox(first.Text, MessageType.None);
                break;
            }
        }

        private void DrawMemorySettings()
        {
            EditorGUILayout.LabelField("Граф воспоминания");
            EditorGUILayout.PropertyField(serializedObject.FindProperty("memoryGraph"), GUIContent.none);
            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("ID воспоминания");
            EditorGUILayout.PropertyField(serializedObject.FindProperty("memoryId"), GUIContent.none);
            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Текст после первого просмотра");
            EditorGUILayout.PropertyField(serializedObject.FindProperty("firstCompletionText"), GUIContent.none);
            EditorGUILayout.LabelField("Отметка просмотра (необязательно)");
            DrawVariableSettings(true);
            EditorGUILayout.Space(8);
        }

        private void DrawSegmentSettings()
        {
            SerializedProperty path = serializedObject.FindProperty("locationScenePath");
            SceneAsset current = AssetDatabase.LoadAssetAtPath<SceneAsset>(path.stringValue);
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.LabelField("Сцена сегмента");
            SceneAsset scene = (SceneAsset)EditorGUILayout.ObjectField(current, typeof(SceneAsset), false);
            if (EditorGUI.EndChangeCheck()) path.stringValue = scene == null ? "" : AssetDatabase.GetAssetPath(scene);
            EditorGUILayout.Space(8);
            SerializedProperty key = serializedObject.FindProperty("objectKey");
            string[] names = ((ReactionGraph)target.graph).ObjectKeys.ToArray();
            EditorGUILayout.LabelField("Точка соединения");
            EditorGUI.BeginChangeCheck();
            int chosen = EditorGUILayout.Popup(System.Array.IndexOf(names, key.stringValue), names);
            if (EditorGUI.EndChangeCheck() && chosen >= 0) key.stringValue = names[chosen];
            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Входной маркер");
            EditorGUILayout.PropertyField(serializedObject.FindProperty("arrivalMarker"), GUIContent.none);
            EditorGUILayout.Space(8);
            EditorGUILayout.HelpBox("Подгружает сцену без переноса игрока. Следующее действие выполняется после готовности сегмента.", MessageType.Info);
        }

        private void DrawLocationSettings(SerializedProperty kind)
        {
            SerializedProperty path = serializedObject.FindProperty("locationScenePath");
            SceneAsset current = AssetDatabase.LoadAssetAtPath<SceneAsset>(path.stringValue);
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.LabelField("Сцена локации");
            SceneAsset scene = (SceneAsset)EditorGUILayout.ObjectField(GUIContent.none, current, typeof(SceneAsset), false);
            if (EditorGUI.EndChangeCheck()) path.stringValue = scene == null ? "" : AssetDatabase.GetAssetPath(scene);
            if (kind.intValue == (int)ReactionKind.PreloadSegment) return;
            if (kind.intValue == (int)ReactionKind.SwitchEnvironment)
            {
                EditorGUILayout.HelpBox("Переключает на уже загруженный сегмент и выгружает прежнее окружение. Игрок и камера остаются в Bootstrap. Затем граф продолжается.", MessageType.Info);
            }
            else EditorGUILayout.HelpBox("Переход завершает цепочку. Сцена должна быть включена в Build Settings.", MessageType.Info);
        }

        private void DrawVariableSettings(bool flagOnly = false)
        {
            SerializedProperty bankProperty = serializedObject.FindProperty("variableBank");
            EditorGUILayout.LabelField("Банк переменных");
            EditorGUILayout.PropertyField(bankProperty, GUIContent.none);
            EditorGUILayout.Space(6);
            CustomVariableBank bank = bankProperty.objectReferenceValue as CustomVariableBank;
            if (bank != null)
            {
                SerializedProperty id = serializedObject.FindProperty("variableId");
                string[] names = new string[bank.Variables.Count + 1];
                names[0] = string.IsNullOrEmpty(id.stringValue) ? "Выберите переменную" : "Переменная не найдена";
                int selected = 0;
                for (int i = 0; i < bank.Variables.Count; i++)
                {
                    CustomVariableBank.Variable variable = bank.Variables[i];
                    names[i + 1] = (i + 1) + ". " + variable.Name;
                    if (variable.Id == id.stringValue) selected = i + 1;
                }
                EditorGUILayout.LabelField("Переменная");
                EditorGUI.BeginChangeCheck();
                int chosen = EditorGUILayout.Popup(selected, names);
                if (EditorGUI.EndChangeCheck()) id.stringValue = chosen == 0 ? "" : bank.Variables[chosen - 1].Id;
            }
            else if (!flagOnly) EditorGUILayout.HelpBox("Создайте банк через Assets → Create → Memories → Custom Variable Bank или назначьте готовый.", MessageType.Info);
            EditorGUILayout.Space(8);
            if (flagOnly) return;
            EditorGUILayout.LabelField("Значение");
            if (bank?.Find(serializedObject.FindProperty("variableId").stringValue)?.Type == CustomVariableType.Integer)
            {
                SerializedProperty add = serializedObject.FindProperty("addToIntValue");
                add.boolValue = EditorGUILayout.Popup("Операция", add.boolValue ? 1 : 0,
                    new[] { "Присвоить", "Прибавить" }) == 1;
                EditorGUILayout.PropertyField(serializedObject.FindProperty("variableIntValue"), GUIContent.none);
            }
            else
            {
                SerializedProperty value = serializedObject.FindProperty("variableValue");
                value.boolValue = EditorGUILayout.Popup(value.boolValue ? 1 : 0, new[] { "Нет", "Да" }) == 1;
            }
        }

        private void DrawObjectSettings(SerializedProperty kind)
        {
            bool lookAt = kind.intValue == (int)ReactionKind.LookAtObject;
            bool interactivity = kind.intValue == (int)ReactionKind.ObjectInteractivity;
            DrawObjectSelector(interactivity);
            if (kind.intValue == (int)ReactionKind.ChangeLighting)
                DrawLightingSettings();
            else if (kind.intValue == (int)ReactionKind.PlayAnimation)
                EditorGUILayout.PropertyField(serializedObject.FindProperty("waitForAnimation"), new GUIContent("Ждать завершения"));
            else if (kind.intValue == (int)ReactionKind.StopAnimation)
            {
                EditorGUILayout.HelpBox("Останавливает компонент анимации выбранного объекта. Следующая нода выполняется сразу.", MessageType.Info);
            }
            else if (lookAt)
                DrawLookSettings();
            else
                DrawActivitySettings(interactivity);
        }

        private void DrawHintSettings(SerializedProperty kind)
        {
            EditorGUILayout.LabelField("ID подсказки");
            EditorGUILayout.PropertyField(serializedObject.FindProperty("hintId"), GUIContent.none);
            if (kind.intValue == (int)ReactionKind.StartHints)
            {
                EditorGUILayout.Space(8);
                EditorGUILayout.LabelField("Граф подсказки");
                EditorGUILayout.PropertyField(serializedObject.FindProperty("hintGraph"), GUIContent.none);
                EditorGUILayout.Space(8);
                EditorGUILayout.LabelField("Повторять");
                EditorGUILayout.PropertyField(serializedObject.FindProperty("repeatHint"), GUIContent.none);
                EditorGUILayout.Space(8);
            }
            if (kind.intValue == (int)ReactionKind.StopHints)
            {
                EditorGUILayout.HelpBox("Допустимо только внутри графа самой подсказки, после проверки кастомной переменной. ID должен совпадать с ID запущенной подсказки.", MessageType.Info);
                EditorGUILayout.Space(8);
                string hintId = serializedObject.FindProperty("hintId").stringValue;
                using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(hintId)))
                    if (GUILayout.Button("Открыть граф подсказки"))
                    {
                        ReactionGraph source = (ReactionGraph)target.graph;
                        EditorApplication.delayCall += () => OpenHintGraph(source, hintId);
                    }
                EditorGUILayout.Space(8);
            }
        }

        private void DrawInventorySettings(SerializedProperty kind)
        {
            EditorGUILayout.LabelField("Предмет");
            EditorGUILayout.PropertyField(serializedObject.FindProperty("item"), GUIContent.none);
            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Операция");
            int operation = kind.intValue == (int)ReactionKind.ConsumeInventoryItem ? 1 : 0;
            EditorGUI.BeginChangeCheck();
            operation = EditorGUILayout.Popup(operation, new[] { "Добавить", "Убрать" });
            if (EditorGUI.EndChangeCheck())
                kind.intValue = (int)(operation == 0 ? ReactionKind.AddInventoryItem : ReactionKind.ConsumeInventoryItem);
        }

        // Выбирает настройки для текущего действия.
        private void DrawReactionSettings(SerializedProperty kind)
        {
            if (kind.intValue == (int)ReactionKind.ReleaseControls)
                EditorGUILayout.HelpBox("Снимает блокировку текущего выполнения графа. При завершении, отмене или ошибке она снимается автоматически.", MessageType.Info);
            else if (kind.intValue == (int)ReactionKind.WaitForMemoryEnd)
                EditorGUILayout.HelpBox("Продолжает граф после закрытия комикса.", MessageType.Info);
            else if (kind.intValue == (int)ReactionKind.Pause)
                DrawPauseSettings();
            else if (kind.intValue == (int)ReactionKind.RunBoundGraph)
                DrawBoundGraphSettings();
            else if (kind.intValue == (int)ReactionKind.RunGraph)
                DrawGraphSettings();
            else if (kind.intValue == (int)ReactionKind.StoryText)
                DrawTextSettings();
            else if (kind.intValue == (int)ReactionKind.Memory)
                DrawMemorySettings();
            else if (kind.intValue == (int)ReactionKind.LoadSegment)
                DrawSegmentSettings();
            else if (kind.intValue == (int)ReactionKind.ChangeLocation || kind.intValue == (int)ReactionKind.SwitchEnvironment || kind.intValue == (int)ReactionKind.PreloadSegment)
                DrawLocationSettings(kind);
            else if (kind.intValue == (int)ReactionKind.SetCustomVariable)
                DrawVariableSettings();
            else if (kind.intValue == (int)ReactionKind.CustomReaction)
            {
                DrawCustomReaction((ReactionGraph)target.graph, serializedObject.FindProperty("objectKey"));
            }
            else if (kind.intValue == (int)ReactionKind.ObjectActivity || kind.intValue == (int)ReactionKind.ObjectInteractivity || kind.intValue == (int)ReactionKind.LookAtObject || kind.intValue == (int)ReactionKind.ChangeLighting || kind.intValue == (int)ReactionKind.StopAnimation || kind.intValue == (int)ReactionKind.PlayAnimation)
                DrawObjectSettings(kind);
            else if (kind.intValue == (int)ReactionKind.StartHints || kind.intValue == (int)ReactionKind.StopHints)
                DrawHintSettings(kind);
            else if (kind.intValue == (int)ReactionKind.AddInventoryItem || kind.intValue == (int)ReactionKind.ConsumeInventoryItem)
                DrawInventorySettings(kind);
            else EditorGUILayout.HelpBox("Запускает включённый компонент CustomReaction на том же объекте, который запустил граф. Нужен ровно один такой компонент. Следующая реакция запускается сразу.", MessageType.Info);
        }

        // Показывает результат проверки настроек ноды.
        private void DrawValidation()
        {
            if (!((ReactionNode)target).Validate(out string error)) EditorGUILayout.HelpBox(error, MessageType.Warning);
        }

        // Рисует выбор объекта из привязок графа.
        private void DrawObjectSelector(bool interactivity)
        {
            ReactionGraph graph = (ReactionGraph)target.graph;
            SerializedProperty key = serializedObject.FindProperty("objectKey");
            int offset = interactivity ? 1 : 0;
            string[] names = new string[graph.ObjectKeys.Count + offset];
            if (interactivity) names[0] = "Объект, запустивший граф";
            int selected = interactivity && string.IsNullOrEmpty(key.stringValue) ? 0 : -1;
            for (int i = 0; i < graph.ObjectKeys.Count; i++)
            { names[i + offset] = graph.ObjectKeys[i]; if (names[i + offset] == key.stringValue) selected = i + offset; }
            EditorGUILayout.LabelField("Объект");
            using (new EditorGUI.DisabledScope(names.Length == 0))
            {
                EditorGUI.BeginChangeCheck();
                int chosen = EditorGUILayout.Popup(selected, names);
                if (EditorGUI.EndChangeCheck() && chosen >= 0)
                    key.stringValue = interactivity && chosen == 0 ? "" : names[chosen];
            }
            EditorGUILayout.Space(8);
        }

        // Рисует настройки освещения.
        private void DrawLightingSettings()
        {
            EditorGUILayout.LabelField("Яркость (1 — исходная)");
            EditorGUILayout.PropertyField(serializedObject.FindProperty("lightingBrightness"), GUIContent.none);
            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Переход, сек.");
            EditorGUILayout.PropertyField(serializedObject.FindProperty("lightingDuration"), GUIContent.none);
            EditorGUILayout.Space(8);
            SerializedProperty waitForLighting = serializedObject.FindProperty("waitForLighting");
            waitForLighting.boolValue = EditorGUILayout.ToggleLeft("Ждать завершения", waitForLighting.boolValue);
            EditorGUILayout.HelpBox("Объект должен иметь LightingGroup. 0 — погасить, 1 — исходная яркость. Без ожидания следующая нода запускается сразу. Перегоревшие лампы не включаются.", MessageType.Info);
        }

        // Рисует настройки поворота камеры.
        private void DrawLookSettings()
        {
            EditorGUILayout.LabelField("Длительность, сек.");
            EditorGUILayout.PropertyField(serializedObject.FindProperty("lookDuration"), GUIContent.none);
            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Макс. скорость, °/сек.");
            EditorGUILayout.PropertyField(serializedObject.FindProperty("lookMaxSpeed"), GUIContent.none);
            EditorGUILayout.Space(8);
            EditorGUILayout.HelpBox("Поворачивает взгляд к позиции объекта без перемещения игрока. Ограничение скорости может увеличить длительность. Управление заблокировано до конца поворота; затем выполняется следующая нода.", MessageType.Info);
        }

        // Рисует настройки активности и проявления объекта.
        private void DrawActivitySettings(bool interactivity)
        {
            EditorGUILayout.LabelField(interactivity ? "Интерактивность" : "Активность");
            SerializedProperty active = serializedObject.FindProperty(interactivity ? "interactionEnabled" : "active");
            active.boolValue = EditorGUILayout.Popup(active.boolValue ? 0 : 1, new[] { "Включить", "Выключить" }) == 0;
            if (!interactivity)
            {
                EditorGUILayout.Space(8);
                EditorGUILayout.LabelField(active.boolValue ? "Проявление, сек. (0 — сразу)" : "Растворение, сек. (0 — сразу)");
                EditorGUILayout.PropertyField(serializedObject.FindProperty("revealDuration"), GUIContent.none);
                if (serializedObject.FindProperty("revealDuration").floatValue > 0)
                {
                    EditorGUILayout.Space(8);
                    EditorGUILayout.LabelField("Задержка, сек.");
                    EditorGUILayout.PropertyField(serializedObject.FindProperty("revealDelay"), GUIContent.none);
                    EditorGUILayout.Space(8);
                    EditorGUILayout.LabelField(active.boolValue ? "Шейдер проявления" : "Шейдер растворения");
                    EditorGUILayout.PropertyField(serializedObject.FindProperty("revealShader"), GUIContent.none);
                }
            }
        }

    }
}
