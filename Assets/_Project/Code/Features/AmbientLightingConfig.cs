using UnityEngine;

namespace Memories.Gameplay
{
    public sealed class AmbientLightingConfig : ScriptableObject
    {
        [System.Serializable]
        private struct Profile
        {
            [SerializeField, InspectorName("Минимум (%)"), Range(0, 100)] private float minimum;
            [SerializeField, InspectorName("Максимум (%)"), Range(0, 100)] private float percent;
            [SerializeField, InspectorName("Оттенок"), ColorUsage(false)] private Color tint;

            public Profile(float minimum, float percent, Color tint)
            {
                this.minimum = minimum;
                this.percent = percent;
                this.tint = tint;
            }

            public (Color min, Color max) LinearRange()
            {
                // Оттенок меняет пропорции каналов, процент задаёт яркость относительно прежнего света.
                Color linear = tint.linear;
                float luminance = Luminance(linear);
                if (percent <= 0f) return (Color.black, Color.black);
                Color unit = (luminance > 0f ? linear / luminance : Color.white) * (0.01f * ReferenceLuminance);
                float lower = Mathf.Min(percent, Mathf.Max(0.1f, minimum));
                return (unit * lower, unit * percent);
            }
        }

        private static float Luminance(Color color) => 0.2126f * color.r + 0.7152f * color.g + 0.0722f * color.b;
        private static readonly float ReferenceLuminance = Luminance(new Color(0.25f, 0.28f, 0.33f).linear);

        [SerializeField, InspectorName("Переход (сек.)"), Min(0)] private float transitionSeconds = 1.5f;
        [SerializeField, InspectorName("Шоссе")] private Profile highway = new Profile(0, 0, new Color(0.72f, 0.84f, 1f));
        [SerializeField, InspectorName("Дом")] private Profile house = new Profile(8, 40, Color.white);
        [SerializeField, InspectorName("Двор")] private Profile backyard = new Profile(4, 20, new Color(0.75f, 0.86f, 1f));
        [SerializeField, InspectorName("Гараж")] private Profile garage = new Profile(0, 0, new Color(0.87f, 0.92f, 1f));
        [SerializeField, InspectorName("Школа")] private Profile school = new Profile(6, 30, new Color(0.81f, 0.9f, 1f));
        [SerializeField, InspectorName("Парк")] private Profile park = new Profile(3, 15, new Color(0.82f, 0.78f, 1f));
        [SerializeField, InspectorName("Ангар")] private Profile hangar = new Profile(4, 20, new Color(0.78f, 0.88f, 1f));

        internal float TransitionSeconds => transitionSeconds;

        internal (Color min, Color max) LinearRange(string location) => location switch
        {
            "Highway" => highway.LinearRange(),
            "House" => house.LinearRange(),
            "Backyard" => backyard.LinearRange(),
            "Garage" => garage.LinearRange(),
            "School" => school.LinearRange(),
            "Park" => park.LinearRange(),
            "Hangar" => hangar.LinearRange(),
            _ => throw new System.ArgumentException("Нет настроек освещения для " + location)
        };
    }
}
