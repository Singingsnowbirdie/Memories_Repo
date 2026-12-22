using UnityEngine;

namespace Memories.Gameplay
{
    public sealed class AmbientLightingConfig : ScriptableObject
    {
        [System.Serializable]
        private struct Profile
        {
            [SerializeField, InspectorName("Освещённость (%)"), Range(0, 100)] private float percent;
            [SerializeField, InspectorName("Оттенок"), ColorUsage(false)] private Color tint;

            public Profile(float percent, Color tint)
            {
                this.percent = percent;
                this.tint = tint;
            }

            public Color LinearColor()
            {
                // Оттенок меняет пропорции каналов, процент задаёт яркость относительно прежнего света.
                Color linear = tint.linear;
                float luminance = Luminance(linear);
                return luminance > 0f ? linear * (0.01f * percent * ReferenceLuminance / luminance) : Color.black;
            }
        }

        private static float Luminance(Color color) => 0.2126f * color.r + 0.7152f * color.g + 0.0722f * color.b;
        private static readonly float ReferenceLuminance = Luminance(new Color(0.25f, 0.28f, 0.33f).linear);

        [SerializeField, InspectorName("Переход (сек.)"), Min(0)] private float transitionSeconds = 1.5f;
        [SerializeField, InspectorName("Шоссе")] private Profile highway = new Profile(0, new Color(0.72f, 0.84f, 1f));
        [SerializeField, InspectorName("Дом")] private Profile house = new Profile(40, Color.white);
        [SerializeField, InspectorName("Двор")] private Profile backyard = new Profile(20, new Color(0.75f, 0.86f, 1f));
        [SerializeField, InspectorName("Гараж")] private Profile garage = new Profile(25, new Color(0.87f, 0.92f, 1f));
        [SerializeField, InspectorName("Школа")] private Profile school = new Profile(30, new Color(0.81f, 0.9f, 1f));
        [SerializeField, InspectorName("Парк")] private Profile park = new Profile(15, new Color(0.82f, 0.78f, 1f));
        [SerializeField, InspectorName("Ангар")] private Profile hangar = new Profile(20, new Color(0.78f, 0.88f, 1f));

        internal float TransitionSeconds => transitionSeconds;

        internal Color LinearColor(string location) => location switch
        {
            "Highway" => highway.LinearColor(),
            "House" => house.LinearColor(),
            "Backyard" => backyard.LinearColor(),
            "Garage" => garage.LinearColor(),
            "School" => school.LinearColor(),
            "Park" => park.LinearColor(),
            "Hangar" => hangar.LinearColor(),
            _ => throw new System.ArgumentException("Нет настроек освещения для " + location)
        };
    }
}
