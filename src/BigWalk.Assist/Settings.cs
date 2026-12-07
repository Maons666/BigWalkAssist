using BepInEx.Configuration;
using UnityEngine;

namespace BigWalk.Assist;

internal sealed class Settings
{
    public readonly ConfigEntry<bool> Laser;
    public readonly ConfigEntry<KeyCode> LaserKey;
#if !LASER_ONLY
    public readonly ConfigEntry<bool> Map, Terrain, Team, Goals, Keys, Progress, Completed;
    public readonly ConfigEntry<KeyCode> MapKey, PinKey;
    public readonly ConfigEntry<bool> Night, Movement;
    public readonly ConfigEntry<float> Speed, Jump, Brightness;
    public readonly ConfigEntry<KeyCode> NightKey, MovementKey;
#endif
    private readonly ConfigFile _file;

    public Settings(ConfigFile file)
    {
        _file = file;
        Laser = file.Bind("PocketLaser", "Enabled", true, "Enable the temporary laser pointer hotkey. Recalled on interaction; never dropped or saved.");
        LaserKey = file.Bind("Keys", "TogglePocketLaser", KeyCode.L);
#if !LASER_ONLY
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
        Night = file.Bind("NightVision", "Enabled", false, "Local fill light and exposure adjustment.");
        Brightness = file.Bind("NightVision", "Brightness", 1.2f, new ConfigDescription("Night vision brightness.", new AcceptableValueRange<float>(0.5f, 3)));
        Movement = file.Bind("Movement", "Enabled", false, "Modify only the local player's movement tuning.");
        Speed = file.Bind("Movement", "SpeedMultiplier", 1.6f, new ConfigDescription("Movement speed multiplier.", new AcceptableValueRange<float>(1, 3)));
        Jump = file.Bind("Movement", "JumpMultiplier", 1.5f, new ConfigDescription("Jump force multiplier.", new AcceptableValueRange<float>(1, 2.5f)));
        NightKey = file.Bind("Keys", "ToggleNightVision", KeyCode.F8);
        MovementKey = file.Bind("Keys", "ToggleMovement", KeyCode.F9);
#endif
    }

    public void Save() => _file.Save();

    public BigWalk.Shared.AssistOptions Snapshot() => new()
    {
        Laser = Laser.Value,
#if !LASER_ONLY
        Map = Map.Value, Terrain = Terrain.Value, Team = Team.Value,
        Goals = Goals.Value, Keys = Keys.Value, Progress = Progress.Value, Completed = Completed.Value,
        Night = Night.Value, Movement = Movement.Value, Speed = Speed.Value, Jump = Jump.Value, Brightness = Brightness.Value
#endif
    };

    public void Apply(BigWalk.Shared.AssistOptions options)
    {
        options.Normalize();
        var saveEach = _file.SaveOnConfigSet;
        _file.SaveOnConfigSet = false;
        try
        {
            Laser.Value = options.Laser;
#if !LASER_ONLY
            Map.Value = options.Map; Terrain.Value = options.Terrain; Team.Value = options.Team;
            Goals.Value = options.Goals; Keys.Value = options.Keys; Progress.Value = options.Progress;
            Completed.Value = options.Completed;
            Night.Value = options.Night; Movement.Value = options.Movement;
            Speed.Value = options.Speed; Jump.Value = options.Jump; Brightness.Value = options.Brightness;
#endif
        }
        finally { _file.SaveOnConfigSet = saveEach; }
        Save();
    }
}
