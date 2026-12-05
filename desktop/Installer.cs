using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using BigWalk.Shared;

namespace BigWalk.Desktop
{
    public sealed class PackageFile { public string Relative, Entry, Sha256, Kind; }
    public sealed class PackageManifest { public string Version; public List<PackageFile> Files = new List<PackageFile>(); }
    public sealed class InstalledFile { public string Relative, Kind, Sha256, PreviousSha256; }
    public sealed class InstallRecord
    {
        public string PluginId = ReleaseInfo.PluginId;
        public string GamePath;
        public List<InstalledFile> Files = new List<InstalledFile>();
    }
    internal sealed class PlannedFile { public PackageFile File; public byte[] Bytes; public bool Write; }

    internal static class Installer
    {
        public const string PluginFile = @"BepInEx\plugins\BigWalk.Assist\BigWalk.Assist.dll";
        private const string RecordFile = ".bigwalk-assist-install.json";

        public static string Hash(byte[] bytes)
        { using (SHA256 sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", ""); }
        public static string FileHash(string path)
        {
            using (SHA256 sha = SHA256.Create())
            using (FileStream stream = File.OpenRead(path)) return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "");
        }
        public static string InRoot(string root, string relative)
        {
            if (String.IsNullOrWhiteSpace(relative) || Path.IsPathRooted(relative) || relative.Contains(':')) throw new InvalidDataException("组件路径无效。");
            string fullRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string target = Path.GetFullPath(Path.Combine(fullRoot, relative));
            if (!target.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("组件路径超出游戏目录。");
            string check = target;
            while (!String.Equals(check.TrimEnd('\\'), fullRoot.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
            {
                if ((File.Exists(check) || Directory.Exists(check)) && (File.GetAttributes(check) & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidDataException("组件路径包含目录链接，请使用实际游戏目录：" + relative);
                check = Path.GetDirectoryName(check);
            }
            return target;
        }

        public static PackageManifest Manifest()
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("BigWalk.PayloadManifest.json"))
            using (StreamReader reader = new StreamReader(stream)) return Json.Parse<PackageManifest>(reader.ReadToEnd());
        }
        private static void RequireGame(string root, bool checkVersion)
        {
            if (!AppPaths.IsGame(root)) throw new InvalidOperationException("请选择包含 Big Walk.exe 的完整游戏目录。");
            if (AppPaths.IsRunning()) throw new InvalidOperationException("请先退出 Big Walk，再安装、更新或卸载。");
            if (checkVersion && FileHash(Path.Combine(root, "GameAssembly.dll")) != ReleaseInfo.GameHash)
                throw new InvalidOperationException("游戏版本与本工具适配的 Steam build 25723723 不一致，请先更新工具。");
        }

        private static InstallRecord ReadRecord(string root, PackageManifest manifest)
        {
            string path = InRoot(root, RecordFile);
            var record = File.Exists(path) ? Json.Parse<InstallRecord>(AtomicFile.ReadText(path, 1024 * 1024)) : new InstallRecord { GamePath = root };
            if (record == null || record.PluginId != ReleaseInfo.PluginId || record.Files == null
                || !String.Equals(Path.GetFullPath(record.GamePath), root, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("安装清单与当前目录不匹配。");
            var permitted = new HashSet<string>(manifest.Files.Select(f => f.Relative), StringComparer.OrdinalIgnoreCase);
            var duplicates = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (InstalledFile file in record.Files)
            {
                InRoot(root, file.Relative);
                if (!permitted.Contains(file.Relative) || !duplicates.Add(file.Relative) || String.IsNullOrEmpty(file.Sha256)
                    || (file.Kind != "loader" && file.Kind != "plugin")) throw new InvalidDataException("安装清单包含未知或重复组件。");
                var expected = manifest.Files.First(f => String.Equals(f.Relative, file.Relative, StringComparison.OrdinalIgnoreCase));
                if (file.Kind != expected.Kind) throw new InvalidDataException("安装清单组件类型不匹配。");
            }
            return record;
        }
        private static bool OwnedHash(InstalledFile file, string hash)
        { return file != null && (file.Sha256 == hash || file.PreviousSha256 == hash); }

        public static string Install(string gamePath)
        {
            string root = Path.GetFullPath(gamePath).TrimEnd('\\');
            RequireGame(root, true);
            var manifest = Manifest();
            var record = ReadRecord(root, manifest);
            var plan = new List<PlannedFile>();
            // Read and verify the entire payload and every destination before writing.
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("BigWalk.Payload.zip"))
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Read))
                foreach (PackageFile file in manifest.Files)
                {
                    string destination = InRoot(root, file.Relative);
                    ZipArchiveEntry entry = archive.GetEntry(file.Entry) ?? archive.GetEntry(file.Entry.Replace('/', '\\'));
                    if (entry == null || entry.Length > 64 * 1024 * 1024) throw new InvalidDataException("内置组件缺失或大小异常：" + file.Relative);
                    byte[] bytes;
                    using (Stream input = entry.Open())
                    using (var output = new MemoryStream()) { input.CopyTo(output); bytes = output.ToArray(); }
                    if (Hash(bytes) != file.Sha256) throw new InvalidDataException("内置组件校验失败：" + file.Relative);
                    var owned = record.Files.FirstOrDefault(f => String.Equals(f.Relative, file.Relative, StringComparison.OrdinalIgnoreCase));
                    bool write = true;
                    if (File.Exists(destination))
                    {
                        string existing = FileHash(destination);
                        if (existing != file.Sha256 && !OwnedHash(owned, existing))
                            throw new InvalidOperationException("已有文件属于其他工具或被修改，未覆盖：" + file.Relative);
                        if (existing == file.Sha256) write = false;
                    }
                    plan.Add(new PlannedFile { File = file, Bytes = bytes, Write = write });
                }
            RequireGame(root, false);
            int written = 0;
            foreach (PlannedFile item in plan)
            {
                if (!item.Write) continue;
                string destination = InRoot(root, item.File.Relative);
                var owned = record.Files.FirstOrDefault(f => String.Equals(f.Relative, item.File.Relative, StringComparison.OrdinalIgnoreCase));
                string previous = File.Exists(destination) ? FileHash(destination) : null;
                // Recheck for edits between preflight and commit.
                if (previous != null && previous != item.File.Sha256 && !OwnedHash(owned, previous)) throw new IOException("安装期间文件发生变化：" + item.File.Relative);
                if (owned == null) { owned = new InstalledFile { Relative = item.File.Relative, Kind = item.File.Kind }; record.Files.Add(owned); }
                owned.PreviousSha256 = previous; owned.Sha256 = item.File.Sha256;
                Json.Write(InRoot(root, RecordFile), record);
                AtomicFile.WriteBytes(destination, item.Bytes);
                owned.PreviousSha256 = null;
                Json.Write(InRoot(root, RecordFile), record);
                written++;
            }
            return written == 0 ? "组件已是最新版本，可启动游戏。" : "安装完成，可启动游戏。首次启动需要生成接口，请稍候。";
        }

        public static string Uninstall(string gamePath)
        {
            string root = Path.GetFullPath(gamePath).TrimEnd('\\');
            RequireGame(root, false);
            if (!File.Exists(InRoot(root, RecordFile))) throw new InvalidOperationException("未发现本工具的安装清单，没有删除任何文件。");
            var record = ReadRecord(root, Manifest());
            bool keepLoader = OtherPlugins(InRoot(root, @"BepInEx\plugins"), InRoot(root, PluginFile));
            var remaining = new List<InstalledFile>();
            int changed = 0;
            foreach (InstalledFile file in record.Files)
            {
                string target = InRoot(root, file.Relative);
                if (!File.Exists(target)) continue;
                if (keepLoader && file.Kind == "loader") { remaining.Add(file); continue; }
                if (!OwnedHash(file, FileHash(target))) { remaining.Add(file); changed++; continue; }
                File.Delete(target);
            }
            record.Files = remaining;
            if (remaining.Count == 0) File.Delete(InRoot(root, RecordFile)); else Json.Write(InRoot(root, RecordFile), record);
            return "卸载完成，配置和游戏存档已保留。" + (keepLoader ? "其他插件仍在使用加载器，已保留。" : "")
                + (changed > 0 ? "已保留 " + changed + " 个被修改的文件。" : "");
        }
        private static bool OtherPlugins(string directory, string ownPlugin)
        {
            if (!Directory.Exists(directory)) return false;
            foreach (string file in Directory.GetFiles(directory, "*.dll"))
                if (!String.Equals(file, ownPlugin, StringComparison.OrdinalIgnoreCase)) return true;
            foreach (string child in Directory.GetDirectories(directory))
                if ((File.GetAttributes(child) & FileAttributes.ReparsePoint) != 0 || OtherPlugins(child, ownPlugin)) return true;
            return false;
        }
        public static bool Current(string root)
        {
            if (String.IsNullOrEmpty(root)) return false;
            string file = InRoot(root, PluginFile);
            return File.Exists(file) && FileHash(file) == Manifest().Files.First(f => f.Kind == "plugin").Sha256;
        }
    }
}
