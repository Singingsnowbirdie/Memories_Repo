using Memories.Gameplay.Reactions;
using UnityEngine;

namespace Memories.Bootstrap
{
    [AddComponentMenu("Memories/Locations/Backyard Bindings")]
    public sealed class BackyardBindings : LocationBindings
    {
        [field: SerializeField, InspectorName("Подсказки по запросу")]
        public ReactionGraph BackyardHints { get; private set; }

        [field: Header("ВХОД ИЗ ДОМА"), Space]
        [field: SerializeField, InspectorName("Двор: вход")] public Memories.Gameplay.Triggers.SceneTrigger BackyardEntrance { get; private set; }
        [field: SerializeField, InspectorName("Двор: освещение входа")] public Transform BackyardEntranceLighting { get; private set; }


        [field: Header("ПЕРЕХОД В ГАРАЖ"), Space]
        [field: SerializeField, InspectorName("Двор: соединение с гаражом")] public Transform GarageAttachment { get; private set; }


        [field: SerializeField, InspectorName("Двор: секции забора перед гаражом")] public GameObject[] GarageFenceSections { get; private set; }


        [field: Header("ПЕРЕМЕННЫЕ"), Space]
        [field: SerializeField] public CustomVariableBank BackyardVariables { get; private set; }

        [System.Serializable]
        private struct OptionalInspection
        {
            public Memories.Gameplay.Interaction.ReactionInteractable target;
            public string variableId;
        }

        [SerializeField] private OptionalInspection[] optionalInspections;

        public void RestoreOptionalInspections(CustomVariableStore variables, bool memoryViewed)
        {
            foreach (OptionalInspection inspection in optionalInspections)
                inspection.target.SetInteractionEnabled(memoryViewed && !variables.Get(BackyardVariables, inspection.variableId));
        }

        [field: Header("НАДПИСЬ НА ЗАБОРЕ"), Space]
        [field: SerializeField] public Memories.Gameplay.Interaction.ReactionInteractable FenceInscription { get; private set; }
        [field: SerializeField] public LightingGroup FenceInscriptionLighting { get; private set; }
        [field: SerializeField] public LightingGroup BenHomeLighting { get; private set; }
        [field: SerializeField] public LightingGroup FishingRodsLighting { get; private set; }
        [field: SerializeField] public LightingGroup BaseballEquipmentLighting { get; private set; }
        [field: SerializeField] public LightingGroup HoseLighting { get; private set; }
        [field: SerializeField] public LightingGroup BriefcaseLighting { get; private set; }
        [field: SerializeField] public LightingGroup BicycleLighting { get; private set; }
        [field: SerializeField] public LightingGroup SeatedBenLighting { get; private set; }
        [field: SerializeField] public LightingGroup WheelbarrowLighting { get; private set; }
        [field: SerializeField] public LightingGroup WatergunsLighting { get; private set; }
        [field: SerializeField] public LightingGroup BaseballCapLighting { get; private set; }


        [field: Header("БЕЙСБОЛЬНАЯ ПЛОЩАДКА"), Space]
        [field: SerializeField] public Memories.Gameplay.Interaction.QuestItem BaseballBat { get; private set; }


        [field: Header("ОКНО"), Space]
        [field: SerializeField] public GameObject IntactBaseballWindow { get; private set; }
        [field: SerializeField] public GameObject BrokenBaseballWindow { get; private set; }

        [field: Header("МАНЕКЕНЫ"), Space]
        [field: SerializeField] public GameObject BenPitcher { get; private set; }
        [field: SerializeField] public GameObject SeatedBen { get; private set; }


        [field: Header("СОЕДИНЕНИЕ С ДОМОМ"), Space]
        [field: SerializeField] public Transform ArrivalMarker { get; private set; }
        [field: SerializeField] public Transform[] ConnectionIslands { get; private set; }
        [field: SerializeField, InspectorName("Прожектор острова 6")] public Light IslandSixLight { get; private set; }
        [field: SerializeField] public Transform[] ConnectionHouses { get; private set; }

        protected override void ValidateBindings()
        {
            Require(BenPitcher, "Бен-питчер");
            Require(SeatedBen, "сидящий Бен");
            Require(BackyardVariables, "переменные двора");
            Require(FenceInscription, "надпись на заборе");
            Require(FenceInscriptionLighting, "освещение надписи на заборе");
            Require(BenHomeLighting, "освещение Бена у дома");
            Require(FishingRodsLighting, "освещение удочек");
            Require(BaseballEquipmentLighting, "освещение биты и мяча");
            Require(HoseLighting, "освещение шланга");
            Require(BriefcaseLighting, "освещение портфеля");
            Require(BicycleLighting, "освещение велосипеда");
            Require(SeatedBenLighting, "освещение Бена под деревом");
            Require(WheelbarrowLighting, "освещение тачки");
            Require(WatergunsLighting, "освещение водяных пистолетов");
            Require(BaseballCapLighting, "освещение кепки");
            Require(BaseballBat, "бита");
            Require(IntactBaseballWindow, "целое окно");
            Require(BrokenBaseballWindow, "разбитое окно");
            Require(BackyardEntrance, "вход во двор");
            Require(BackyardEntranceLighting, "освещение входа во двор");
            Require(GarageAttachment, "соединение с гаражом");
            Require(IslandSixLight, "прожектор острова 6");
        }
    }
}
