using System;
using System.IO;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

namespace G300
{
    // The fake switch never opens a network interface. Its only accepted write is a unicast to the test MAC.
    internal class SimulatedSwitch : ILink
    {
        internal static readonly byte[] Peer = { 0x02, 0, 0, 0, 0, 0x02 };
        internal static readonly byte[] Other = { 0x22, 2, 3, 4, 5, 6 };
        internal static readonly Adapter Pc = new Adapter { Name = "模拟网卡", Id = "fake",
            Addresses = new uint[] { Ip.Parse("198.51.100.25") }, Mac = new byte[] { 0x02, 0, 0, 0, 0, 0x01 } };
        internal Settings Net = new Settings { Address = Ip.Parse("192.0.2.40"), Mask = 0xffffff00,
            Gateway = Ip.Parse("192.0.2.1"), Dns = Ip.Parse("192.0.2.1") };
        internal string Serial = "DEMO-0001";
        internal uint Collision;
        internal bool Silent, Ignore, Duplicate, BadReadback;
        internal int Writes;
        internal byte[] Last;
        readonly Queue<byte[]> pending = new Queue<byte[]>();
        internal byte[] Answer(uint ip, int port)
        {
            var b = new byte[576];
            b[4] = 0x30; b[5] = 1; b[6] = 0xf0; b[7] = 0x13;
            Encoding.ASCII.GetBytes("Demo firmware").CopyTo(b, 144);
            Encoding.ASCII.GetBytes("G300_2").CopyTo(b, 336);
            Encoding.ASCII.GetBytes(Serial).CopyTo(b, 400);
            Wire.Put32(b, 532, Net.Address); Wire.Put32(b, 536, Net.Mask);
            Wire.Put32(b, 540, Net.Gateway); Wire.Put32(b, 544, Net.Dns);
            Peer.CopyTo(b, 568);
            var reply = Wire.Datagram(Peer, Pc.Mac, Net.Address, ip, 60010, b);
            Wire.Put16(reply, 36, port);
            return reply;
        }
        public void Send(byte[] frame)
        {
            if (Wire.Read16(frame, 12) == 0x806)
            {
                uint addr = Wire.Read32(frame, 38);
                uint src = Wire.Read32(frame, 28);
                if (addr == Net.Address && !Silent) pending.Enqueue(Wire.Arp(Peer, addr, src, Pc.Mac));
                if (addr == Collision || (Duplicate && addr == Net.Address)) pending.Enqueue(Wire.Arp(Other, addr, src, Pc.Mac));
                return;
            }
            if (frame[23] != 17) return;
            uint target = Wire.Read32(frame, 30);
            if (frame.Length == 1482 && Wire.Read32(frame, 46) == 0x2001f013)
            {
                if (!Silent && (target == Net.Address || target == uint.MaxValue))
                    pending.Enqueue(Answer(Wire.Read32(frame, 26), Wire.Read16(frame, 34)));
                return;
            }
            Writes++;
            if (frame.Length != 282 || target != Net.Address || !Wire.Equal(frame, 0, Peer) ||
                !Wire.Equal(frame, 114, Peer) || Wire.Read32(frame, 46) != 0x11025 ||
                Wire.Read16(frame, 36) != 60010 || BitConverter.ToString(frame, 98, 16).Replace("-", "") !=
                "21232F297A57A5A743894A0E4A801FC3") throw new Exception("Wire layout mismatch");
            Last = frame;
            if (Ignore) return;
            Net = new Settings { Address = Wire.Read32(frame, 62), Mask = Wire.Read32(frame, 66),
                Gateway = Wire.Read32(frame, 70), Dns = Wire.Read32(frame, 74) };
            if (BadReadback) Net.Dns = 0;
            Silent = SilentAfterWrite;
        }
        public bool SilentAfterWrite;
        public void Read(int milliseconds, Action<byte[]> receive)
        {
            while (pending.Count != 0) receive(pending.Dequeue());
        }
        public void Dispose() {}
    }
    internal static class Checks
    {
        static Session Open(SimulatedSwitch sw)
        {
            return new Session(SimulatedSwitch.Pc, sw, SimulatedSwitch.Pc.Addresses, m => {});
        }
        static void Assert(bool ok, string label)
        {
            if (!ok) throw new Exception("FAILED " + label);
            Console.WriteLine("PASS " + label);
        }
        static void Reject(Action action, string label)
        {
            try { action(); }
            catch (IOException e) { Console.WriteLine("PASS " + label + " " + e.Message); return; }
            catch (ArgumentException e) { Console.WriteLine("PASS " + label + " " + e.Message); return; }
            throw new Exception("FAILED " + label);
        }
        static Camera Select(SimulatedSwitch sw)
        {
            return Open(sw).Search(Ip.Segments("203.0.113,192.0.2")).Single();
        }
        static Settings Target(uint address = 0xc0000250)
        {
            return new Settings { Address = address, Mask = 0xffffff00, Gateway = (address & 0xffffff00) + 1,
                Dns = (address & 0xffffff00) + 1 };
        }
        static void Test()
        {
            var sw = new SimulatedSwitch();
            var selected = Select(sw);
            Assert(selected.Key == "02-00-00-00-00-02" && selected.Serial == sw.Serial &&
                selected.Net.Address == Ip.Parse("192.0.2.40"), "discovery, identity and deduplication");
            var raw = sw.Answer(0xc00002fa, 54321);
            for (int i = 0; i < 618; i++) if (Wire.Parse(raw.Take(i).ToArray()) != null) throw new Exception("short packet");
            raw[6] ^= 2;
            Assert(Wire.Parse(raw) == null, "truncated packets and inconsistent MAC rejected");
            var next = Target();
            var view = new SimulatedSwitch { Collision = 0xc00002f6 };
            Assert(Open(view).PrepareViewer(selected) == 0xc00002f5, "viewer avoids occupied source");
            view.Duplicate = true;
            Reject(() => Open(view).PrepareViewer(selected), "viewer detects duplicate camera IP");
            view.Duplicate = false;
            view.Serial = "changed";
            Reject(() => Open(view).PrepareViewer(selected), "viewer detects replacement");
            Assert(view.Writes == 0, "preview never writes device settings");
            var updated = Open(sw).Change(selected, next);
            Assert(updated.Net.Same(next) && sw.Writes == 1 && updated.Matches(selected), "same-subnet unicast and readback");
            sw = new SimulatedSwitch { Net = Target(0xcb00710a), Collision = 0xcb0071fa };
            updated = Open(sw).Change(Select(sw), next);
            Assert(updated.Net.Same(next) && sw.Writes == 1 && Wire.Read32(sw.Last, 26) == 0xcb0071f9, "cross-subnet, skip occupied .250");
            sw = new SimulatedSwitch { Net = Target(0xc000020a) };
            sw.Net.Mask = 0xffffff80;
            var narrow = Target(0xc0000288);
            narrow.Mask = 0xffffff80;
            narrow.Gateway = narrow.Dns = 0xc0000281;
            updated = Open(sw).Change(Select(sw), narrow);
            Assert(updated.Net.Same(narrow) && Wire.Read32(sw.Last, 26) == 0xc000027e, "source inside /25");
            sw = new SimulatedSwitch { Collision = next.Address };
            Reject(() => Open(sw).Change(selected, next), "busy target");
            sw.Duplicate = true; sw.Collision = 0;
            Reject(() => Open(sw).Change(selected, next), "duplicate source IP");
            sw.Duplicate = false;
            sw.Serial = "replaced";
            Reject(() => Open(sw).Change(selected, next), "camera swapped");
            Reject(() => Open(sw).Change(selected, Target(SimulatedSwitch.Pc.Addresses[0])), "computer address");
            Assert(sw.Writes == 0, "no writes on failure");
            foreach (var fail in new[] { new SimulatedSwitch { Ignore = true },
                new SimulatedSwitch { SilentAfterWrite = true }, new SimulatedSwitch { BadReadback = true } })
            {
                Reject(() => Open(fail).Change(selected, next), "unverified write");
                Assert(fail.Writes == 1, "no blind retry");
            }
            Reject(() => Ip.Parse("192.0.2.256"), "invalid IP");
            Reject(() => Target(0xc0000200).Validate(), "network address");
            Reject(() => Target(0xc00002ff).Validate(), "broadcast");
            next.Gateway = 0xcb007101;
            Reject(next.Validate, "gateway outside subnet");
            next.Mask = 0xff00ff00;
            Reject(next.Validate, "noncontiguous mask");
            Assert(Ip.Segments("203.0.113.0/24，192.0.2,192.0.2").Length == 2, "custom networks");
        }
        static void Preview(string path)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using (var form = new MainWindow(new[] { SimulatedSwitch.Pc }))
            {
                form.StartPosition = FormStartPosition.Manual;
                form.Location = new Point(-10000, -10000);
                form.ShowInTaskbar = false;
                form.Opacity = 0;
                form.Show();
                var segments = (TextBox)typeof(MainWindow).GetField("segments", BindingFlags.NonPublic | BindingFlags.Instance)
                    .GetValue(form);
                segments.Text = "192.0.2, 203.0.113";
                var c = Select(new SimulatedSwitch());
                typeof(MainWindow).GetMethod("ShowCameras", BindingFlags.NonPublic | BindingFlags.Instance)
                    .Invoke(form, new object[] { new[] { c }, c.Key });
                Application.DoEvents();
                using (var bitmap = new Bitmap(form.Width, form.Height))
                {
                    form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, form.Size));
                    var bounds = new Rectangle(form.PointToScreen(Point.Empty) - (Size)form.Location, form.ClientSize);
                    using (var client = bitmap.Clone(bounds, bitmap.PixelFormat))
                        client.Save(path, System.Drawing.Imaging.ImageFormat.Png);
                }
            }
        }
        [STAThread]
        static void Main(string[] args)
        {
            if (args.Length == 2 && args[0] == "preview") { Preview(args[1]); return; }
            if (args.Length == 2 && args[0] == "discover")
            {
                var all = Adapter.List();
                var nic = all.Single(a => a.Name == args[1]);
                using (var link = new Npcap(nic))
                {
                    var session = new Session(nic, link, all.SelectMany(a => a.Addresses), Console.WriteLine);
                    var found = session.Search(Ip.Segments("192.168.0,192.168.1"));
                    Console.WriteLine("Discovered " + found.Length);
                    foreach (var c in found) Console.WriteLine(c.Model + " " + Ip.Text(c.Net.Address) + " " + c.Key);
                }
                return;
            }
            if (args.Length == 3 && args[0] == "arp")
            {
                var nic = Adapter.List().Single(a => a.Name == args[1]);
                var ip = Ip.Parse(args[2]);
                using (var link = new Npcap(nic))
                {
                    bool replied = false;
                    link.Send(Wire.Arp(nic.Mac, nic.Addresses.First(), ip));
                    link.Read(1000, b => {
                        if (Wire.Read16(b, 12) == 0x806 && Wire.Read16(b, 20) == 2 &&
                            Wire.Read32(b, 28) == ip && Wire.Equal(b, 0, nic.Mac)) replied = true;
                    });
                    Assert(replied, "Npcap send and receive");
                }
                return;
            }
            Test();
        }
    }
}
