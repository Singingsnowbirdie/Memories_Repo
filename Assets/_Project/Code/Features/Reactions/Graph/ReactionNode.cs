using UnityEngine.Scripting.APIUpdating;
using Memories.Gameplay.Memories;
using Memories.Gameplay.Story;
using UnityEngine;
using XNode;

namespace Memories.Gameplay.Reactions
{
    public enum ReactionKind { StoryText, Memory, ChangeLocation, CustomReaction, SetCustomVariable, ObjectActivity, AddInventoryItem, StartHints, StopHints, ConsumeInventoryItem, ObjectInteractivity, RunGraph, LookAtObject, ChangeLighting, LoadSegment, Pause, StopAnimation, SwitchEnvironment, ReleaseControls, RunBoundGraph, PlayAnimation, PreloadSegment }

    [Node.CreateNodeMenu("Реакция"), Node.NodeWidth(320), Node.NodeTint("#284C53")]
    [MovedFrom(true, sourceNamespace: "Memories.Gameplay.Triggers", sourceAssembly: "Memories.Gameplay", sourceClassName: "TriggerActionNode")]
    public sealed class ReactionNode : Node
    {
        [SerializeField, Input(ShowBackingValue.Never, ConnectionType.Multiple)] private Node previous;
        [SerializeField, Output(ShowBackingValue.Never, ConnectionType.Override)] private Node next;
        [SerializeField] private ReactionKind kind;
        [SerializeField, Min(0)] private float pauseDuration = 1f;
        public float PauseDuration => pauseDuration;
        [SerializeField] private ReactionGraph reactionGraph;
        public ReactionGraph ReactionGraph => reactionGraph;
        [SerializeField] private StoryTextGraph textGraph;
        [SerializeField] private MemoryGraph memoryGraph;
        [SerializeField] private string memoryId;
        [SerializeField] private StoryTextGraph firstCompletionText;
        public StoryTextGraph FirstCompletionText => firstCompletionText;
        public bool MarkMemoryViewed => kind == ReactionKind.Memory && variableBank != null;
        [SerializeField] private string memoryStartedReactionKey;
        public string MemoryStartedReactionKey => memoryStartedReactionKey;
        [SerializeField] private string locationScenePath;
        [SerializeField] private string arrivalMarker;
        public string ArrivalMarker => arrivalMarker;
        [SerializeField] private CustomVariableBank variableBank;
        [SerializeField] private string variableId;
        [SerializeField] private bool variableValue = true;
        [SerializeField] private int variableIntValue;
        public int VariableIntValue => variableIntValue;
        [SerializeField] private bool addToIntValue;
        public bool AddToIntValue => addToIntValue;
        [SerializeField] private string objectKey;
        [SerializeField, Min(0)] private float lightingBrightness = 1;
        [SerializeField, Min(0)] private float lightingDuration = 4;
        [SerializeField] private bool waitForLighting;
        public float LightingBrightness => lightingBrightness;
        public float LightingDuration => lightingDuration;
        public bool WaitForLighting => waitForLighting;
        [SerializeField] private bool waitForAnimation;
        public bool WaitForAnimation => waitForAnimation;
        [SerializeField, Min(.01f)] private float lookDuration = 1.2f;
        [SerializeField, Min(.01f)] private float lookMaxSpeed = 60f;
        public float LookDuration => lookDuration;
        public float LookMaxSpeed => lookMaxSpeed;
        [SerializeField] private bool active = true;
        [SerializeField, Min(0)] private float revealDuration;
        [SerializeField, Min(0)] private float revealDelay;
        [SerializeField] private Shader revealShader;
        public float RevealDuration => revealDuration;
        public float RevealDelay => revealDelay;
        public Shader RevealShader => revealShader;
        [SerializeField] private bool interactionEnabled;
        public bool InteractionEnabled => interactionEnabled;
        [SerializeField] private global::Memories.Gameplay.Interaction.QuestItem item;
        public global::Memories.Gameplay.Interaction.QuestItem Item => item;
        public string ObjectKey => objectKey;
        [SerializeField] private string hintId;
        [SerializeField] private ReactionGraph hintGraph;
        [SerializeField] private bool repeatHint = true;
        public string HintId => hintId;
        public ReactionGraph HintGraph => hintGraph;
        public bool RepeatHint => repeatHint;
        public bool Active => active;
        public CustomVariableBank VariableBank => variableBank;
        public string VariableId => variableId;
        public bool VariableValue => variableValue;
        public ReactionKind Kind => kind;
        public StoryTextGraph TextGraph => textGraph;
        public MemoryGraph MemoryGraph => memoryGraph;
        public string MemoryId => memoryId;
        public string LocationScenePath => locationScenePath;
        protected override void Init() => name = "Реакция";
        public override object GetValue(NodePort port) => null;

