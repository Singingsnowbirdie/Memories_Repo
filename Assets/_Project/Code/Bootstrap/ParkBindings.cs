using Memories.Gameplay.Reactions;
using UnityEngine;

namespace Memories.Bootstrap
{
    [AddComponentMenu("Memories/Locations/Park Bindings")]
    public sealed class ParkBindings : LocationBindings
    {
        [field: SerializeField, InspectorName("Подсказки по запросу")]
        public ReactionGraph ParkHints { get; private set; }

        [field: Header("КИНОТЕАТР"), Space]
        [field: SerializeField]
        public ParkCinemaBindings ParkCinema { get; private set; }

        [field: Header("МИМЫ"), Space]
        [field: SerializeField]
        public ParkMimeBindings ParkMimes { get; private set; }

        [field: Header("КАФЕ И ПРОГУЛКА"), Space]
        [field: SerializeField]
        public ParkCafeBindings ParkCafe { get; private set; }

        protected override void ValidateBindings()
        {
            Require(ParkHints, "подсказки парка");
        }
    }
}
