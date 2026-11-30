using System;
using Memories.Gameplay.Reactions;
using UnityEngine;

namespace Memories.Bootstrap
{
    [Serializable]
    public sealed class ParkCafeBindings
    {
        [Header("ПЕРЕМЕННЫЕ КАФЕ"), Space]
        public CustomVariableBank variables;
        [Header("ЗАКАЗ И ВЗАИМОДЕЙСТВИЕ"), Space]
        public Memories.Gameplay.Interaction.QuestItem receipt;
        public Memories.Gameplay.Interaction.ReactionInteractable lily, truck, coffeeOne, coffeeTwo, napkin;
        public GameObject order;
        [Header("ОСВЕЩЕНИЕ КАФЕ И ОЗЕРА"), Space]
        public LightingGroup lighting;
        public LightingGroup lakeLighting;
        [Header("ПРИЧАЛ"), Space]
        public CustomVariableBank dockVariables;
        public Memories.Gameplay.Interaction.ReactionInteractable dockLily, dockBoat;
        [Header("БЕСЕДКА"), Space]
        public Memories.Gameplay.Interaction.ReactionInteractable gazeboLily;
        public LightingGroup gazeboLighting;
        [Header("ВЫХОД ИЗ ПАРКА"), Space]
        public Memories.Gameplay.Interaction.ReactionInteractable exitLily, exitBin;
        public Memories.Gameplay.Interaction.ReactionInteractable[] bouquetBins;
        public LightingGroup exitLighting;
        public Memories.Gameplay.Interaction.QuestItem returnedBouquet;
        public GameObject discardedBouquet;
        public SceneAnimation exitGate;
    }
}
