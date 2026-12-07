using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BigWalk.Shared;

namespace BigWalk.Desktop
{
    internal static class DesktopTests
    {
        private static readonly List<object> Results = new List<object>();
        private static void Check(string name, bool value)
        { Results.Add(new { name = name, passed = value }); Console.WriteLine((value ? "PASS " : "FAIL ") + name); if (!value) throw new Exception(name); }
        private static void Reject(string name, Action action)
        { bool rejected = false; try { action(); } catch { rejected = true; } Check(name, rejected); }

        public static int Main(string[] args)
        {
            string fixture = Path.GetFullPath(args[0]); string game = args[1];
            Directory.CreateDirectory(fixture);
            try
            {
                Check("desktop and embedded payload edition match", Installer.Manifest().Version == ReleaseInfo.Version);
                var options = new AssistOptions(); Check("default laser hotkey enabled", options.Laser);
                options.Laser = false; Check("laser toggle serialization", !Json.Parse<AssistOptions>(Json.Serialize(options)).Laser);
#if !LASER_ONLY
                Check("default map features enabled", options.Map && options.Terrain && options.Team && options.Goals && options.Keys);
                Check("legacy options enable key markers", Json.Parse<AssistOptions>("{\"Map\":true}").Keys);
                options.Keys = false; Check("key marker toggle serialization", !Json.Parse<AssistOptions>(Json.Serialize(options)).Keys);
                Check("enhancements default off", !options.Night && !options.Movement);
                options.Speed = Single.NaN; options.Jump = 100; options.Brightness = Single.PositiveInfinity; options.Normalize();
                Check("invalid multipliers normalized", options.Speed == 1.6f && options.Jump == 2.5f && options.Brightness == 1.2f);
#else
                Check("only laser option exposed", new HashSet<string>(typeof(AssistOptions).GetFields().Select(f => f.Name)).SetEquals(new[] { "Laser" }));
                var legacy = Json.Parse<AssistOptions>("{\"Map\":false,\"Keys\":true,\"Night\":true,\"Movement\":true,\"Speed\":3,\"Jump\":2.5}");
                var migrated = Json.Serialize(legacy);
                Check("unrelated legacy settings discarded", !migrated.Contains("Map") && !migrated.Contains("Night") && !migrated.Contains("Movement") && !migrated.Contains("Speed") && !migrated.Contains("Jump"));
#endif
                Check("edition preferences separate from legacy profile", AppPaths.PreferenceFile != AppPaths.LegacyPreferenceFile);
                string session = Guid.NewGuid().ToString("N"); DateTime now = DateTime.UtcNow;
                var request = new DesktopRequest { Id = Guid.NewGuid().ToString("N"), Session = session, Utc = now.ToString("o"), Operation = "options", Options = options };
                var roundTrip = Json.Parse<DesktopRequest>(Json.Serialize(request));
                Check("request serialization", roundTrip.Id == request.Id && !roundTrip.Options.Laser && Protocol.Validate(roundTrip, session, now) == null);
                request.Version = "different-edition"; Check("wrong edition rejected", Protocol.Validate(request, session, now) != null); request.Version = ReleaseInfo.Version;
                request.Api = 1; Check("legacy desktop protocol rejected", Protocol.Validate(request, session, now) != null); request.Api = ReleaseInfo.Api;
                Check("wrong session rejected", Protocol.Validate(request, Guid.NewGuid().ToString("N"), now) != null);
                request.Utc = now.AddSeconds(-16).ToString("o"); Check("expired request rejected", Protocol.Validate(request, session, now) != null);
                request.Utc = now.AddSeconds(5).ToString("o"); Check("future request rejected", Protocol.Validate(request, session, now) != null);
                request.Utc = now.ToString("o"); request.Operation = "execute"; Check("unknown command rejected", Protocol.Validate(request, session, now) != null);
                request.Operation = "off"; Check("removed enhancement command rejected", Protocol.Validate(request, session, now) != null);
                request.Operation = "recall-laser"; Check("laser recall command accepted", Protocol.Validate(request, session, now) == null);
                request.Operation = "clear-pins";
#if LASER_ONLY
                Check("map command excluded from laser child", Protocol.Validate(request, session, now) != null);
#else
                Check("pin command accepted", Protocol.Validate(request, session, now) == null);
#endif

                string atomic = Path.Combine(fixture, "atomic.json"); AtomicFile.WriteText(atomic, "中文 first"); AtomicFile.WriteText(atomic, "中文 second");
                Check("atomic Unicode replace", AtomicFile.ReadText(atomic, 100) == "中文 second");
                Reject("bounded file read", () => AtomicFile.ReadText(atomic, 2));
                Reject("path traversal rejected", () => Installer.InRoot(fixture, "..\\escape.txt"));
                Reject("rooted path rejected", () => Installer.InRoot(fixture, "C:\\escape.txt"));
                Reject("alternate stream rejected", () => Installer.InRoot(fixture, "file.txt:stream"));

                if (game == "--core-only")
                { Console.WriteLine("All " + Results.Count + " core desktop checks passed; installation checks were not run."); return 0; }

                string root = Path.Combine(fixture, "game"); Directory.CreateDirectory(Path.Combine(root, @"Big Walk_Data\il2cpp_data\Metadata"));
                File.WriteAllText(Path.Combine(root, "Big Walk.exe"), "fixture, never execute");
                File.Copy(Path.Combine(game, "GameAssembly.dll"), Path.Combine(root, "GameAssembly.dll"));
                File.WriteAllText(Path.Combine(root, @"Big Walk_Data\il2cpp_data\Metadata\global-metadata.dat"), "fixture metadata");
                File.WriteAllText(Path.Combine(root, "save-sentinel.txt"), "unchanged save");
                string originalGameHash = Installer.FileHash(Path.Combine(root, "GameAssembly.dll"));
                Installer.Install(root); Check("native install and embedded hashes", Installer.Current(root) && File.Exists(Path.Combine(root, "winhttp.dll")));
                string recordFile = Path.Combine(root, ".bigwalk-assist-install.json"); string recordText = File.ReadAllText(recordFile);
                Installer.Install(root); Check("repeat install is idempotent", File.ReadAllText(recordFile) == recordText);
                var record = Json.Parse<InstallRecord>(recordText);
                Check("all copied files owned", record.Files.Count == Installer.Manifest().Files.Count);
                // Exercise upgrade from the previous PowerShell manifest shape.
                string plugin = Path.Combine(root, Installer.PluginFile); File.WriteAllText(plugin, "owned previous version");
                record.Files.First(f => f.Kind == "plugin").Sha256 = Installer.FileHash(plugin); Json.Write(recordFile, record);
                Installer.Install(root); Check("upgrade existing owned plugin", Installer.Current(root));
                recordText = File.ReadAllText(recordFile); record = Json.Parse<InstallRecord>(recordText);
                record.Files[0].Relative = "..\\escape.txt"; Json.Write(recordFile, record);
                Reject("tampered manifest rejected before delete", () => Installer.Uninstall(root));
                Check("tampered uninstall preserves plugin", Installer.Current(root)); AtomicFile.WriteText(recordFile, recordText);
                string config = Path.Combine(root, @"BepInEx\config\user.cfg"); Directory.CreateDirectory(Path.GetDirectoryName(config)); File.WriteAllText(config, "keep config");
                string foreign = Path.Combine(root, @"BepInEx\plugins\another.dll"); File.WriteAllText(foreign, "other plugin");
                Installer.Uninstall(root);
                Check("uninstall preserves other plugin and loader", !File.Exists(plugin) && File.Exists(foreign) && File.Exists(Path.Combine(root, "winhttp.dll")));
                File.Delete(foreign); Installer.Uninstall(root);
                Check("owned loader removed after last plugin", !File.Exists(Path.Combine(root, "winhttp.dll")) && !File.Exists(recordFile));
                Check("game config and saves preserved", Installer.FileHash(Path.Combine(root, "GameAssembly.dll")) == originalGameHash && File.ReadAllText(config) == "keep config" && File.ReadAllText(Path.Combine(root, "save-sentinel.txt")) == "unchanged save");
                Installer.Install(root); File.WriteAllText(plugin, "external modification");
                Reject("modified plugin update rejected", () => Installer.Install(root)); Installer.Uninstall(root);
                Check("modified plugin retained on uninstall", File.ReadAllText(plugin) == "external modification");
                File.Delete(plugin); Installer.Uninstall(root);
                File.WriteAllText(Path.Combine(root, "winhttp.dll"), "foreign loader");
                Reject("foreign loader preflight conflict", () => Installer.Install(root));
                Check("conflict leaves no partial install", !File.Exists(plugin) && !File.Exists(recordFile) && File.ReadAllText(Path.Combine(root, "winhttp.dll")) == "foreign loader");
                string wrong = Path.Combine(fixture, "wrong-version"); Directory.CreateDirectory(Path.Combine(wrong, @"Big Walk_Data\il2cpp_data\Metadata"));
                File.WriteAllText(Path.Combine(wrong, "Big Walk.exe"), "fixture"); File.WriteAllText(Path.Combine(wrong, "GameAssembly.dll"), "different game version");
                File.WriteAllText(Path.Combine(wrong, @"Big Walk_Data\il2cpp_data\Metadata\global-metadata.dat"), "fixture");
                Reject("unrecognized game build rejected", () => Installer.Install(wrong));
                Console.WriteLine("All " + Results.Count + " desktop checks passed."); return 0;
            }
            catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
            finally { Json.Write(Path.Combine(fixture, "results.json"), Results); }
        }
    }
}
