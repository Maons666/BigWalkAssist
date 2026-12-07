using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using BigWalk.Shared;

[assembly: AssemblyTitle(ReleaseInfo.ProductName)]
[assembly: AssemblyDescription(ReleaseInfo.ProductName + " · 独立桌面程序")]
[assembly: AssemblyProduct("Big Walk Assist")]
[assembly: AssemblyVersion(ReleaseInfo.AssemblyVersion)]
[assembly: AssemblyFileVersion(ReleaseInfo.AssemblyVersion)]
[assembly: AssemblyInformationalVersion(ReleaseInfo.Version)]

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
            using (var mutex = new Mutex(true, "Local\\BigWalkAssist.Desktop." + ReleaseInfo.Edition + "." + Environment.UserName, out created))
            {
                if (!created) { MessageBox.Show(ReleaseInfo.EditionLabel + "已在运行，请切换到已有窗口。", ReleaseInfo.ProductName); return; }
                Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs e)
                { MessageBox.Show(e.Exception.GetBaseException().Message, ReleaseInfo.ProductName, MessageBoxButtons.OK, MessageBoxIcon.Error); };
                try { Application.Run(new MainForm(false)); }
                catch (Exception ex) { MessageBox.Show(ex.GetBaseException().Message, "启动失败", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }
    }
}
