using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using BigWalk.Shared;

namespace BigWalk.Desktop
{
    internal sealed class MainForm : Form
    {
        private static readonly Color Forest = Color.FromArgb(27, 65, 60), Muted = Color.FromArgb(101, 116, 111);
        private readonly bool preview;
        private readonly Preferences preferences;
        private AssistOptions model;
        private readonly GameConnection link = new GameConnection();
        private readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 250 };
        private readonly List<Action> bindings = new List<Action>();
        private readonly List<Control> editors = new List<Control>();
        private bool syncing, busy, dirty, componentCurrent;
        private int revision;
        private DateTime applyAt = DateTime.MaxValue, noticeUntil, inspectAt;
        private Label connection, detail, footer, installed, laserStatus;
        private TextBox pathBox;
        private Button install, launch, uninstall, browse, apply, recall;
#if !LASER_ONLY
        private Button clear;
#endif

        public MainForm(bool renderOnly)
        {
            preview = renderOnly;
            preferences = new Preferences();
            if (!preview)
            {
                try
                {
                    string file = File.Exists(AppPaths.PreferenceFile) ? AppPaths.PreferenceFile : AppPaths.LegacyPreferenceFile;
                    if (File.Exists(file)) preferences = Json.Parse<Preferences>(AtomicFile.ReadText(file, 65536)) ?? preferences;
                } catch { }
                if (!AppPaths.IsGame(preferences.GamePath)) preferences.GamePath = AppPaths.FindGame();
            }
            model = preferences.Draft ?? new AssistOptions(); model.Normalize(); dirty = preferences.DraftPending;
            link.GamePath = preferences.GamePath;
            Text = ReleaseInfo.ProductName;
            FormBorderStyle = FormBorderStyle.None;
            Padding = new Padding(1);
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Dpi; AutoScaleDimensions = new SizeF(96, 96);
#if LASER_ONLY
            ClientSize = new Size(760, 650); MinimumSize = new Size(740, 620);
#else
            ClientSize = new Size(1100, 780); MinimumSize = new Size(1060, 740);
#endif
            BackColor = Color.FromArgb(241, 244, 239); ForeColor = Forest;
            Font = new Font("Microsoft YaHei UI", 9f); Icon = SystemIcons.Application;
            BuildLayout(); RefreshEditors(); RefreshState();
            timer.Tick += delegate { Poll(); };
            if (!preview) timer.Start();
            Shown += delegate { ActiveControl = browse; if (!preview) Poll(); };
            FormClosing += delegate(object sender, FormClosingEventArgs e)
            {
                if (busy) { e.Cancel = true; Note("组件操作尚未完成，请稍候。", true); return; }
                timer.Stop(); if (!preview) SavePreferences();
            };
        }

        private Label Label(string text, float size, bool bold)
        {
            return new Label { Text = text, AutoSize = false, Dock = DockStyle.Fill, ForeColor = Forest,
                Font = new Font(Font.FontFamily, size, bold ? FontStyle.Bold : FontStyle.Regular), TextAlign = ContentAlignment.MiddleLeft };
        }
        private Button Button(string text, EventHandler action, bool primary)
        {
            var button = new Button { Text = text, AutoSize = false, Height = 38, Dock = DockStyle.Fill, Cursor = Cursors.Hand,
                FlatStyle = FlatStyle.Flat, BackColor = primary ? Forest : Color.White, ForeColor = primary ? Color.White : Forest,
                Margin = new Padding(0, 0, 0, 9), AccessibleName = text, UseVisualStyleBackColor = false };
            button.FlatAppearance.BorderColor = primary ? Forest : Color.FromArgb(204, 214, 205);
            button.EnabledChanged += delegate { button.BackColor = !button.Enabled ? Color.FromArgb(223, 230, 220) : primary ? Forest : Color.White; };
            button.Click += action; return button;
        }
        private void BuildLayout()
        {
            var shell = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2 };
            shell.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 244)); shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            shell.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
            Controls.Add(shell);

            var side = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(21, 22, 21, 12), BackColor = Color.FromArgb(225, 233, 221), Margin = Padding.Empty };
            side.RowCount = 11;
            foreach (int height in new[] { 38, 34, 27, 58, 46, 48, 46, 46, 29, 93 }) side.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
            side.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            shell.Controls.Add(side, 0, 0);
            var brand = Label("BIG WALK", 22, true); brand.MouseDown += DragWindow; side.Controls.Add(brand, 0, 0);
            var version = Label(ReleaseInfo.EditionLabel + "  /  v" + ReleaseInfo.Version, 9, false); version.MouseDown += DragWindow; side.Controls.Add(version, 0, 1);
            side.Controls.Add(Label("游戏目录", 9, true), 0, 2);
            pathBox = new TextBox { Text = preview ? "Steam\\steamapps\\common\\Big Walk" : link.GamePath, ReadOnly = true,
                Multiline = true, Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle, BackColor = Color.FromArgb(240, 244, 236), Margin = new Padding(0, 0, 0, 10), AccessibleName = "游戏目录" };
            side.Controls.Add(pathBox, 0, 3);
            browse = Button("选择游戏目录", delegate { Browse(); }, false); side.Controls.Add(browse, 0, 4);
            install = Button("安装 / 更新组件", async delegate { await Deploy(false); }, true); side.Controls.Add(install, 0, 5);
            launch = Button("从 Steam 启动", delegate { Launch(); }, false); side.Controls.Add(launch, 0, 6);
            uninstall = Button("卸载本插件", async delegate { await Deploy(true); }, false); side.Controls.Add(uninstall, 0, 7);
            installed = Label("正在检查组件…", 8.5f, false); installed.ForeColor = Muted; side.Controls.Add(installed, 0, 8);
