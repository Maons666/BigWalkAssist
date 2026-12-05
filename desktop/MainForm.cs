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
        private Label connection, detail, footer, installed;
        private TextBox pathBox;
        private Button install, launch, uninstall, browse, apply, off, clear;

        public MainForm(bool renderOnly)
        {
            preview = renderOnly;
            preferences = new Preferences();
            if (!preview)
            {
                try { if (File.Exists(AppPaths.PreferenceFile)) preferences = Json.Parse<Preferences>(AtomicFile.ReadText(AppPaths.PreferenceFile, 65536)) ?? preferences; } catch { }
                if (!AppPaths.IsGame(preferences.GamePath)) preferences.GamePath = AppPaths.FindGame();
            }
            model = preferences.Draft ?? new AssistOptions(); model.Normalize(); dirty = preferences.DraftPending;
            link.GamePath = preferences.GamePath;
            Text = "Big Walk Assist · 探索助手";
            FormBorderStyle = FormBorderStyle.None;
            Padding = new Padding(1);
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Dpi; AutoScaleDimensions = new SizeF(96, 96);
            ClientSize = new Size(1100, 700); MinimumSize = new Size(1000, 680);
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
            foreach (int height in new[] { 38, 38, 30, 58, 46, 48, 46, 46, 29, 140 }) side.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
            side.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            shell.Controls.Add(side, 0, 0);
            var brand = Label("BIG WALK", 22, true); brand.MouseDown += DragWindow; side.Controls.Add(brand, 0, 0);
            var version = Label("探索助手  /  v" + ReleaseInfo.Version, 10, false); version.MouseDown += DragWindow; side.Controls.Add(version, 0, 1);
            side.Controls.Add(Label("游戏目录", 9, true), 0, 2);
            pathBox = new TextBox { Text = preview ? "Steam\\steamapps\\common\\Big Walk" : link.GamePath, ReadOnly = true,
                Multiline = true, Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle, BackColor = Color.FromArgb(240, 244, 236), Margin = new Padding(0, 0, 0, 10), AccessibleName = "游戏目录" };
            side.Controls.Add(pathBox, 0, 3);
            browse = Button("选择游戏目录", delegate { Browse(); }, false); side.Controls.Add(browse, 0, 4);
            install = Button("安装 / 更新组件", async delegate { await Deploy(false); }, true); side.Controls.Add(install, 0, 5);
            launch = Button("从 Steam 启动", delegate { Launch(); }, false); side.Controls.Add(launch, 0, 6);
            uninstall = Button("卸载本插件", async delegate { await Deploy(true); }, false); side.Controls.Add(uninstall, 0, 7);
            installed = Label("正在检查组件…", 8.5f, false); installed.ForeColor = Muted; side.Controls.Add(installed, 0, 8);
            var keys = Label("游戏内快捷键\n\nM     打开 / 收起大地图\nF8   夜视     F9   移动增强\nF10   在瞄准位置打点", 9, false); keys.ForeColor = Muted; keys.TextAlign = ContentAlignment.TopLeft;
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
            var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, Margin = new Padding(0, 0, 0, 12) };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 51)); grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 49));
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, 42)); grid.RowStyles.Add(new RowStyle(SizeType.Percent, 58));
            main.Controls.Add(grid, 0, 2);

            FlowLayoutPanel map = Card("大地图与队友", "M 打开全图，滚轮 / 滑条缩放，拖拽平移。", new Padding(0, 0, 12, 0)); grid.Controls.Add(map.Parent, 0, 0); grid.SetRowSpan(map.Parent, 2);
            Toggle(map, "启用 M 键大地图", () => model.Map, v => model.Map = v);
            Toggle(map, "地图地形底图", () => model.Terrain, v => model.Terrain = v);
            Toggle(map, "谜题奖励部件", () => model.Goals, v => model.Goals = v);
            Toggle(map, "钥匙 / 收纳台 / 解锁机关", () => model.Keys, v => model.Keys = v);
            Toggle(map, "显示已收纳奖励", () => model.Completed, v => model.Completed = v);
            Toggle(map, "进度计数机关（额外）", () => model.Progress, v => model.Progress = v);
            Toggle(map, "队友实时位置", () => model.Team, v => model.Team = v);
            Toggle(map, "画面内队友姓名与距离", () => model.TeamLabels, v => model.TeamLabels = v);
            Number(map, "定位自己半径  m", 30, 600, 10, 0, () => model.Radius, v => model.Radius = v);
            Hint(map, "打开时显示全图，主视角不常驻地图。\n地图收起后停止地形渲染。");
            Hint(map, "功能设置实时同步到游戏。\n右键地图打点；离开房间后清除。");

            FlowLayoutPanel night = Card("夜视", "亮度可调，关闭后恢复画面。", new Padding(0, 0, 0, 12)); grid.Controls.Add(night.Parent, 1, 0);
            Toggle(night, "开启夜视", () => model.Night, v => model.Night = v);
            Number(night, "亮度", 0.5m, 3, 0.1m, 1, () => model.Brightness, v => model.Brightness = v);

            FlowLayoutPanel move = Card("移动与跳跃", "仅调整自己的角色。", Padding.Empty); grid.Controls.Add(move.Parent, 1, 1);
            Toggle(move, "开启移动 / 跳跃增强", () => model.Movement, v => model.Movement = v);
            Number(move, "移动速度  ×", 1, 3, 0.1m, 1, () => model.Speed, v => model.Speed = v);
            Number(move, "跳跃力度  ×", 1, 2.5m, 0.1m, 1, () => model.Jump, v => model.Jump = v);
            Hint(move, "跳跃力度倍率不等于高度倍率。\n关闭后恢复原始参数。");

            var actions = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Padding = new Padding(0, 8, 0, 0), Margin = Padding.Empty };
            for (int i = 0; i < 3; i++) actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.333f));
            apply = Button("应用设置", delegate { SendOptions(); }, true);
            off = Button("关闭夜视与增强", delegate { TurnOff(); }, false);
            clear = Button("清除自定义标记", delegate { Send("clear-pins"); }, false);
            apply.Margin = new Padding(0, 0, 10, 0); off.Margin = new Padding(0, 0, 10, 0); clear.Margin = Padding.Empty;
            actions.Controls.Add(apply, 0, 0); actions.Controls.Add(off, 1, 0); actions.Controls.Add(clear, 2, 0); main.Controls.Add(actions, 0, 3);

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
        private void Number(FlowLayoutPanel panel, string title, decimal minimum, decimal maximum, decimal step, int digits, Func<float> read, Action<float> write)
        {
            var row = new TableLayoutPanel { Width = 302, Height = 39, ColumnCount = 2, Margin = new Padding(0, 5, 0, 0) };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 108));
            row.Controls.Add(Label(title, 9, false), 0, 0);
            var control = new NumericUpDown { Minimum = minimum, Maximum = maximum, Increment = step, DecimalPlaces = digits,
                Dock = DockStyle.Fill, Margin = new Padding(0, 4, 0, 4), TextAlign = HorizontalAlignment.Center, AccessibleName = title };
            control.ValueChanged += delegate { if (!syncing) { write((float)control.Value); Changed(); } };
            bindings.Add(delegate { decimal value = (decimal)read(); control.Value = Math.Max(minimum, Math.Min(maximum, value)); });
            editors.Add(control); row.Controls.Add(control, 1, 0); panel.Controls.Add(row);
        }
        private void Hint(FlowLayoutPanel panel, string text)
        { panel.Controls.Add(new Label { Text = text, Width = 305, Height = 44, ForeColor = Muted, Font = new Font(Font.FontFamily, 8), Margin = new Padding(0, 9, 0, 0) }); }
        private void RefreshEditors()
        {
            syncing = true;
            try { foreach (Action update in bindings) update(); }
            finally { syncing = false; }
        }
        private void Changed()
        {
            if (preview || syncing) return;
            model.Normalize(); dirty = true; revision++;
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
                    if (success && link.PendingRevision == revision && link.PendingOperation != "clear-pins") dirty = false;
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
                ? "组件 v" + link.State.Version + "    队友 " + link.State.Teammates + "    已知目标 " + link.State.Goals
                    + "\n" + (dirty ? "当前有暂存设置，应用后会同步到游戏。" : "设置实时应用。游戏内按 M 打开 / 收起大地图。")
                : (link.Error ?? (componentCurrent ? "组件已就绪。从 Steam 启动游戏后会自动连接。" : "先安装 / 更新组件，再从 Steam 启动游戏。"));
            installed.Text = componentCurrent ? "● 组件 v" + ReleaseInfo.Version + " 已就绪" : "○ 组件尚未安装或需要更新";
            bool game = AppPaths.IsGame(link.GamePath);
            browse.Enabled = !busy; install.Enabled = !busy && game;
            launch.Enabled = !busy && game && componentCurrent;
            uninstall.Enabled = !busy && game && File.Exists(Path.Combine(link.GamePath, ".bigwalk-assist-install.json"));
            apply.Enabled = !busy && online && link.PendingId == null;
            off.Enabled = !busy && link.PendingId == null;
            clear.Enabled = !busy && online && link.PendingId == null && link.State.InWorld;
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
            try { model.Normalize(); link.Send("options", model, revision); applyAt = DateTime.MaxValue; Note("设置已发送，等待游戏确认…", false); }
            catch (Exception ex) { applyAt = DateTime.MaxValue; Note(ex.Message, true); }
        }
        private void Send(string operation)
        {
            if (preview || busy) return;
            try { link.Send(operation, null, revision); Note("操作已发送，等待游戏确认…", false); }
            catch (Exception ex) { Note(ex.Message, true); }
        }
        private void TurnOff()
        {
            if (preview || busy) return;
            model.Night = model.Movement = false; dirty = true; revision++; applyAt = DateTime.MaxValue;
            RefreshEditors(); SavePreferences();
            if (link.Online) SendOptions(); else Note("暂存的夜视与增强已关闭，尚未连接游戏。", false);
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
