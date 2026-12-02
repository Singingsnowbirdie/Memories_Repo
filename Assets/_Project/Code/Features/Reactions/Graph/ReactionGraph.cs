using UnityEngine.Scripting.APIUpdating;
using System.Collections.Generic;
using System.Linq;
using XNode;

namespace Memories.Gameplay.Reactions
{
    [MovedFrom(true, sourceNamespace: "Memories.Gameplay.Triggers", sourceAssembly: "Memories.Gameplay", sourceClassName: "TriggerGraph")]
    public sealed class ReactionGraph : NodeGraph
    {
        [UnityEngine.SerializeField] private List<string> objectKeys = new List<string>();
        public IReadOnlyList<string> ObjectKeys => objectKeys;
        public bool HasObjectKey(string key) => !string.IsNullOrWhiteSpace(key) && objectKeys.Count(value => value == key) == 1;
        public bool RunOnce => nodes.OfType<ReactionStartNode>().FirstOrDefault()?.RunOnce ?? true;

        public bool TryGetSequence(out List<ReactionNode> actions, out string error)
        {
            validating ??= new HashSet<ReactionGraph>();
            if (!validating.Add(this))
            { actions = new List<ReactionNode>(); error = "Обнаружен циклический вызов графов реакций."; return false; }
            try { return ValidateSequence(out actions, out error); }
            finally { validating.Remove(this); }
        }

        [System.ThreadStatic] private static HashSet<ReactionGraph> validating;

        private bool ValidateSequence(out List<ReactionNode> actions, out string error)
        {
            actions = new List<ReactionNode>();
            error = null;
            if (nodes == null || nodes.Any(n => n == null) || nodes.OfType<ReactionStartNode>().Count() != 1)
            { error = "Нужно ровно одно «Начало»."; return false; }
            HashSet<Node> visited = new HashSet<Node>();
            HashSet<Node> active = new HashSet<Node>();
            if (!Visit(nodes.OfType<ReactionStartNode>().Single(), visited, active, actions, out error)) return false;
            foreach (ReactionHubNode hub in nodes.OfType<ReactionHubNode>())
            {
                HashSet<Node> occupied = new HashSet<Node>();
                foreach (string port in hub.Branches)
                {
                    HashSet<Node> branch = CollectPath(Next(hub, port));
                    if (branch.Overlaps(occupied))
                    { error = "Ветки хаба должны быть независимыми: общие действия между ветками запрещены."; return false; }
                    occupied.UnionWith(branch);
                    foreach (ReactionNode action in branch.OfType<ReactionNode>())
                    {
                        List<ReactionNode> branchActions = new List<ReactionNode> { action };
                        if (action.Kind == ReactionKind.RunGraph)
                        {
                            if (!action.ReactionGraph.TryGetSequence(out List<ReactionNode> nested, out error)) return false;
                            branchActions.AddRange(nested);
                        }
                        if (branchActions.Any(a => a.Kind == ReactionKind.ChangeLocation || a.Kind == ReactionKind.SwitchEnvironment))
                        { error = "Переход в другую локацию нельзя запускать параллельно другим веткам хаба."; return false; }
                    }
                }
            }
            if (visited.Count != nodes.Count || (actions.Count == 0 && !nodes.OfType<ReactionConditionNode>().Any()))
            { error = "Добавьте реакции и подключите все ноды к графу."; return false; }
            return true;
        }

        public static Node Next(Node node, string outputName = "next")
        {
            NodePort output = node.GetOutputPort(outputName);
            return output != null && output.ConnectionCount > 0 ? output.GetConnection(0)?.node : null;
        }

        private static HashSet<Node> CollectPath(Node start)
        {
            HashSet<Node> result = new HashSet<Node>();
            Stack<Node> pending = new Stack<Node>();
            pending.Push(start);
            while (pending.Count > 0)
            {
                Node node = pending.Pop();
                if (node == null || !result.Add(node)) continue;
                foreach (NodePort output in node.Outputs)
                    foreach (NodePort input in output.GetConnections()) pending.Push(input.node);
            }
            return result;
        }

        private bool Visit(Node node, HashSet<Node> visited, HashSet<Node> active,
            List<ReactionNode> actions, out string error)
        {
            error = null;
            if (node == null || !nodes.Contains(node) || node.graph != this || active.Contains(node))
            { error = "В графе цикл или ссылка на чужую ноду."; return false; }
            if (!visited.Add(node)) return true;
            active.Add(node);
            if (node is ReactionNode action)
            {
                if (!action.Validate(out error)) return false;
                actions.Add(action);
                if (action.Kind == ReactionKind.RunGraph)
                {
                    if (!action.ReactionGraph.TryGetSequence(out List<ReactionNode> nested, out error)) return false;
                    actions.AddRange(nested);
                }
            }
            else if (node is ReactionConditionNode condition)
            {
                if (!condition.Validate(out error)) return false;
            }
            else if (node is ReactionRandomNode random)
            {
                if (!random.Validate(out error)) return false;
            }
            else if (node is ReactionHubNode hub)
            {
                if (!hub.Validate(out error)) return false;
            }
            else if (!(node is ReactionStartNode))
            { error = "Неподдерживаемая нода в графе реакций."; return false; }

            string[] outputs = node is ReactionHubNode hubNode ? hubNode.Branches.ToArray()
                : node is ReactionRandomNode randomNode
                ? randomNode.Choices.Select(choice => choice.PortName).ToArray()
                : node is ReactionConditionNode ? new[] { "ifPresent", "ifAbsent" } : new[] { "next" };
            foreach (string field in outputs)
            {
                NodePort output = node.GetOutputPort(field);
                if (output != null && output.ConnectionCount == 0) continue;
                NodePort input = output?.ConnectionCount == 1 ? output.GetConnection(0) : null;
                if (input == null || input.fieldName != "previous" || !input.IsInput || !input.GetConnections().Contains(output))
                { error = "Выход должен быть свободен или соединён со входом одной следующей ноды."; return false; }
                if (node is ReactionNode transition && transition.Kind == ReactionKind.ChangeLocation)
                { error = "Переход в локацию должен быть последней реакцией ветки."; return false; }
                if (!Visit(input.node, visited, active, actions, out error)) return false;
            }
            active.Remove(node);
            return true;
        }
    }
}
