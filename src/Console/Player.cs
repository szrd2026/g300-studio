using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace G300
{
    // All blocking SDK calls are serialized by the window. Keep the rendering HWND
    // alive until StopVideo returns, including when closing during connection.
    internal sealed class Player : Form
    {
        readonly Panel screen = new Panel { BackColor = Color.Black, Dock = DockStyle.Fill };
        readonly FlowLayoutPanel bar = new FlowLayoutPanel {
            Dock = DockStyle.Top, Height = 55, Padding = new Padding(9, 8, 0, 0), WrapContents = false };
        readonly Label status = new Label { Dock = DockStyle.Bottom, Height = 34,
            TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(14, 0, 0, 0), AutoEllipsis = true };
        readonly Button main, sub, photo, record, retry, login;
        readonly Timer monitor = new Timer { Interval = 1200 };
        readonly string endpoint, device;
        readonly string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "G300");
        bool busy, closing, finished, initialized, connected, recording, full;
        int handle = -1, stream = -1;
        string movie;
        DateTime started;
        FormWindowState previous;
        Rectangle normal;
        readonly Color accent = Color.FromArgb(0, 130, 117);

        public Player(string ip, string address, string mac)
        {
            endpoint = ip;
            device = address;
            Text = "实时预览    " + address + "    " + mac;
            Font = new Font("Microsoft YaHei UI", 9);
            BackColor = Color.FromArgb(21, 44, 64);
            ForeColor = Color.White;
            ClientSize = new Size(1088, 701);
            MinimumSize = new Size(890, 510);
            StartPosition = FormStartPosition.CenterScreen;
            KeyPreview = true;
            Controls.AddRange(new Control[] { screen, status, bar });
            sub = Command("流畅 · 辅码流", 115, async () => await Play(1));
            main = Command("高清 · 主码流", 115, async () => await Play(0));
            photo = Command("抓图", 72, async () => await Run(Snapshot));
            record = Command("开始录像", 92, async () => await Run(ToggleRecord));
            Command("打开目录", 90, () => {
                try { Directory.CreateDirectory(folder); Process.Start("explorer.exe", "\"" + folder + "\""); }
                catch (Exception ex) { status.Text = ex.Message; }
                return Task.FromResult(0);
            });
            retry = Command("重新连接", 90, () => accountLogin ? Login() : Connect(null, null));
            login = Command("账号登录", 90, Login);
            Command("全屏 F11", 88, ToggleFull);
            screen.DoubleClick += (s, e) => ToggleFull();
            KeyDown += (s, e) => {
                if (e.KeyCode == Keys.F11 || (full && e.KeyCode == Keys.Escape)) ToggleFull();
            };
            monitor.Tick += (s, e) => {
                if (busy || !connected || stream < 0) return;
                if (Sdk.Net_QueryConnState(handle) != 0 || Sdk.Net_QueryVideoState(handle) != 0)
                    status.Text = "等待相机恢复视频，可点「重新连接」" + (recording ? "    录像可能中断" : "");
                else if (recording) status.Text = "● 正在录像    " + (DateTime.Now - started).ToString(@"hh\:mm\:ss") + "    " + movie;
                else if (status.Text.StartsWith("等待") || status.Text.StartsWith("正在"))
                    status.Text = device + (stream == 1 ? "    辅码流" : "    主码流") + "    双击画面全屏，Esc 退出";
            };
            Shown += async (s, e) => { monitor.Start(); await Connect(null, null); };
            FormClosing += (s, e) => {
                if (finished) return;
                e.Cancel = true;
                closing = true;
                monitor.Stop();
                if (!busy) BeginInvoke(new Action(Shutdown));
            };
            FormClosed += (s, e) => monitor.Dispose();
        }

        Button Command(string text, int width, Func<Task> action)
        {
            var button = new Button { Text = text, Width = width, Height = 33, FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(46, 70, 90), ForeColor = Color.White, Cursor = Cursors.Hand };
            button.FlatAppearance.BorderSize = 0;
            button.Click += async (s, e) => await action();
            bar.Controls.Add(button);
            return button;
        }

        Task ToggleFull()
        {
            if (!full)
            {
                previous = WindowState;
                normal = previous == FormWindowState.Normal ? Bounds : RestoreBounds;
                WindowState = FormWindowState.Normal;
                FormBorderStyle = FormBorderStyle.None;
                Bounds = Screen.FromControl(this).Bounds;
            }
            else
            {
                FormBorderStyle = FormBorderStyle.Sizable;
                Bounds = normal;
                WindowState = previous;
            }
            full = !full;
            bar.Visible = status.Visible = !full;
            return Task.FromResult(0);
        }

        static void Check(int code, string name)
        {
            if (code == 0) return;
            string reason;
            switch (code)
            {
                case 2: reason = "连接失败，请确认相机在线，关闭其他调试客户端后重试"; break;
                case 7: reason = "请求超时"; break;
                case 13: reason = "相机连接数已满"; break;
                case 18: case 19: case 20: reason = "请用「账号登录」输入有效的相机凭据"; break;
                case 1007: reason = "当前账号权限受限"; break;
                default: reason = "请检查相机状态或切换码流"; break;
            }
            throw new IOException(name + "失败（SDK " + code + "）  " + reason);
        }

        void Buttons()
        {
            sub.BackColor = stream == 1 ? accent : Color.FromArgb(46, 70, 90);
            main.BackColor = stream == 0 ? accent : Color.FromArgb(46, 70, 90);
            record.BackColor = recording ? Color.Firebrick : Color.FromArgb(46, 70, 90);
            record.Text = recording ? "停止录像" : "开始录像";
            retry.Enabled = login.Enabled = !busy && !recording;
            sub.Enabled = main.Enabled = !busy && connected && !recording;
            photo.Enabled = record.Enabled = !busy && stream >= 0;
        }

        async Task Run(Func<string> operation)
        {
            if (busy || closing) return;
            busy = true;
            Buttons();
            try { status.Text = await Task.Run(operation); }
            catch (Exception ex) { status.Text = ex.Message; }
            finally
            {
                busy = false;
                Buttons();
                if (closing) Shutdown();
            }
        }

        async Task Login()
        {
            using (var dialog = new Form { Text = "相机账号", ClientSize = new Size(320, 153), Font = Font,
                FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent,
                MinimizeBox = false, MaximizeBox = false })
            {
                var user = new TextBox { Left = 80, Top = 17, Width = 215, MaxLength = 31 };
                var password = new TextBox { Left = 80, Top = 56, Width = 215, UseSystemPasswordChar = true, MaxLength = 63 };
                var ok = new Button { Text = "登录", Left = 195, Top = 101, Width = 100, Height = 32, DialogResult = DialogResult.OK };
                dialog.Controls.AddRange(new Control[] { new Label { Left = 18, Top = 20, Text = "用户名", Width = 60 },
                    new Label { Left = 18, Top = 60, Text = "密码", Width = 60 }, user, password, ok });
                dialog.AcceptButton = ok;
                if (dialog.ShowDialog(this) == DialogResult.OK && user.Text.Length > 0)
                    await Connect(user.Text, password.Text);
            }
        }

        bool accountLogin;
        Task Connect(string user, string password)
        {
            int desired = stream < 0 ? 1 : stream;
            IntPtr window = screen.Handle;
            status.Text = "正在连接 " + device;
            return Run(() => {
                Disconnect();
                if (!initialized)
                {
                    Check(Sdk.Net_Init(), "初始化");
                    initialized = true;
                }
                Check(Sdk.Net_SetSynTimePeriod(0), "关闭 SDK 自动校时");
                handle = Sdk.Net_AddCamera(endpoint);
                if (handle == -1) throw new IOException("相机初始化失败，请重新打开预览。");
                int rc = user == null ? Sdk.Net_ConnCamera(handle, 30000, 5) :
                    Sdk.Net_ConnCameraEx(handle, 30000, 5, user, password);
                Check(rc, "连接");
                accountLogin = user != null;
                connected = true;
                try { return StartStream(desired, window); }
                catch (IOException) { return StartStream(1 - desired, window); }
            });
        }

        Task Play(int selected)
        {
            var window = screen.Handle;
            status.Text = "正在切换码流…";
            return Run(() => StartStream(selected, window));
        }

        string StartStream(int selected, IntPtr window)
        {
            if (stream >= 0) Check(Sdk.Net_StopVideo(handle), "停止视频");
            stream = -1;
            Check(Sdk.Net_StartVideo(handle, selected, window), "打开视频");
            stream = selected;
            return "等待视频关键帧…";
        }

        string FileName(string ext)
        {
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, device + "_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ext);
            if (Encoding.Default.GetByteCount(path) >= 250 || Encoding.Default.GetString(Encoding.Default.GetBytes(path)) != path)
                throw new IOException("相机 SDK 无法使用当前图片目录，请检查路径长度及字符。");
            return path;
        }

        string Snapshot()
        {
            string path = FileName(".jpg");
            Check(Sdk.Net_SaveJpgFile(handle, path), "抓图");
            if (!File.Exists(path) || new FileInfo(path).Length < 4) throw new IOException("未取得画面，等视频稳定后再抓图。");
            return "已保存    " + path;
        }

        string ToggleRecord()
        {
            if (!recording)
            {
                movie = FileName(".avi");
                Check(Sdk.Net_StartRecord(handle, movie), "开始录像");
                started = DateTime.Now;
                recording = true;
                return "● 正在录像    " + movie;
            }
            Check(Sdk.Net_StopRecord(handle), "停止录像");
            recording = false;
            return File.Exists(movie) && new FileInfo(movie).Length > 0 ? "录像已保存    " + movie : "录像没有写入有效数据";
        }

        void Disconnect()
        {
            if (handle < 0) return;
            if (recording) Sdk.Net_StopRecord(handle);
            if (stream >= 0) Sdk.Net_StopVideo(handle);
            if (connected) Sdk.Net_DisConnCamera(handle);
            Sdk.Net_DelCamera(handle);
            recording = connected = false;
            stream = handle = -1;
        }

        async void Shutdown()
        {
            if (busy || finished) return;
            busy = true;
            Buttons();
            status.Text = "正在结束预览…";
            try { await Task.Run(() => { Disconnect(); if (initialized) Sdk.Net_UNinit(); }); }
            finally { finished = true; Close(); }
        }
    }
}
