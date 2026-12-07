using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Microsoft.Win32;
using BigWalk.Shared;

namespace BigWalk.Desktop
{
    internal static class Json
    {
        private static JavaScriptSerializer Serializer() { return new JavaScriptSerializer { MaxJsonLength = 1024 * 1024, RecursionLimit = 16 }; }
        public static string Serialize(object value) { return Serializer().Serialize(value); }
        public static T Parse<T>(string text) { return Serializer().Deserialize<T>(text); }
        public static T Clone<T>(T value) { return Parse<T>(Serialize(value)); }
        public static void Write(string path, object value) { AtomicFile.WriteText(path, Serialize(value)); }
    }

    public sealed class Preferences
    {
        public string GamePath = "";
        public AssistOptions Draft = new AssistOptions();
        public bool DraftPending;
    }

    internal static class AppPaths
    {
        public static string UserDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BigWalkAssist");
        public static string PreferenceFile { get { return Path.Combine(UserDirectory, "desktop-" + ReleaseInfo.Edition + ".json"); } }
        public static string LegacyPreferenceFile { get { return Path.Combine(UserDirectory, "desktop.json"); } }
        public static string Bridge(string game) { return Path.Combine(game, @"BepInEx\config\BigWalkAssist.Desktop"); }
        public static bool IsGame(string path)
        {
            return !String.IsNullOrWhiteSpace(path) && File.Exists(Path.Combine(path, "Big Walk.exe"))
                && File.Exists(Path.Combine(path, "GameAssembly.dll"))
                && File.Exists(Path.Combine(path, @"Big Walk_Data\il2cpp_data\Metadata\global-metadata.dat"));
        }
        public static string FindGame()
        {
            var libraries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (RegistryKey hive in new[] { Registry.CurrentUser, Registry.LocalMachine })
                foreach (string keyName in new[] { @"Software\Valve\Steam", @"SOFTWARE\WOW6432Node\Valve\Steam" })
                    try
                    {
                        using (RegistryKey key = hive.OpenSubKey(keyName))
                            if (key != null)
                                foreach (string property in new[] { "SteamPath", "InstallPath" })
                                { string value = key.GetValue(property) as string; if (!String.IsNullOrEmpty(value)) libraries.Add(value); }
                    }
                    catch (System.Security.SecurityException) { }
            foreach (string steam in libraries.ToArray())
            {
                string file = Path.Combine(steam, @"steamapps\libraryfolders.vdf");
                if (!File.Exists(file)) continue;
                foreach (Match match in Regex.Matches(AtomicFile.ReadText(file, 1024 * 1024), "\"path\"\\s+\"([^\"]+)\""))
                    libraries.Add(match.Groups[1].Value.Replace("\\\\", "\\"));
            }
            foreach (string library in libraries)
            {
                string candidate = Path.Combine(library, @"steamapps\common\Big Walk");
                if (IsGame(candidate)) return Path.GetFullPath(candidate);
            }
            return "";
        }
        public static bool IsRunning()
        {
            Process[] processes = Process.GetProcessesByName("Big Walk");
            bool running = processes.Length != 0;
            foreach (Process process in processes) process.Dispose();
            return running;
        }
    }

    internal sealed class GameConnection
    {
        public string GamePath = "";
        public DesktopState State;
        public bool Online;
        public string Error;
        public string PendingId, PendingSession, PendingOperation;
        public int PendingRevision;
        public DateTime Sent;

        public void Poll()
        {
            Online = false; Error = null;
            if (String.IsNullOrEmpty(GamePath)) return;
            string path = Path.Combine(AppPaths.Bridge(GamePath), "status.json");
            if (!File.Exists(path)) return;
            try
            {
                DesktopState incoming = Json.Parse<DesktopState>(AtomicFile.ReadText(path, 32768));
                if (incoming == null || !incoming.Alive || incoming.Options == null
                    || !Protocol.IsId(incoming.Session) || !Protocol.Recent(incoming.Utc, DateTime.UtcNow, 8)) return;
                using (Process process = Process.GetProcessById(incoming.ProcessId))
                    if (!String.Equals(Path.GetFullPath(process.MainModule.FileName), Path.Combine(Path.GetFullPath(GamePath), "Big Walk.exe"), StringComparison.OrdinalIgnoreCase)) return;
                if (incoming.Api != ReleaseInfo.Api) { Error = "请先退出游戏，再安装 / 更新组件。"; return; }
                if (incoming.Version != ReleaseInfo.Version) { Error = "组件版本不同，请关闭游戏后安装 / 更新。"; return; }
                incoming.Options.Normalize(); State = incoming; Online = true;
            }
            catch (IOException) { }
            catch (ArgumentException) { }
            catch (InvalidOperationException) { }
            catch (Exception ex) { Error = "读取连接状态失败：" + ex.Message; }
        }

        public void Send(string operation, AssistOptions options, int revision)
        {
            if (!Online || State == null) throw new InvalidOperationException("请启动游戏，等待插件连接后再应用。");
            if (PendingId != null) throw new InvalidOperationException("上一项设置仍在等待游戏确认。");
            var request = new DesktopRequest
            {
                Id = Guid.NewGuid().ToString("N"), Session = State.Session, Utc = DateTime.UtcNow.ToString("o"),
                Operation = operation, Options = options == null ? null : Json.Clone(options)
            };
            Json.Write(Path.Combine(AppPaths.Bridge(GamePath), "request.json"), request);
            PendingId = request.Id; PendingSession = request.Session; PendingOperation = operation;
            PendingRevision = revision; Sent = DateTime.UtcNow;
        }

        public bool Receive(out bool success, out string message)
        {
            success = false; message = null;
            if (PendingId == null) return false;
            if (Online && State.Session == PendingSession && State.LastCommandId == PendingId)
            { success = State.LastCommandOk; message = State.Message; return true; }
            if (Online && State.Session != PendingSession) { message = "游戏已重启，请重新应用设置。"; return true; }
            if ((DateTime.UtcNow - Sent).TotalSeconds > 10) { message = "游戏尚未确认设置，请检查连接后重新应用。"; return true; }
            return false;
        }
        public void ClearPending() { PendingId = PendingSession = PendingOperation = null; }
    }
}
