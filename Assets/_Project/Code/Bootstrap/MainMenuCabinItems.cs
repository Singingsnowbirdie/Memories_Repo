using Memories.Gameplay;
using Memories.Gameplay.Reactions;
using UnityEngine;

namespace Memories.Bootstrap
{
    [DisallowMultipleComponent]
    public sealed class MainMenuCabinItems : MonoBehaviour
    {
        [System.Serializable]
        private sealed class Inspection
        {
            public GameObject item;
            public CustomVariableBank bank;
            public string variableId;
            public bool requiredValue = true;
        }

        [SerializeField] private Inspection[] inspections = System.Array.Empty<Inspection>();
        [SerializeField] private GameObject thermos;

#if UNITY_EDITOR
        [SerializeField, InspectorName("Показать все предметы в Play Mode")]
        private bool previewAllItems = true;
#endif

        private void OnEnable()
        {
#if UNITY_EDITOR
            if (previewAllItems)
            {
                foreach (Inspection inspection in inspections)
                {
                    if (inspection.item != null) inspection.item.SetActive(true);
                }
                if (thermos != null) thermos.SetActive(true);
                return;
            }
#endif
            Apply(new GameSaveService(GameSaveService.DefaultDirectory));
        }

        private void Apply(GameSaveService save)
        {
            CustomVariableStore variables = new CustomVariableStore(save);
            foreach (Inspection inspection in inspections)
            {
                if (inspection.item == null) continue;
                bool visible = inspection.bank != null &&
                    inspection.bank.Find(inspection.variableId)?.Type == CustomVariableType.Boolean &&
                    variables.Get(inspection.bank, inspection.variableId) == inspection.requiredValue;
                inspection.item.SetActive(visible);
            }

            // Hangar is the final location. Preloading it in Park does not change the save.
            if (thermos != null)
                thermos.SetActive(save.Location == "Assets/_Project/Locations/Hangar.unity");
        }
    }
}