#if LASER_ONLY
            const string shortcuts = "游戏内快捷键\n\nL      取出 / 收回激光笔\n互动时自动收回";
#else
            const string shortcuts = "L  激光笔    M  大地图\nF8  夜视    F9  移动辅助\nF10  在瞄准位置打点";
#endif
            var keys = Label(shortcuts, 9, false); keys.ForeColor = Muted; keys.TextAlign = ContentAlignment.TopLeft;
            side.Controls.Add(keys, 0, 9);
            var about = Button("使用说明与许可", delegate { About(); }, false); about.Height = 32; about.Dock = DockStyle.Bottom; side.Controls.Add(about, 0, 10);

            var main = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(22, 20, 22, 10), Margin = Padding.Empty };
            main.RowStyles.Add(new RowStyle(SizeType.Absolute, 42)); main.RowStyles.Add(new RowStyle(SizeType.Absolute, 55));
            main.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); main.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
            shell.Controls.Add(main, 1, 0);
            var heading = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Margin = Padding.Empty };
            heading.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            heading.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 38)); heading.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 38));
            connection = Label("准备出发", 20, true); connection.MouseDown += DragWindow; heading.Controls.Add(connection, 0, 0);
            var minimize = Button("−", delegate { WindowState = FormWindowState.Minimized; }, false); minimize.AccessibleName = "最小化";
            var close = Button("×", delegate { Close(); }, false); close.AccessibleName = "关闭";
            minimize.Margin = new Padding(0, 2, 4, 5); close.Margin = new Padding(0, 2, 0, 5);
            heading.Controls.Add(minimize, 1, 0); heading.Controls.Add(close, 2, 0); main.Controls.Add(heading, 0, 0);
            detail = Label("安装组件后启动游戏，连接状态会自动更新。", 9, false); detail.ForeColor = Muted; main.Controls.Add(detail, 0, 1);
            var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 1, Margin = new Padding(0, 0, 0, 12) };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            main.Controls.Add(grid, 0, 2);
#if !LASER_ONLY
            grid.ColumnCount = 2; grid.RowCount = 2;
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            grid.RowStyles.Clear(); grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 280)); grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            FlowLayoutPanel map = Card("大地图与队友", "M 打开地图，滚轮 / 滑条缩放，拖拽平移。", Padding.Empty); grid.Controls.Add(map.Parent, 0, 0);
            map.Parent.Margin = new Padding(0, 0, 12, 0); grid.SetRowSpan(map.Parent, 2);
            Toggle(map, "启用 M 键大地图", () => model.Map, v => model.Map = v);
            Toggle(map, "地图地形底图", () => model.Terrain, v => model.Terrain = v);
            Toggle(map, "谜题奖励部件", () => model.Goals, v => model.Goals = v);
            Toggle(map, "钥匙 / 收纳台 / 解锁机关", () => model.Keys, v => model.Keys = v);
            Toggle(map, "显示已收纳奖励", () => model.Completed, v => model.Completed = v);
            Toggle(map, "进度计数机关（额外）", () => model.Progress, v => model.Progress = v);
            Toggle(map, "队友实时位置", () => model.Team, v => model.Team = v);
            Hint(map, "同一房间记忆位置与缩放，退出房间后清除。\n定位自己只平移，显示全图可复位。");
            Hint(map, "功能设置实时同步到游戏。\n右键地图打点；离开房间后清除。");
            FlowLayoutPanel travel = Card("夜视与移动", "按 F8 切换夜视，按 F9 切换移动辅助。", new Padding(0, 12, 0, 0)); grid.Controls.Add(travel.Parent, 1, 1);
            Toggle(travel, "夜视补光", () => model.Night, v => model.Night = v);
            Number(travel, "亮度", 0.5m, 3m, () => model.Brightness, v => model.Brightness = v);
            Toggle(travel, "移动与跳跃增强", () => model.Movement, v => model.Movement = v);
            Number(travel, "移动速度倍数", 1m, 3m, () => model.Speed, v => model.Speed = v);
            Number(travel, "跳跃力度倍数", 1m, 2.5m, () => model.Jump, v => model.Jump = v);
