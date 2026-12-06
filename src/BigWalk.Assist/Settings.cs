using BepInEx.Configuration;
using UnityEngine;

namespace BigWalk.Assist;

internal sealed class Settings
{
    public readonly ConfigEntry<bool> Map, Terrain, Team, Goals, Keys, Progress, Completed;
    public readonly ConfigEntry<KeyCode> MapKey, PinKey;
    private readonly ConfigFile _file;

    public Settings(ConfigFile file)
    {
        _file = file;
        Map = file.Bind("Map", "Enabled", true, "Enable the full-screen map, opened with M. Hidden during normal gameplay.");
        Terrain = file.Bind("Map", "RenderTerrain", true, "Render terrain only while the map is open. Disable for a lightweight radar.");
        Team = file.Bind("Team", "Enabled", true, "Show teammates on the map and in the nearby-player list.");
        Goals = file.Bind("Goals", "RewardLocations", true, "Show reward/challenge locations from the game's own coordinate data.");
        Keys = file.Bind("Goals", "KeyMechanisms", true, "Show reward collection sites, large keys, key cutting stations and key locks.");
        Progress = file.Bind("Goals", "ProgressMachines", false, "Also show loaded progress machines; these are individual puzzle steps.");
        Completed = file.Bind("Goals", "ShowStashedRewards", false, "Include rewards already stashed.");
        MapKey = file.Bind("Keys", "ToggleMap", KeyCode.M);
        if (MapKey.Value == KeyCode.F7) MapKey.Value = KeyCode.M;
        PinKey = file.Bind("Keys", "AddPin", KeyCode.F10);
    }

    public void Save() => _file.Save();

    public BigWalk.Shared.AssistOptions Snapshot() => new()
    {
        Map = Map.Value, Terrain = Terrain.Value, Team = Team.Value,
        Goals = Goals.Value, Keys = Keys.Value, Progress = Progress.Value, Completed = Completed.Value
    };

    public void Apply(BigWalk.Shared.AssistOptions options)
    {
        var saveEach = _file.SaveOnConfigSet;
        _file.SaveOnConfigSet = false;
        try
        {
            Map.Value = options.Map; Terrain.Value = options.Terrain; Team.Value = options.Team;
            Goals.Value = options.Goals; Keys.Value = options.Keys; Progress.Value = options.Progress;
            Completed.Value = options.Completed;
        }
        finally { _file.SaveOnConfigSet = saveEach; }
        Save();
    }
}
