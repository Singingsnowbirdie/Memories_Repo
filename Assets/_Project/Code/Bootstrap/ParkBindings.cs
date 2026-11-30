using UnityEngine;

namespace Memories.Bootstrap
{
    [AddComponentMenu("Memories/Locations/Park Bindings")]
    public sealed class ParkBindings : LocationBindings
    {
        [field: Header("КИНОТЕАТР"), Space]
        [field: SerializeField]
        public ParkCinemaBindings ParkCinema { get; private set; }

        [field: Header("МИМЫ"), Space]
        [field: SerializeField]
        public ParkMimeBindings ParkMimes { get; private set; }

        [field: Header("КАФЕ И ПРОГУЛКА"), Space]
        [field: SerializeField]
        public ParkCafeBindings ParkCafe { get; private set; }
    }
}
