using System;
using Memories.Gameplay.Reactions;
using UnityEngine;

namespace Memories.Bootstrap
{
    [Serializable]
    public sealed class ParkMimeBindings
    {
        [Header("ПЕРСОНАЖИ"), Space]
        public GameObject lily, cafeLily;
        [Header("ПРЕДМЕТЫ И ВЗАИМОДЕЙСТВИЕ"), Space]
        public Memories.Gameplay.Interaction.ReactionInteractable suitcase;
        public Memories.Gameplay.Interaction.QuestItem pendants, tickets;
        [Header("ОСВЕЩЕНИЕ"), Space]
        public LightingGroup lighting, cafeLighting;
    }
}
