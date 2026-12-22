using Memories.Gameplay;

namespace Memories.Bootstrap
{
    public sealed class LocationProgressStore
    {
        public GameSaveService Save { get; }
        public string ScenePath => Save.Location;
        public TesterCheckpoint? Checkpoint => System.Enum.IsDefined(typeof(TesterCheckpoint), Save.Checkpoint)
            ? (TesterCheckpoint)Save.Checkpoint : null;

        public LocationProgressStore(bool persist, bool newCheckpoint = false)
        {
            Save = new GameSaveService(persist ? GameSaveService.DefaultDirectory : null, newCheckpoint);
        }

        public void SaveCheckpoint(string scenePath, TesterCheckpoint checkpoint) =>
            Save.SetLocation(scenePath, (int)checkpoint);

        public void SaveLocation(string scenePath)
        {
            Save.SetLocation(scenePath);
            Save.Flush();
        }

        public void SaveHouse() => SaveLocation(TestLocationLauncher.HousePath);
    }
}
