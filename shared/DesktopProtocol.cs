#if NET6_0_OR_GREATER
#nullable disable
#endif
using System;
using System.Globalization;

namespace BigWalk.Shared
{
    public static class ReleaseInfo
    {
#if LASER_ONLY
        public const string Version = "0.3.5-laser.1";
        public const string AssemblyVersion = "0.3.5.1";
        public const string ProductName = "Big Walk Assist · Laser";
        public const string Edition = "laser";
        public const string EditionLabel = "激光笔子版";
#else
        public const string Version = "0.3.5";
        public const string AssemblyVersion = "0.3.5.0";
        public const string ProductName = "Big Walk Assist";
        public const string Edition = "full";
        public const string EditionLabel = "完整版";
#endif
        public const int Api = 3;
        public const string PluginId = "local.bigwalk.assist";
        public const string GameHash = "DF3F2DA21746121CFA3E1936615082492AED0B4DF8D6AF14FB70D960D035C478";
    }

    public sealed class AssistOptions
    {
        public bool Laser = true;
#if !LASER_ONLY
        public bool Map = true, Terrain = true, Team = true, Goals = true, Keys = true;
        public bool Progress, Completed, Night, Movement;
        public float Speed = 1.6f, Jump = 1.5f, Brightness = 1.2f;
        public void Normalize()
        {
            Speed = Limit(Speed, 1, 3, 1.6f); Jump = Limit(Jump, 1, 2.5f, 1.5f);
            Brightness = Limit(Brightness, 0.5f, 3, 1.2f);
        }
        private static float Limit(float value, float min, float max, float fallback)
        { return Single.IsNaN(value) || Single.IsInfinity(value) ? fallback : Math.Max(min, Math.Min(max, value)); }
#else
        public void Normalize() { }
#endif
    }

    public sealed class DesktopRequest
    {
        public int Api = ReleaseInfo.Api;
        public string Version = ReleaseInfo.Version;
        public string Id, Session, Utc, Operation;
        public AssistOptions Options;
    }

    public sealed class DesktopState
    {
        public int Api = ReleaseInfo.Api;
        public string Version = ReleaseInfo.Version;
        public string Session, Utc, LastCommandId, Message;
        public int ProcessId, Teammates, Goals;
        public bool Alive, InWorld, LastCommandOk;
        public bool LaserActive;
        public string LaserStatus;
        public AssistOptions Options;
    }

    public static class Protocol
    {
        public static bool Recent(string value, DateTime now, double seconds)
        {
            DateTime timestamp;
            if (!DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out timestamp)) return false;
            double age = (now.ToUniversalTime() - timestamp.ToUniversalTime()).TotalSeconds;
            return age >= -3 && age <= seconds;
        }
        public static bool IsId(string value)
        { Guid id; return Guid.TryParseExact(value, "N", out id); }

        public static string Validate(DesktopRequest request, string session, DateTime now)
        {
            if (request == null || request.Api != ReleaseInfo.Api) return "桌面协议版本不匹配，请更新组件。";
            if (request.Version != ReleaseInfo.Version) return "程序与组件的版本或子版不匹配。";
            if (!IsId(request.Id) || request.Session != session) return "请求不属于当前游戏会话。";
            if (!Recent(request.Utc, now, 15)) return "请求已过期，请重新应用设置。";
            if (request.Operation == "options") return request.Options == null ? "缺少功能设置。" : null;
            if (request.Operation == "recall-laser") return null;
#if !LASER_ONLY
            if (request.Operation == "clear-pins") return null;
#endif
            return "不支持的操作。";
        }
    }
}
