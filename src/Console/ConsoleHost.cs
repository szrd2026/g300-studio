using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace G300
{
    internal sealed class Official : Form
    {
        [DllImport("kernel32.dll")]
        static extern bool TerminateProcess(IntPtr process, uint code);
        readonly CameraPanel control = new CameraPanel();
        readonly Panel viewport = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        readonly Label status = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true, ForeColor = Color.White, Padding = new Padding(14, 0, 0, 0) };
        readonly Button auto = new Button { Text = "自动登录", Dock = DockStyle.Right, Width = 110,
            FlatStyle = FlatStyle.Flat, ForeColor = Color.White, BackColor = Color.FromArgb(0, 115, 104) };
        readonly Timer check = new Timer { Interval = 1200 };
        bool online;
        string identity;

        public Official(string endpoint, string device, string mac)
        {
            Text = "官方调试    " + device + "    " + mac;
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(1200, 820);
            MinimumSize = new Size(760, 520);
            WindowState = FormWindowState.Maximized;
            Font = new Font("Microsoft YaHei UI", 9);
            var bar = new Panel { Dock = DockStyle.Top, Height = 40, BackColor = Color.FromArgb(21, 44, 64) };
            auto.FlatAppearance.BorderSize = 0;
            bar.Controls.AddRange(new Control[] { status, auto });
            Controls.AddRange(new Control[] { viewport, bar });
            status.Text = device + "    正在加载相机控件…";
            auto.Enabled = false;
            var resize = new Timer { Interval = 180 };
            viewport.Resize += (s, e) => {
                if (!control.IsHandleCreated) return;
                resize.Stop();
                resize.Start();
            };
            resize.Tick += (s, e) => { resize.Stop(); Fit(); };
            check.Tick += (s, e) => UpdateStatus();
            auto.Click += (s, e) => {
                auto.Enabled = false;
                try { control.ControlObject.AutoLogin(); UpdateStatus(); }
                catch (Exception ex) { status.Text = ex.Message; }
                finally { auto.Enabled = true; }
            };
            Load += (s, e) => {
                Fit();
                viewport.Controls.Add(control);
                control.CreateControl();
                dynamic ocx = control.ControlObject;
                identity = device + "    " + mac + "    控件 " + ocx.GetVersion();
                if (!ocx.SetIP(endpoint)) throw new IOException("官方控件未接受本地连接地址。");
                Sdk.Net_SetSynTimePeriod(0);
                auto.Enabled = true;
                UpdateStatus();
                check.Start();
            };
            FormClosed += (s, e) => {
                resize.Dispose();
                check.Dispose();
                // Some releases block in AxHost.Dispose after the user closes
                // the form. Bound teardown to this private control process.
                Task.Run(async () => {
                    await Task.Delay(3000);
                    TerminateProcess(Process.GetCurrentProcess().Handle, 0);
                });
            };
        }
        void Fit()
        {
            var area = viewport.ClientSize;
            control.Size = new Size(Math.Max(1366, area.Width), Math.Max(768, area.Height));
        }
        void UpdateStatus()
        {
            bool current = control.ControlObject.IsConnected();
            if (online != current)
            {
                online = current;
                auto.Visible = !online;
            }
            status.Text = identity + (online ? "    已连接    /    修改 IP 请返回主窗口" :
                "    请登录相机，或使用控件自带的自动登录");
        }
    }

    internal static class ConsoleHost
    {
        [STAThread]
        static int Main(string[] args)
        {
            IPAddress endpoint, device;
            int parentId;
            if (args.Length != 5 || (args[0] != "video" && args[0] != "panel") ||
                !IPAddress.TryParse(args[1], out endpoint) || !IPAddress.IsLoopback(endpoint) ||
                !IPAddress.TryParse(args[2], out device) || !int.TryParse(args[4], out parentId)) return 2;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            try
            {
                using (var parent = Process.GetProcessById(parentId))
                using (var form = args[0] == "panel" ? (Form)new Official(args[1], args[2], args[3]) :
                    new Player(args[1], args[2], args[3]))
                {
                    form.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                    form.Shown += (s, e) => {
                        parent.Exited += (sender, ev) => {
                            try { form.BeginInvoke(new Action(form.Close)); }
                            catch (InvalidOperationException) { }
                        };
                        parent.EnableRaisingEvents = true;
                    };
                    Application.Run(form);
                }
                return 0;
            }
            catch (Exception ex)
            {
                MessageBox.Show("相机窗口启动或运行失败。请核对 Runtime 文件和 x86 VC++ 运行库。\r\n\r\n" +
                    ex.Message, "G300 调试", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return 1;
            }
        }
    }
}
