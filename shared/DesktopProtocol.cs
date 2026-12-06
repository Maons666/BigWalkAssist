#if NET6_0_OR_GREATER
#nullable disable
#endif
using System;
using System.Globalization;

namespace BigWalk.Shared
{
    public static class ReleaseInfo
    {
        public const string Version = "0.3.3-map.1";
        public const string AssemblyVersion = "0.3.3.1";
        public const string ProductName = "Big Walk Assist · Map";
        public const int Api = 2;
        public const string PluginId = "local.bigwalk.assist";
        public const string GameHash = "DF3F2DA21746121CFA3E1936615082492AED0B4DF8D6AF14FB70D960D035C478";
    }

    public sealed class AssistOptions
    {
        public bool Map = true, Terrain = true, Team = true, Goals = true, Keys = true;
        public bool Progress, Completed;
    }

    public sealed class DesktopRequest
    {
        public int Api = ReleaseInfo.Api;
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
            if (!IsId(request.Id) || request.Session != session) return "请求不属于当前游戏会话。";
            if (!Recent(request.Utc, now, 15)) return "请求已过期，请重新应用设置。";
            if (request.Operation == "options") return request.Options == null ? "缺少功能设置。" : null;
            if (request.Operation == "clear-pins") return null;
            return "不支持的操作。";
        }
    }
}
