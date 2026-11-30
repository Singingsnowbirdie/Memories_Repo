using System;
using Memories.Gameplay.Reactions;
using UnityEngine;

namespace Memories.Bootstrap
{
    [Serializable]
    public sealed class ParkCinemaBindings
    {
        [Header("ПЕРСОНАЖИ"), Space]
        public GameObject lily, cashier;
        public GameObject entranceLily;
        [Header("ОСВЕЩЕНИЕ ПОДХОДА"), Space]
        public LightingGroup approachLighting;
        [Header("ПРЕДМЕТЫ"), Space]
        public Memories.Gameplay.Interaction.QuestItem tickets, bouquetItem;
        [Header("ОСВЕЩЕНИЕ КИНОТЕАТРА И СКАМЕЙКИ"), Space]
        public LightingGroup cinemaLighting, benchLighting;
    }
}
