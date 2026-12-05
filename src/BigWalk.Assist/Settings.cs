using BepInEx.Configuration;
using UnityEngine;

namespace BigWalk.Assist;

internal sealed class Settings
{
    public readonly ConfigEntry<bool> Map, Terrain, Team, TeamLabels, Goals, Keys, Progress, Completed, Night, Movement;
    public readonly ConfigEntry<float> Radius, MapSize, Speed, Jump, Brightness;
    public readonly ConfigEntry<KeyCode> MapKey, NightKey, MovementKey, PinKey;
    private readonly ConfigFile _file;

    public Settings(ConfigFile file)
    {
        _file = file;
        Map = file.Bind("Map", "Enabled", true, "Enable the full-screen map, opened with M. Hidden during normal gameplay.");
        Terrain = file.Bind("Map", "RenderTerrain", true, "Render terrain only while the map is open. Disable for a lightweight radar.");
        Radius = file.Bind("Map", "RadiusMetres", 150f, new ConfigDescription("Legacy radius retained for configuration compatibility. Locate Me now moves the center without changing zoom.", new AcceptableValueRange<float>(30, 600)));
        MapSize = file.Bind("Map", "SizePixels", 300f, new ConfigDescription("Minimap size at a 900-pixel screen height; scales with the UI.", new AcceptableValueRange<float>(220, 440)));
        Team = file.Bind("Team", "Enabled", true, "Show teammates on the map and in the nearby-player list.");
        TeamLabels = file.Bind("Team", "WorldLabels", true, "Show teammate names and distances over the game view.");
        Goals = file.Bind("Goals", "RewardLocations", true, "Show reward/challenge locations from the game's own coordinate data.");
        Keys = file.Bind("Goals", "KeyMechanisms", true, "Show reward collection sites, large keys, key cutting stations and key locks.");
        Progress = file.Bind("Goals", "ProgressMachines", false, "Also show loaded progress machines; these are individual puzzle steps.");
        Completed = file.Bind("Goals", "ShowStashedRewards", false, "Include rewards already stashed.");
        Night = file.Bind("NightVision", "Enabled", false, "Local fill light and exposure adjustment.");
        Brightness = file.Bind("NightVision", "Brightness", 1.2f, new ConfigDescription("Night vision brightness.", new AcceptableValueRange<float>(0.5f, 3f)));
        Movement = file.Bind("Movement", "Enabled", false, "Modify the local player's movement tuning.");
        Speed = file.Bind("Movement", "SpeedMultiplier", 1.6f, new ConfigDescription("Walking, sprinting, crouching and swimming speed multiplier.", new AcceptableValueRange<float>(1, 3)));
        Jump = file.Bind("Movement", "JumpMultiplier", 1.5f, new ConfigDescription("Jump force multiplier, not a height multiplier.", new AcceptableValueRange<float>(1, 2.5f)));
        MapKey = file.Bind("Keys", "ToggleMap", KeyCode.M);
        if (MapKey.Value == KeyCode.F7) MapKey.Value = KeyCode.M;
        NightKey = file.Bind("Keys", "ToggleNightVision", KeyCode.F8);
        MovementKey = file.Bind("Keys", "ToggleMovement", KeyCode.F9);
        PinKey = file.Bind("Keys", "AddPin", KeyCode.F10);
    }

    public void Save() => _file.Save();

    public BigWalk.Shared.AssistOptions Snapshot() => new()
    {
        Map = Map.Value, Terrain = Terrain.Value, Team = Team.Value, TeamLabels = TeamLabels.Value,
        Goals = Goals.Value, Keys = Keys.Value, Progress = Progress.Value, Completed = Completed.Value,
        Night = Night.Value, Movement = Movement.Value, Radius = Radius.Value, MapSize = MapSize.Value,
        Speed = Speed.Value, Jump = Jump.Value, Brightness = Brightness.Value
    };

    public void Apply(BigWalk.Shared.AssistOptions options)
    {
        options.Normalize();
        var saveEach = _file.SaveOnConfigSet;
        _file.SaveOnConfigSet = false;
        try
        {
            Map.Value = options.Map; Terrain.Value = options.Terrain; Team.Value = options.Team;
            TeamLabels.Value = options.TeamLabels; Goals.Value = options.Goals; Keys.Value = options.Keys; Progress.Value = options.Progress;
            Completed.Value = options.Completed; Night.Value = options.Night; Movement.Value = options.Movement;
            Radius.Value = options.Radius; MapSize.Value = options.MapSize; Speed.Value = options.Speed;
            Jump.Value = options.Jump; Brightness.Value = options.Brightness;
        }
        finally { _file.SaveOnConfigSet = saveEach; }
        Save();
    }
}