#endif
            FlowLayoutPanel laser = Card("随身激光笔", "空手时按 L 取出，无需寻找或携带道具。", Padding.Empty);
#if LASER_ONLY
            grid.Controls.Add(laser.Parent, 0, 0);
#else
            grid.Controls.Add(laser.Parent, 1, 0);
#endif
            Toggle(laser, "启用随身激光笔", () => model.Laser, v => model.Laser = v);
            laserStatus = new Label { Text = "等待进入房间", Width = 305, Height = 42, ForeColor = Forest, Margin = new Padding(0, 5, 0, 0) };
            laser.Controls.Add(laserStatus);
            Hint(laser, "再次按 L、与其他物品互动或离开房间时收回。\n收回后消失，不会掉落在地上。");
            Hint(laser, "队友互相看见光束，需要双方使用 Steam 并安装\n本版助手。未安装插件的队友看不见临时激光笔。");
            var actions = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Padding = new Padding(0, 8, 0, 0), Margin = Padding.Empty };
#if !LASER_ONLY
            actions.ColumnCount = 3;
            actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
#endif
            for (int i = 0; i < 2; i++) actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            apply = Button("应用设置", delegate { SendOptions(); }, true);
            recall = Button("收回激光笔", delegate { Send("recall-laser"); }, false);
            apply.Margin = new Padding(0, 0, 10, 0); recall.Margin = Padding.Empty;
            actions.Controls.Add(apply, 0, 0); actions.Controls.Add(recall, 1, 0);
#if !LASER_ONLY
            clear = Button("清除自定义标记", delegate { Send("clear-pins"); }, false);
            clear.Margin = new Padding(10, 0, 0, 0); actions.Controls.Add(clear, 2, 0);
#endif
            main.Controls.Add(actions, 0, 3);

            footer = Label("离线可暂存设置；连接后点击“应用设置”。关闭本程序不会停用游戏内插件。", 9, false);
            footer.BackColor = Color.FromArgb(230, 236, 226); footer.Padding = new Padding(20, 0, 20, 0); footer.ForeColor = Muted;
            shell.Controls.Add(footer, 0, 1); shell.SetColumnSpan(footer, 2);
        }

        private FlowLayoutPanel Card(string title, string subtitle, Padding margin)
        {
            var panel = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(17, 13, 15, 8), Margin = margin };
            var body = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Margin = Padding.Empty };
            panel.Controls.Add(body);
            body.Controls.Add(new Label { Text = title, Font = new Font(Font.FontFamily, 12, FontStyle.Bold), Height = 28, Width = 300, ForeColor = Forest });
            body.Controls.Add(new Label { Text = subtitle, Height = 30, Width = 310, ForeColor = Muted, Font = new Font(Font.FontFamily, 8.5f) });
            return body;
        }
        private void Toggle(FlowLayoutPanel panel, string title, Func<bool> read, Action<bool> write)
        {
            var control = new CheckBox { Text = title, AutoSize = false, Width = 302, Height = 28, Margin = new Padding(0, 1, 0, 1), AccessibleName = title };
            control.CheckedChanged += delegate { if (!syncing) { write(control.Checked); Changed(); } };
            bindings.Add(delegate { control.Checked = read(); }); editors.Add(control); panel.Controls.Add(control);
        }
        private void Hint(FlowLayoutPanel panel, string text)
        { panel.Controls.Add(new Label { Text = text, Width = 305, Height = 44, ForeColor = Muted, Font = new Font(Font.FontFamily, 8), Margin = new Padding(0, 9, 0, 0) }); }
#if !LASER_ONLY
        private void Number(FlowLayoutPanel panel, string title, decimal min, decimal max, Func<float> read, Action<float> write)
        {
            var row = new Panel { Width = 302, Height = 30, Margin = Padding.Empty };
            row.Controls.Add(new Label { Text = title, Width = 200, Height = 26, TextAlign = ContentAlignment.MiddleLeft });
            var number = new NumericUpDown { Left = 218, Top = 1, Width = 78, DecimalPlaces = 1, Increment = 0.1m, Minimum = min, Maximum = max, AccessibleName = title };
            number.ValueChanged += delegate { if (!syncing) { write((float)number.Value); Changed(); } };
            bindings.Add(delegate { number.Value = Math.Max(min, Math.Min(max, (decimal)read())); });
            editors.Add(number); row.Controls.Add(number); panel.Controls.Add(row);
        }
