using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;

namespace BigWalk.Assist;

[BepInPlugin(Id, "Big Walk Assist", Version)]
public sealed class Plugin : BasePlugin
{
    public const string Id = "local.bigwalk.assist";
    public const string Version = BigWalk.Shared.ReleaseInfo.Version;
    internal static Settings Options = null!;
    internal static ManualLogSource Logger = null!;
    private AssistBehaviour? _behaviour;

    public override void Load()
    {
        Logger = Log;
        Options = new Settings(Config);
        _behaviour = AddComponent<AssistBehaviour>();
        Log.LogInfo($"Big Walk Assist {Version} loaded. M world map / F8 night vision / F9 movement / F10 pin. Settings are in the desktop EXE.");
    }

    public override bool Unload()
    {
        if (_behaviour) UnityEngine.Object.Destroy(_behaviour);
        return true;
    }
}