        public bool Validate(out string error)
        {
            error = null;
            if (kind == ReactionKind.PreloadSegment)
            {
                if (!string.IsNullOrWhiteSpace(locationScenePath) && locationScenePath.EndsWith(".unity")) return true;
                error = "Назначьте сцену для фоновой подгрузки.";
                return false;
            }
            if (kind == ReactionKind.ReleaseControls) return true;
            if (kind == ReactionKind.RunBoundGraph)
            {
                if (reactionGraph != null) return true;
                error = "Назначьте вызываемый граф с собственными привязками.";
                return false;
            }
            if (kind == ReactionKind.SwitchEnvironment)
            {
                if (!string.IsNullOrWhiteSpace(locationScenePath) && locationScenePath.EndsWith(".unity")) return true;
                error = "Назначьте сцену заранее загруженного окружения.";
                return false;
            }
            if (kind == ReactionKind.Pause)
            {
                if (float.IsNaN(pauseDuration) || float.IsInfinity(pauseDuration) ||
                    pauseDuration < 0 || pauseDuration > int.MaxValue / 1000d)
                { error = "Задайте длительность паузы от 0 до 2147483 секунд."; return false; }
                return true;
            }
            if (kind == ReactionKind.LoadSegment)
            {
                if (string.IsNullOrWhiteSpace(locationScenePath) || !locationScenePath.EndsWith(".unity") ||
                    string.IsNullOrWhiteSpace(arrivalMarker) || !(graph is ReactionGraph segmentGraph) ||
                    !segmentGraph.HasObjectKey(objectKey))
                { error = "Назначьте сцену сегмента, точку соединения и имя входного маркера."; return false; }
                return true;
            }
            if (kind == ReactionKind.ChangeLighting)
            {
                if (!(graph is ReactionGraph lightingGraph) || !lightingGraph.HasObjectKey(objectKey))
                { error = "Выберите объект с компонентом LightingGroup."; return false; }
                if (float.IsNaN(lightingBrightness) || float.IsInfinity(lightingBrightness) || lightingBrightness < 0 ||
                    float.IsNaN(lightingDuration) || float.IsInfinity(lightingDuration) || lightingDuration < 0)
                { error = "Яркость и длительность должны быть конечными неотрицательными числами."; return false; }
                return true;
            }
            if (kind == ReactionKind.LookAtObject)
            {
                if (!(graph is ReactionGraph lookGraph) || !lookGraph.HasObjectKey(objectKey))
                { error = "Выберите объект, на который должен посмотреть игрок."; return false; }
                if (float.IsNaN(lookDuration) || float.IsInfinity(lookDuration) || lookDuration <= 0 ||
                    float.IsNaN(lookMaxSpeed) || float.IsInfinity(lookMaxSpeed) || lookMaxSpeed <= 0)
                { error = "Длительность и скорость поворота должны быть конечными положительными числами."; return false; }
                return true;
            }
            if (kind == ReactionKind.RunGraph)
            {
                if (reactionGraph != null && reactionGraph != graph) return true;
                error = "Назначьте другой граф реакций.";
                return false;
            }
            if (kind == ReactionKind.ObjectActivity && active &&
                (float.IsNaN(revealDuration) || float.IsInfinity(revealDuration) || revealDuration < 0 ||
                 float.IsNaN(revealDelay) || float.IsInfinity(revealDelay) || revealDelay < 0 ||
                 (revealDuration > 0 && revealShader == null)))
            { error = "Для проявления задайте шейдер и конечные неотрицательные время и задержку."; return false; }
            if ((kind == ReactionKind.ObjectInteractivity || kind == ReactionKind.CustomReaction) && string.IsNullOrEmpty(objectKey)) return true;
            if (kind == ReactionKind.StartHints || kind == ReactionKind.StopHints)
            {
                if (string.IsNullOrWhiteSpace(hintId))
                { error = "Задайте ID подсказки."; return false; }
                if (kind == ReactionKind.StopHints) return true;
                if (hintGraph == null || hintGraph == graph)
                { error = "Назначьте отдельный граф подсказки."; return false; }
                foreach (Node node in hintGraph.nodes)
                    if (node is ReactionNode action && (action.Kind == ReactionKind.StartHints || action.Kind == ReactionKind.ChangeLocation || action.Kind == ReactionKind.LoadSegment || action.Kind == ReactionKind.SwitchEnvironment || action.Kind == ReactionKind.PreloadSegment))
                    { error = "Граф подсказки не должен запускать таймеры или менять локацию."; return false; }
                return hintGraph.TryGetSequence(out _, out error);
            }
            if (kind == ReactionKind.AddInventoryItem || kind == ReactionKind.ConsumeInventoryItem)
            {
                if (item != null && item.IsValid) return true;
                error = "Назначьте предмет для добавления в инвентарь.";
                return false;
            }
            if (kind == ReactionKind.ObjectActivity || kind == ReactionKind.ObjectInteractivity || kind == ReactionKind.CustomReaction || kind == ReactionKind.StopAnimation || kind == ReactionKind.PlayAnimation)
            {
                if (graph is ReactionGraph reaction && reaction.HasObjectKey(objectKey)) return true;
                error = "Выберите объект из списка объектов графа.";
                return false;
            }
            if (kind == ReactionKind.SetCustomVariable)
            {
                if (variableBank != null && variableBank.Find(variableId) != null) return true;
                error = "Выберите существующую переменную из банка.";
                return false;
            }
            if (kind == ReactionKind.ChangeLocation)
            {
                if (string.IsNullOrWhiteSpace(locationScenePath) || !locationScenePath.EndsWith(".unity"))
                { error = "Назначьте сцену следующей локации."; return false; }
                return true;
            }
            if (kind == ReactionKind.StoryText)
            {
                if (textGraph == null) { error = "Назначьте граф текста."; return false; }
                return textGraph.TryGetSequence(out _, out error);
            }
            if (kind == ReactionKind.Memory)
            {
                if (MarkMemoryViewed && variableBank.Find(variableId)?.Type != CustomVariableType.Boolean)
                { error = "Выберите логическую переменную для отметки просмотра."; return false; }
                if (memoryGraph == null || string.IsNullOrWhiteSpace(memoryId))
                { error = "Назначьте граф воспоминания и его ID."; return false; }
                return memoryGraph.TryGetSequence(out _, out error) &&
                    (firstCompletionText == null || firstCompletionText.TryGetSequence(out _, out error));
            }
            error = "Неизвестный тип реакции.";
            return false;
        }
    }
}