#endif
        private void RefreshEditors()
        {
            syncing = true;
            try { foreach (Action update in bindings) update(); }
            finally { syncing = false; }
        }
        private void Changed()
        {
            if (preview || syncing) return;
            dirty = true; revision++;
            applyAt = link.Online ? DateTime.UtcNow.AddMilliseconds(450) : DateTime.MaxValue;
            SavePreferences(); Note(link.Online ? "设置待游戏确认…" : "设置已暂存；连接后点击“应用设置”。", false);
        }
        private void Poll()
        {
            if (preview || busy) return;
            try
            {
                link.Poll();
                bool success; string message;
                if (link.Receive(out success, out message))
                {
                    if (success && link.PendingRevision == revision && link.PendingOperation == "options") dirty = false;
                    if (!success) applyAt = DateTime.MaxValue;
                    link.ClearPending(); Note(message, !success); SavePreferences();
                }
                if (link.Online && !dirty && link.PendingId == null) { model = Json.Clone(link.State.Options); RefreshEditors(); }
                if (dirty && link.Online && link.PendingId == null && DateTime.UtcNow >= applyAt) SendOptions();
                if (DateTime.UtcNow >= inspectAt)
                {
                    inspectAt = DateTime.UtcNow.AddSeconds(3);
                    componentCurrent = AppPaths.IsGame(link.GamePath) && Installer.Current(link.GamePath);
                }
                RefreshState();
            }
            catch (Exception ex) { Note(ex.GetBaseException().Message, true); }
        }
        private void RefreshState()
        {
            bool online = link.Online;
            connection.Text = busy ? "正在处理组件…" : online ? (link.State.InWorld ? "已连接 · 游戏中" : "已连接 · 主菜单") : "等待游戏连接";
            connection.ForeColor = online ? Forest : Muted;
            detail.Text = online
                ? "组件 v" + link.State.Version
#if !LASER_ONLY
                    + "    队友 " + link.State.Teammates + "    已知目标 " + link.State.Goals
#endif
                    + "\n" + (dirty ? "当前有暂存设置，应用后会同步到游戏。" : "设置实时应用。游戏内按 L 取出 / 收回激光笔。")
                : (link.Error ?? (componentCurrent ? "组件已就绪。从 Steam 启动游戏后会自动连接。" : "先安装 / 更新组件，再从 Steam 启动游戏。"));
            installed.Text = componentCurrent ? "● " + ReleaseInfo.EditionLabel + "组件已就绪" : "○ 组件尚未安装或需要更新";
            laserStatus.Text = online ? link.State.LaserStatus : "等待游戏连接";
            bool game = AppPaths.IsGame(link.GamePath);
            browse.Enabled = !busy; install.Enabled = !busy && game;
            launch.Enabled = !busy && game && componentCurrent;
            uninstall.Enabled = !busy && game && File.Exists(Path.Combine(link.GamePath, ".bigwalk-assist-install.json"));
            apply.Enabled = !busy && online && link.PendingId == null;
            recall.Enabled = !busy && online && link.PendingId == null && link.State.LaserActive;
#if !LASER_ONLY
            clear.Enabled = !busy && online && link.PendingId == null && link.State.InWorld;
#endif
            foreach (Control editor in editors) editor.Enabled = !busy;
            if (DateTime.UtcNow > noticeUntil)
            {
                footer.Text = link.PendingId != null ? "正在等待游戏确认…" : dirty ? "暂存设置尚未应用。" : "设置已同步。关闭本程序不会停用游戏内插件。";
                if (!online && !dirty) footer.Text = "离线可暂存设置；连接后点击“应用设置”。";
                footer.ForeColor = Muted;
            }
        }
        private void SendOptions()
        {
            if (preview || busy) return;
            try { link.Send("options", model, revision); applyAt = DateTime.MaxValue; Note("设置已发送，等待游戏确认…", false); }
            catch (Exception ex) { applyAt = DateTime.MaxValue; Note(ex.Message, true); }
        }
        private void Send(string operation)
        {
            if (preview || busy) return;
            try { link.Send(operation, null, revision); Note("操作已发送，等待游戏确认…", false); }
            catch (Exception ex) { Note(ex.Message, true); }
        }
        private void Browse()
        {
            if (preview || busy) return;
            using (var dialog = new OpenFileDialog { Title = "选择 Big Walk.exe", Filter = "Big Walk|Big Walk.exe", CheckFileExists = true })
            {
                if (Directory.Exists(link.GamePath)) dialog.InitialDirectory = link.GamePath;
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                string path = Path.GetDirectoryName(dialog.FileName);
                if (!AppPaths.IsGame(path)) { Note("请选择完整的 Big Walk 游戏目录。", true); return; }
                link.GamePath = path; link.Online = false; link.State = null; link.ClearPending();
                pathBox.Text = path; componentCurrent = false; inspectAt = DateTime.MinValue; SavePreferences(); Poll();
            }
        }
        private async Task Deploy(bool remove)
        {
            if (preview || busy) return;
            busy = true; RefreshState(); Note(remove ? "正在卸载本插件…" : "正在校验并安装内置组件…", false);
            try
            {
                string path = link.GamePath;
                string result = await Task.Run(delegate { return remove ? Installer.Uninstall(path) : Installer.Install(path); });
                Note(result, false); inspectAt = DateTime.MinValue;
            }
            catch (Exception ex) { Note(ex.GetBaseException().Message, true); }
            finally { busy = false; Poll(); }
        }
        private void Launch()
        {
            if (preview || busy) return;
            try
            {
                if (AppPaths.IsRunning()) { Note("游戏已在运行，等待插件连接。", false); return; }
                Process.Start(new ProcessStartInfo("steam://rungameid/1478500") { UseShellExecute = true });
                Note("已请求 Steam 启动游戏，等待连接。", false);
            }
            catch (Exception ex) { Note("启动失败：" + ex.Message, true); }
        }
        private void SavePreferences()
        {
            if (preview) return;
            try { preferences.GamePath = link.GamePath; preferences.Draft = model; preferences.DraftPending = dirty; Json.Write(AppPaths.PreferenceFile, preferences); }
            catch (Exception ex) { Note("桌面预设保存失败：" + ex.Message, true); }
        }
        private void Note(string text, bool error)
        { footer.Text = text; footer.ForeColor = error ? Color.FromArgb(164, 62, 43) : Forest; noticeUntil = DateTime.UtcNow.AddSeconds(7); }
        [DllImport("user32.dll")] private static extern bool ReleaseCapture();
        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        private void DragWindow(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || preview) return;
            ReleaseCapture(); SendMessage(Handle, 0xA1, new IntPtr(2), IntPtr.Zero);
        }
        protected override void WndProc(ref Message message)
        {
            base.WndProc(ref message);
            if (message.Msg != 0x84 || WindowState != FormWindowState.Normal || (int)message.Result != 1) return;
            int value = unchecked((int)(long)message.LParam);
            Point point = PointToClient(new Point((short)(value & 0xffff), (short)((value >> 16) & 0xffff)));
            int edge = Math.Max(5, (int)(6 * DeviceDpi / 96f));
            bool left = point.X < edge, right = point.X >= Width - edge, top = point.Y < edge, bottom = point.Y >= Height - edge;
            int hit = top ? (left ? 13 : right ? 14 : 12) : bottom ? (left ? 16 : right ? 17 : 15) : left ? 10 : right ? 11 : 1;
            if (hit != 1) message.Result = new IntPtr(hit);
        }
        private void About()
        {
            using (var dialog = new Form { Text = "使用说明与第三方许可", StartPosition = FormStartPosition.CenterParent, Size = new Size(780, 600), Font = Font })
            using (Stream resource = Assembly.GetExecutingAssembly().GetManifestResourceStream("BigWalk.Notices.txt"))
            using (StreamReader reader = new StreamReader(resource))
            {
                dialog.Controls.Add(new TextBox { Multiline = true, ReadOnly = true, Dock = DockStyle.Fill, ScrollBars = ScrollBars.Vertical,
                    BackColor = Color.White, Font = new Font(Font.FontFamily, 9), Text = reader.ReadToEnd(), SelectionStart = 0 });
                dialog.ShowDialog(this);
            }
        }
        internal void Render(string output)
        {
            if (!preview) throw new InvalidOperationException("Preview mode required.");
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            ShowInTaskbar = false; Opacity = 0; Show(); PerformLayout(); Application.DoEvents();
            Control root = Controls[0];
            using (var bitmap = new Bitmap(root.Width, root.Height))
            { root.DrawToBitmap(bitmap, root.ClientRectangle); bitmap.Save(output, System.Drawing.Imaging.ImageFormat.Png); }
            Close();
        }
    }
}
