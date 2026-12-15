using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace G300
{
    internal sealed class MainWindow : Form
    {
        static readonly Color Navy = Color.FromArgb(21, 44, 64);
        static readonly Color Accent = Color.FromArgb(0, 111, 104);
        static readonly Color Muted = Color.FromArgb(77, 98, 117);
        static readonly Color Paper = Color.FromArgb(242, 246, 249);
        readonly ComboBox adapter = new ComboBox();
        readonly TextBox segments = new TextBox(), testIp = new TextBox();
        readonly TextBox address = new TextBox(), mask = new TextBox(), gateway = new TextBox(), dns = new TextBox();
        readonly DataGridView grid = new DataGridView();
        readonly TextBox history = new TextBox();
        readonly Label state = new Label(), identity = new Label(), count = new Label();
        readonly Panel content = new Panel();
        readonly Button apply = new Button();
        readonly Button search = new Button();
        readonly Button preview = new Button(), panel = new Button();
        readonly System.Windows.Forms.Timer watch = new System.Windows.Forms.Timer { Interval = 500 };
        Process viewer;
        ViewerLink link;
        bool leaving;
        Stopwatch loading;
        readonly List<Control> commands = new List<Control>();
        Camera selected;
        bool busy;

        public MainWindow(Adapter[] initialAdapters = null)
        {
            Text = "G300 相机助手  ·  调试版";
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;
            Font = new Font("Microsoft YaHei UI", 9f);
            BackColor = Paper;
            ForeColor = Navy;
            ClientSize = new Size(980, 750);
            MinimumSize = new Size(980, 660);
            AutoScroll = true;
            content.Bounds = new Rectangle(0, 0, 980, 750);
            content.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            Controls.Add(content);
            var banner = new Panel { BackColor = Navy };
            Place(banner, 0, 0, 980, 74, true);
            Label title = Caption("G300  相机助手", 80, 9, 340, 32, 16, Color.White, true);
            Label subtitle = Caption("跨网段搜索、预览和调试    /    沿用电脑当前上网配置", 81, 40, 530, 23, 9, Color.FromArgb(184, 212, 223));
            title.BackColor = subtitle.BackColor = Navy;
            var logo = new PictureBox { Image = Icon.ToBitmap(), SizeMode = PictureBoxSizeMode.Zoom };
            Place(logo, 24, 15, 44, 44);
            var tips = new Button();
            ButtonAt(tips, "使用说明", 844, 19, 112, false, true);
            Group(banner, title, subtitle, logo, tips);
            tips.Click += (s, e) => ShowHelp();

            Caption("连接相机的网卡", 24, 83, 250, 24);
            Caption("附加搜索网段  /  逗号分隔", 442, 83, 335, 24);
            adapter.DropDownStyle = ComboBoxStyle.DropDownList;
            adapter.FlatStyle = FlatStyle.Flat;
            adapter.DropDownWidth = 555;
            Place(adapter, 24, 111, 319, 30);
            var refresh = new Button();
            ButtonAt(refresh, "刷新", 352, 106, 72, false);
            Input(segments, 442, 111, 377, "192.168.0, 192.168.1", true);
            ButtonAt(search, "搜索相机", 835, 105, 121, true, true);
            refresh.Click += (s, e) => Reload();
            adapter.SelectedIndexChanged += (s, e) => ResetGrid();
            search.Click += async (s, e) => await Search();
            commands.AddRange(new Control[] { refresh, adapter, search, segments });

            SetupTable();
            Place(count, 24, 151, 650, 34, true);
            count.AutoEllipsis = true;
            count.ForeColor = Muted;
            count.TextAlign = ContentAlignment.MiddleLeft;
            count.Text = "选择连接相机的网卡，然后搜索";
            ButtonAt(preview, "实时预览", 705, 151, 120, true, true);
            ButtonAt(panel, "官方调试", 835, 151, 121, false, true);
            preview.Click += async (s, e) => await View(false);
            panel.Click += async (s, e) => await View(true);
            Place(grid, 24, 194, 932, 157, true);
            grid.CellDoubleClick += async (s, e) => { if (e.RowIndex >= 0 && preview.Enabled) await View(false); };
            grid.SelectionChanged += (s, e) => SelectCamera();

            var box = new Panel { BackColor = Color.White };
            Place(box, 24, 364, 932, 156, true);
            Place(identity, 39, 375, 892, 24, true);
            identity.BackColor = Color.White;
            identity.Font = new Font(Font, FontStyle.Bold);
            identity.TextAlign = ContentAlignment.MiddleLeft;
            string[] names = { "新 IP 地址", "子网掩码", "网关", "DNS" };
            var fields = new[] { address, mask, gateway, dns };
            for (int i = 0; i < fields.Length; ++i)
            {
                int x = 40 + i * 191;
                var label = Caption(names[i], x, 407, 175, 23);
                label.BackColor = Color.White;
                Input(fields[i], x, 435, 174, "");
                Group(box, label, fields[i]);
            }
            ButtonAt(apply, "检查并修改", 807, 429, 132, true, true);
            apply.Click += async (s, e) => await Change();
            var hint = Caption("跨网段时请核对网关和 DNS。写入前会检查地址占用，并显示完整变更。", 39, 474, 837, 27, 9, Muted);
            hint.BackColor = Color.White;
            Group(box, identity, apply, hint);

            Caption("诊断 IP", 24, 537, 70, 28, 10, Navy, true);
            Input(testIp, 100, 539, 162, "");
            var diagnose = new Button();
            ButtonAt(diagnose, "检测端口", 276, 533, 106, false);
            diagnose.Click += async (s, e) => await Diagnose();
            commands.AddRange(new Control[] { diagnose, testIp, grid });
            Place(state, 396, 534, 560, 34, true);
            state.TextAlign = ContentAlignment.MiddleRight;
            state.ForeColor = Accent;
            state.Font = new Font(Font, FontStyle.Bold);
            state.AutoEllipsis = true;
            state.Text = "就绪";
            Caption("操作记录", 24, 578, 260, 27, 10, Navy, true);
            var copy = new Button();
            ButtonAt(copy, "复制记录", 850, 573, 106, false, true);
            copy.Click += (s, e) => {
                try { if (history.TextLength > 0) Clipboard.SetText(history.Text); state.Text = "记录已复制"; }
                catch (Exception err) { MessageBox.Show(this, err.Message); }
            };
            history.Multiline = true;
            history.ReadOnly = true;
            history.BackColor = Color.White;
            history.ForeColor = Navy;
            history.BorderStyle = BorderStyle.None;
            history.ScrollBars = ScrollBars.Vertical;
            Place(history, 24, 616, 932, 114, true);
            Reload(initialAdapters);
            if (initialAdapters == null && !File.Exists(Npcap.LibraryPath))
                Log("未找到 Npcap。请先安装或修复 64 位 Npcap 驱动。");
            Resize += (s, e) => LayoutHeight();
            Shown += (s, e) => LayoutHeight();
            watch.Tick += (s, e) => CheckViewer();
            FormClosed += (s, e) => {
                watch.Dispose();
                if (link != null) link.Dispose();
                if (viewer != null) viewer.Dispose();
            };
            FormClosing += (s, e) => {
                if (viewer != null && e.CloseReason == CloseReason.UserClosing)
                {
                    e.Cancel = true;
                    leaving = true;
                    state.Text = "正在关闭相机窗口…";
                    RequestClose();
                    return;
                }
                if (busy && e.CloseReason == CloseReason.UserClosing)
                {
                    e.Cancel = true;
                    state.Text = "正在收发数据，请在本次操作结束后关闭";
                }
            };
        }

        void LayoutHeight()
        {
            content.Height = Math.Max(ClientSize.Height, 750);
            history.Height = content.Height - 636;
        }
        static void Group(Panel panel, params Control[] children)
        {
            foreach (var child in children)
            {
                int x = child.Left - panel.Left, y = child.Top - panel.Top;
                var anchors = child.Anchor;
                child.Anchor = AnchorStyles.Top | AnchorStyles.Left;
                panel.Controls.Add(child);
                child.Location = new Point(x, y);
                child.Anchor = anchors;
            }
        }
        void Place(Control item, int x, int y, int width, int height, bool stretch = false)
        {
            item.Bounds = new Rectangle(x, y, width, height);
            if (stretch) item.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
            content.Controls.Add(item);
        }
        Label Caption(string text, int x, int y, int w, int h, float size = 9, Color? color = null, bool bold = false)
        {
            var label = new Label { Text = text, TextAlign = ContentAlignment.MiddleLeft, ForeColor = color ?? Muted,
                Font = new Font(Font.FontFamily, size, bold ? FontStyle.Bold : FontStyle.Regular) };
            Place(label, x, y, w, h);
            return label;
        }
        void Input(TextBox input, int x, int y, int width, string value, bool stretch = false)
        {
            input.Text = value;
            input.Font = new Font("Microsoft YaHei UI", 10);
            input.BorderStyle = BorderStyle.FixedSingle;
            Place(input, x, y, width, 27, stretch);
        }
        void ButtonAt(Button button, string text, int x, int y, int width, bool primary, bool right = false)
        {
            button.Text = text;
            button.UseVisualStyleBackColor = false;
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = primary ? 0 : 1;
            button.FlatAppearance.BorderColor = Color.FromArgb(195, 210, 217);
            button.ForeColor = primary ? Color.White : Navy;
            button.BackColor = primary ? Accent : Color.White;
            button.Cursor = Cursors.Hand;
            button.Font = new Font(Font, FontStyle.Bold);
            Place(button, x, y, width, 35);
            if (right) button.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            button.BringToFront();
        }
        void SetupTable()
        {
            grid.BackgroundColor = Color.White;
            grid.BorderStyle = BorderStyle.None;
            grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            grid.GridColor = Paper;
            grid.ReadOnly = true;
            grid.AllowUserToAddRows = grid.AllowUserToDeleteRows = grid.AllowUserToResizeRows = false;
            grid.RowHeadersVisible = grid.MultiSelect = grid.EnableHeadersVisualStyles = false;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            grid.ColumnHeadersHeight = 35;
            grid.RowTemplate.Height = 33;
            grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(220, 231, 237);
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Navy;
            grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(211, 242, 235);
            grid.DefaultCellStyle.SelectionForeColor = Navy;
            grid.DefaultCellStyle.Padding = new Padding(5, 0, 0, 0);
            var titles = new[] { "型号", "当前 IP", "MAC 地址", "序列号", "固件版本" };
            var weights = new[] { 12, 17, 22, 21, 28 };
            for (int i = 0; i < titles.Length; i++)
            {
                var column = new DataGridViewTextBoxColumn { HeaderText = titles[i], FillWeight = weights[i],
                    SortMode = DataGridViewColumnSortMode.Automatic };
                grid.Columns.Add(column);
            }
        }
        void Log(string message)
        {
            if (IsDisposed || Disposing) return;
            if (InvokeRequired) { BeginInvoke(new Action<string>(Log), message); return; }
            if (history.TextLength > 60000) history.Text = history.Text.Substring(30000);
            history.AppendText("  " + DateTime.Now.ToString("HH:mm:ss") + "    " + message + Environment.NewLine);
        }
        void Reload(Adapter[] initialAdapters = null)
        {
            var current = adapter.SelectedItem as Adapter;
            adapter.Items.Clear();
            var choices = initialAdapters ?? Adapter.List();
            adapter.Items.AddRange(choices);
            if (choices.Length > 0)
                adapter.SelectedIndex = Math.Max(0, Array.FindIndex(choices, a => current != null && a.Id == current.Id));
            ResetGrid();
            if (initialAdapters == null)
                Log(choices.Length == 0 ? "没有可用网卡。请连接网线并刷新。" : "当前网卡  " + adapter.Text);
        }
        void ResetGrid()
        {
            grid.Rows.Clear();
            count.Text = "搜索后按 MAC 和序列号选择相机，双击打开预览";
            SelectCamera();
        }
        void SelectCamera()
        {
            selected = grid.SelectedRows.Count == 1 ? grid.SelectedRows[0].Tag as Camera : null;
            bool ready = selected != null && selected.Supported;
            identity.Text = selected == null ? "请选择一台相机" :
                selected.Model + "    " + Ip.Text(selected.Net.Address) + "    " + selected.Key + "    " + selected.Serial +
                (ready ? "" : "    仅供查看");
            address.Clear();
            mask.Text = selected == null ? "" : Ip.Text(selected.Net.Mask);
            gateway.Text = selected == null ? "" : Ip.Text(selected.Net.Gateway);
            dns.Text = selected == null ? "" : Ip.Text(selected.Net.Dns);
            if (selected != null) testIp.Text = Ip.Text(selected.Net.Address);
            EnableFields();
        }
        void EnableFields()
        {
            bool enabled = selected != null && selected.Supported && !busy && viewer == null;
            preview.Enabled = panel.Enabled = enabled;
            foreach (var c in new Control[] { address, mask, gateway, dns, apply }) c.Enabled = enabled;
        }
        void ShowCameras(IEnumerable<Camera> devices, string select = null)
        {
            grid.Rows.Clear();
            DataGridViewRow chosen = null;
            foreach (var c in devices)
            {
                var row = grid.Rows[grid.Rows.Add(c.Model, Ip.Text(c.Net.Address), c.Key, c.Serial, c.Firmware)];
                row.Tag = c;
                if (c.Key == select) chosen = row;
            }
            grid.ClearSelection();
            if (chosen == null && grid.Rows.Count == 1) chosen = grid.Rows[0];
            if (chosen != null) { grid.CurrentCell = chosen.Cells[0]; chosen.Selected = true; }
            SelectCamera();
            count.Text = grid.Rows.Count == 0 ? "没有收到设备回复。可检测已知 IP，或检查网卡、网线和交换机隔离。" :
                "发现 " + grid.Rows.Count + " 台设备    /    双击预览，或选中后打开官方调试";
        }
        async Task Run(string title, Func<Session, string> worker)
        {
            if (busy) return;
            var nic = adapter.SelectedItem as Adapter;
            if (nic == null) { MessageBox.Show(this, "请先选择已连接的网卡。"); return; }
            busy = true;
            foreach (var item in commands) item.Enabled = false;
            EnableFields();
            state.Text = title + "…";
            state.ForeColor = Accent;
            Log(title + "    " + nic.Name);
            Session active = null;
            try
            {
                string result = await Task.Run(() => {
                    var all = Adapter.List();
                    var current = all.FirstOrDefault(a => a.Id == nic.Id && a.Mac.SequenceEqual(nic.Mac));
                    if (current == null) throw new IOException("网卡已断开或发生变化，请刷新网卡列表。");
                    using (var wire = new Npcap(current))
                    {
                        active = new Session(current, wire, all.SelectMany(a => a.Addresses), Log);
                        return worker(active);
                    }
                });
                state.Text = result;
                Log(result);
            }
            catch (Exception ex)
            {
                bool sent = active != null && active.Attempted;
                state.Text = sent ? "写入结果待确认，请重新搜索" : "操作已停止";
                state.ForeColor = Color.Firebrick;
                Log(state.Text + "    " + ex.Message);
                if (sent) ResetGrid();
                MessageBox.Show(this, ex.Message, state.Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                busy = false;
                foreach (var item in commands) item.Enabled = true;
                EnableFields();
                if (leaving && viewer == null) BeginInvoke(new Action(Close));
            }
        }
        async Task Search()
        {
            var text = segments.Text;
            ResetGrid();
            Camera[] found = null;
            await Run("搜索相机", session => {
                found = session.Search(Ip.Segments(text));
                return "搜索完成，发现 " + found.Length + " 台设备";
            });
            if (found != null) ShowCameras(found);
        }
        async Task Diagnose()
        {
            string input = testIp.Text;
            await Run("检测网页和 SDK 端口", session => session.Diagnose(Ip.Parse(input)));
        }
        async Task View(bool official)
        {
            Camera c = selected;
            if (viewer != null || busy || c == null || !c.Supported) return;
            var nic = (Adapter)adapter.SelectedItem;
            string title = official ? "官方调试" : "实时预览";
            await Run("准备" + title, session => {
                string runtime = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Runtime");
                string host = Path.Combine(runtime, "G300.Console.exe");
                if (!File.Exists(host) || !File.Exists(Path.Combine(runtime, "OcxConfig.ocx")) ||
                    !File.Exists(Path.Combine(runtime, "NetSDK.dll")))
                    throw new IOException("缺少相机组件，请按 docs/runtime.md 将配套的 32 位厂商组件放入 Runtime 目录。");
                var transport = new ViewerLink(nic, c, session.PrepareViewer(c), Log);
                try
                {
                    transport.Start();
                    string args = (official ? "panel " : "video ") + transport.Endpoint + " " +
                        Ip.Text(c.Net.Address) + " " + c.Key + " " + Process.GetCurrentProcess().Id;
                    viewer = Process.Start(new ProcessStartInfo(host, args) {
                        WorkingDirectory = runtime, UseShellExecute = false });
                    link = transport;
                }
                catch { transport.Dispose(); throw; }
                return title + "窗口已启动    " + Ip.Text(c.Net.Address);
            });
            if (viewer != null)
            {
                if (official)
                {
                    loading = Stopwatch.StartNew();
                    state.Text = "正在加载官方控件…";
                }
                watch.Start();
            }
        }
        void RequestClose()
        {
            try { if (!viewer.HasExited) viewer.CloseMainWindow(); }
            catch (InvalidOperationException) { }
        }
        async void CheckViewer()
        {
            if (!viewer.HasExited)
            {
                if (link.Failure != null || leaving) RequestClose();
                else if (loading != null && !busy)
                {
                    try
                    {
                        viewer.Refresh();
                        if (viewer.MainWindowHandle == IntPtr.Zero)
                            state.Text = "正在加载官方控件    " + (int)loading.Elapsed.TotalSeconds + " 秒";
                        else
                        {
                            state.Text = "官方调试窗口已打开";
                            loading = null;
                        }
                    }
                    catch (InvalidOperationException) { return; }
                }
                return;
            }
            watch.Stop();
            loading = null;
            int code = viewer.ExitCode;
            string error = link.Failure;
            await Task.Run(() => link.Dispose());
            viewer.Dispose();
            viewer = null;
            link = null;
            EnableFields();
            string result = error ?? (code == 0 ? "相机窗口已关闭" : "相机窗口异常退出，代码 " + code + "，请重新连接");
            if (!busy) state.Text = result;
            Log(result);
            if (leaving && !busy) Close();
        }
        async Task Change()
        {
            var c = selected;
            if (busy || c == null || viewer != null) return;
            Settings next;
            try
            {
                next = new Settings { Address = Ip.Parse(address.Text, "新 IP"), Mask = Ip.Parse(mask.Text, "掩码"),
                    Gateway = Ip.Parse(gateway.Text, "网关"), Dns = Ip.Parse(dns.Text, "DNS") };
                next.Validate();
                if (next.Address == c.Net.Address) throw new ArgumentException("新 IP 与原地址相同。");
            }
            catch (ArgumentException ex) { MessageBox.Show(this, ex.Message, "请检查网络参数"); return; }
            var prompt = c.Model + "     " + c.Key + "\r\n序列号  " + c.Serial + "\r\n\r\n当前配置\r\n" +
                c.Net.Describe() + "\r\n\r\n新配置\r\n" + next.Describe() +
                "\r\n\r\n改址会中断相机当前连接。确认修改这一台设备？";
            if (MessageBox.Show(this, prompt, "确认相机和网络参数", MessageBoxButtons.YesNo,
                MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            Camera verified = null;
            Log("原配置  " + c.Key + "    " + c.Net.Describe().Replace("\r\n", "    "));
            await Run("检查并修改地址", session => {
                verified = session.Change(c, next);
                return "已验证新地址  " + Ip.Text(next.Address);
            });
            if (verified == null) return;
            var list = grid.Rows.Cast<DataGridViewRow>().Select(row => (Camera)row.Tag)
                .Select(item => item.Key == verified.Key ? verified : item).ToArray();
            ShowCameras(list, verified.Key);
            MessageBox.Show(this, "同一台相机已在新地址响应，网络参数回读一致。\r\n\r\n" + verified.Net.Describe(),
                "改址成功", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        void ShowHelp()
        {
            MessageBox.Show(this,
                "1. 选择与相机接在同一交换网络的网卡，点击「搜索相机」。默认覆盖电脑现有地址以及 192.168.0、192.168.1 网段，其他网段按前三段填写。\r\n\r\n" +
                "2. 按 MAC 和序列号选择设备。填入新 IP，掩码、网关、DNS 自动沿用原值。跨网段时请根据现场网络修改，不能只改第三段就直接套用旧网关。\r\n\r\n" +
                "3. 点击「检查并修改」。程序会检查冲突、核实身份、单播写入一次并回读。离线设备不会响应占用检查，请核对现场分配表。\r\n\r\n" +
                "4. 找不到相机时，可单独诊断已知 IP。网页 80 和 SDK 30000 都拒绝连接时，检查运行灯和启动状态。检查交换机 VLAN、端口隔离及网线。\r\n\r\n" +
                "5. 双击设备预览。默认辅码流，可切换高清、抓图、录像。文件保存在「图片」下的 G300 文件夹。\r\n\r\n" +
                "6. 打开「官方调试」后等待控件加载，再点「自动登录」或输入相机账号。窗口顶部显示真实 IP，127 开头的地址仅用于本机转接。改 IP 请关闭调试窗口后回主界面。\r\n\r\n" +
                "相机和电脑需在同一二层网络。本工具依赖 Npcap，临时源地址只在操作期间使用。支持 G300 系列兼容协议，现场验证型号为 G300_2。",
                "G300 相机助手  ·  使用说明", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            bool first;
            using (var guard = new Mutex(true, @"Local\G300Studio", out first))
            {
                if (!first) { MessageBox.Show("相机助手已在运行。"); return; }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new MainWindow());
            }
        }
    }
}
