using System;
using System.Collections.Generic;
using UnityEngine;

namespace Memories.Gameplay.Reactions
{
    [Serializable]
    public sealed class CustomReactionBinding
    {
        [SerializeField] private string key;
        [SerializeField] private CustomReaction reaction;
        public CustomReactionBinding(string key, CustomReaction reaction) { this.key = key; this.reaction = reaction; }

        public static bool TryResolve(IReadOnlyList<CustomReactionBinding> bindings, string key, out CustomReaction reaction)
        {
            reaction = null;
            bool found = false;
            if (bindings == null) return false;
            foreach (CustomReactionBinding binding in bindings)
            {
                if (binding == null || (binding.key ?? "") != (key ?? "")) continue;
                if (found) { reaction = null; return false; }
                found = true;
                reaction = binding.reaction;
            }
            return reaction != null && reaction.isActiveAndEnabled;
        }
    }

    [Serializable]
    public sealed class ReactionObjectBinding
    {
        [SerializeField] private string key;
        [SerializeField] private GameObject target;
        public ReactionObjectBinding(string key, GameObject target) { this.key = key; this.target = target; }
        private GameObject[] targets;
        public static ReactionObjectBinding ForArray(string key, GameObject[] targets) =>
            new ReactionObjectBinding(key, null) { targets = targets ?? Array.Empty<GameObject>() };

        public static bool TryResolveArray(IReadOnlyList<ReactionObjectBinding> bindings, string key,
            out IReadOnlyList<GameObject> targets)
        {
            targets = null;
            if (bindings == null || string.IsNullOrWhiteSpace(key)) return false;
            bool found = false;
            foreach (ReactionObjectBinding binding in bindings)
            {
                if (binding == null || binding.key != key) continue;
                if (found) { targets = null; return false; }
                found = true;
                if (binding.targets != null) targets = binding.targets;
                else if (binding.target != null) targets = new[] { binding.target };
            }
            return found && targets != null;
        }

        public static bool TryResolve(IReadOnlyList<ReactionObjectBinding> bindings, string key, out GameObject target)
        {
            target = null;
            bool found = false;
            if (bindings == null || string.IsNullOrWhiteSpace(key)) return false;
            foreach (ReactionObjectBinding binding in bindings)
            {
                if (binding == null || binding.key != key) continue;
                if (found) { target = null; return false; }
                found = true;
                target = binding.target;
            }
            return target != null;
        }
    }
}
