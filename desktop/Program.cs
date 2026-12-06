using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using BigWalk.Shared;

[assembly: AssemblyTitle("Big Walk Map")]
[assembly: AssemblyDescription("Big Walk 纯地图助手 · 独立桌面程序")]
[assembly: AssemblyProduct("Big Walk Map")]
[assembly: AssemblyVersion("0.4.0.0")]
[assembly: AssemblyFileVersion("0.4.0.0")]

namespace BigWalk.Desktop
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            if (args.Length == 2 && args[0] == "--render")
            {
                try { using (var form = new MainForm(true)) form.Render(Path.GetFullPath(args[1])); }
                catch (Exception ex) { Environment.ExitCode = 1; File.WriteAllText(args[1] + ".error.txt", ex.ToString()); }
                return;
            }
            if (args.Length == 2 && args[0] == "--profile") AppPaths.UserDirectory = Path.GetFullPath(args[1]);
            bool created;
            using (var mutex = new Mutex(true, "Local\\BigWalkMap.Desktop." + Environment.UserName, out created))
            {
                if (!created) { MessageBox.Show("Big Walk Map 已在运行，请切换到已有窗口。", "Big Walk Map"); return; }
                Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs e)
                { MessageBox.Show(e.Exception.GetBaseException().Message, "Big Walk Map", MessageBoxButtons.OK, MessageBoxIcon.Error); };
                try { Application.Run(new MainForm(false)); }
                catch (Exception ex) { MessageBox.Show(ex.GetBaseException().Message, "启动失败", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }
    }
}
