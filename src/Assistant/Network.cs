using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace G300
{
    internal interface ILink : IDisposable
    {
        void Send(byte[] packet);
        void Read(int milliseconds, Action<byte[]> receive);
    }

    internal sealed class Npcap : ILink
    {
        const CallingConvention C = CallingConvention.Cdecl;
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr LoadLibraryEx(string path, IntPtr file, uint flags);
        [DllImport("wpcap.dll", CallingConvention = C)]
        static extern IntPtr pcap_open_live(string name, int size, int promisc, int timeout, StringBuilder error);
        [DllImport("wpcap.dll", CallingConvention = C)]
        static extern int pcap_setnonblock(IntPtr handle, int flag, StringBuilder error);
        [DllImport("wpcap.dll", CallingConvention = C)]
        static extern int pcap_setmintocopy(IntPtr handle, int bytes);
        [DllImport("wpcap.dll", CallingConvention = C)]
        static extern IntPtr pcap_getevent(IntPtr handle);
        [DllImport("wpcap.dll", CallingConvention = C)]
        static extern int pcap_compile(IntPtr handle, IntPtr program, string rule, int optimize, uint mask);
        [DllImport("wpcap.dll", CallingConvention = C)]
        static extern int pcap_setfilter(IntPtr handle, IntPtr program);
        [DllImport("wpcap.dll", CallingConvention = C)]
        static extern void pcap_freecode(IntPtr program);
        [DllImport("wpcap.dll", CallingConvention = C)]
        static extern int pcap_next_ex(IntPtr handle, out IntPtr header, out IntPtr data);
        [DllImport("wpcap.dll", CallingConvention = C)]
        static extern int pcap_sendpacket(IntPtr handle, byte[] data, int length);
        [DllImport("wpcap.dll", CallingConvention = C)]
        static extern IntPtr pcap_geterr(IntPtr handle);
        [DllImport("wpcap.dll", CallingConvention = C)]
        static extern void pcap_close(IntPtr handle);

        IntPtr handle;
        EventWaitHandle available;
        static IntPtr library;
        public static string LibraryPath
        {
            get { return Path.Combine(Environment.SystemDirectory, "Npcap", "wpcap.dll"); }
        }
        public Npcap(Adapter adapter, string streamFilter = null)
        {
            if (library == IntPtr.Zero)
            {
                library = LoadLibraryEx(LibraryPath, IntPtr.Zero, 0x900);
                if (library == IntPtr.Zero) throw new IOException("无法加载 Npcap。请从 npcap.com 安装或修复 64 位 Npcap 驱动。");
            }
            var error = new StringBuilder(512);
            handle = pcap_open_live(@"\Device\NPF_" + adapter.Id, 2048, 0, streamFilter == null ? 30 : 2, error);
            if (handle == IntPtr.Zero) throw new IOException("无法打开网卡。请检查网线及 Npcap 访问权限。 " + error);
            try
            {
                if (pcap_setnonblock(handle, 1, error) != 0) throw new IOException(error.ToString());
                if (streamFilter != null && pcap_setmintocopy(handle, 1) == 0)
                {
                    var signal = pcap_getevent(handle);
                    if (signal != IntPtr.Zero && signal != new IntPtr(-1))
                    {
                        available = new EventWaitHandle(false, EventResetMode.ManualReset);
                        available.SafeWaitHandle = new Microsoft.Win32.SafeHandles.SafeWaitHandle(signal, false);
                    }
                }
                var filter = Marshal.AllocHGlobal(32);
                try
                {
                    const string rule = "arp or (udp and udp[12:4] = 0x3001f013) or (tcp and (src port 80 or src port 30000) and tcp[13] & 6 != 0)";
                    if (pcap_compile(handle, filter, streamFilter ?? rule, 1, uint.MaxValue) != 0) throw Error();
                    try { if (pcap_setfilter(handle, filter) != 0) throw Error(); }
                    finally { pcap_freecode(filter); }
                }
                finally { Marshal.FreeHGlobal(filter); }
            }
            catch { Dispose(); throw; }
        }
        IOException Error()
        {
            return new IOException("网卡收发失败。 " + Marshal.PtrToStringAnsi(pcap_geterr(handle)));
        }
        public void Send(byte[] packet)
        {
            if (pcap_sendpacket(handle, packet, packet.Length) != 0) throw Error();
        }
        public void Read(int milliseconds, Action<byte[]> receive)
        {
            var clock = Stopwatch.StartNew();
            while (clock.ElapsedMilliseconds < milliseconds)
            {
                IntPtr header, packet;
                int rc = pcap_next_ex(handle, out header, out packet);
                if (rc < 0) throw Error();
                if (rc == 0)
                {
                    if (available != null) available.WaitOne(12);
                    else Thread.Sleep(4);
                    continue;
                }
                int bytes = Marshal.ReadInt32(header, 8);
                if (bytes < 42 || bytes > 2048) continue;
                var b = new byte[bytes];
                Marshal.Copy(packet, b, 0, bytes);
                receive(b);
            }
        }
        public void Dispose()
        {
            if (available != null) available.Dispose();
            if (handle != IntPtr.Zero) pcap_close(handle);
            handle = IntPtr.Zero;
        }
    }

    internal class Session
    {
        readonly Adapter adapter;
        readonly ILink link;
        readonly Action<string> log;
        readonly Random random = new Random();
        readonly HashSet<uint> local;
        readonly Dictionary<uint, uint> sources = new Dictionary<uint, uint>();
        readonly Dictionary<uint, uint> hostSources = new Dictionary<uint, uint>();
        readonly Dictionary<uint, HashSet<string>> owners = new Dictionary<uint, HashSet<string>>();
        readonly Dictionary<string, Camera> cameras = new Dictionary<string, Camera>();
        readonly HashSet<int> ports = new HashSet<int>();
        Action<byte[]> onTcp;
        public bool Attempted { get; private set; }

        public Session(Adapter nic, ILink wire, IEnumerable<uint> localAddresses, Action<string> report)
        {
            adapter = nic;
            link = wire;
            local = new HashSet<uint>(localAddresses);
            log = report;
        }
        void Record(uint address, string mac)
        {
            if (!owners.ContainsKey(address)) owners[address] = new HashSet<string>();
            owners[address].Add(mac);
        }
        void Receive(byte[] b)
        {
            if (b.Length < 42 || Wire.Equal(b, 6, adapter.Mac)) return;
            if (Wire.Read16(b, 12) == 0x0806)
            {
                if (Wire.Read16(b, 16) != 0x0800 || b[18] != 6 || b[19] != 4) return;
                uint src = Wire.Read32(b, 28), target = Wire.Read32(b, 38);
                string owner = BitConverter.ToString(b, 22, 6);
                Record(src == 0 ? target : src, owner);
                if (src != 0 && Wire.Read16(b, 20) == 1 && (sources.ContainsValue(target) || hostSources.ContainsValue(target)) &&
                    !local.Contains(target) && !owners.ContainsKey(target) && (target >> 8) == (src >> 8))
                    link.Send(Wire.Arp(adapter.Mac, target, src, b.Skip(22).Take(6).ToArray()));
                return;
            }
            if (b[23] == 6) { if (onTcp != null) onTcp(b); return; }
            var c = Wire.Parse(b);
            if (c == null) return;
            int udp = 14 + (b[14] & 15) * 4;
            if (!ports.Contains(Wire.Read16(b, udp + 2)) && Wire.Read16(b, udp) != 60010) return;
            Record(c.Net.Address, c.Key);
            cameras[c.Key] = c;
        }
        void Read(int ms) { link.Read(ms, Receive); }
        void Probe(IEnumerable<uint> ips, uint source, int rounds, int ms)
        {
            for (int i = 0; i < rounds; i++)
            {
                foreach (uint ip in ips) link.Send(Wire.Arp(adapter.Mac, source, ip));
                Read(ms);
            }
        }
        // Reserve no Windows address. Only this session answers ARP for a probed, unused temporary source.
        void Prepare(IEnumerable<uint> subnets, params uint[] exclude)
        {
            var candidates = new Dictionary<uint, uint[]>();
            foreach (uint prefix in subnets.Distinct())
            {
                if (sources.ContainsKey(prefix)) continue;
                var existing = adapter.Addresses.FirstOrDefault(a => (a & 0xffffff00u) == prefix && !exclude.Contains(a));
                if (existing != 0) { sources[prefix] = existing; continue; }
                candidates[prefix] = new uint[] { 250, 249, 248, 247 }.Select(x => prefix + x)
                    .Where(x => !local.Contains(x) && !exclude.Contains(x)).ToArray();
            }
            if (candidates.Count == 0) return;
            Probe(candidates.Values.SelectMany(x => x), 0, 3, 330);
            foreach (var pair in candidates)
            {
                uint src = pair.Value.FirstOrDefault(x => !owners.ContainsKey(x));
                if (src == 0) throw new IOException(Ip.Text(pair.Key) + " 网段找不到可用的临时源地址。");
                sources[pair.Key] = src;
                log("临时源地址  " + Ip.Text(src));
            }
        }
        // For masks narrower than /24 the temporary source must be in the camera's actual subnet.
        void PrepareHost(uint address, uint mask, params uint[] exclude)
        {
            uint effective = mask | 0xffffff00u;
            uint network = address & effective;
            uint broadcast = network | ~effective;
            var configured = adapter.Addresses.FirstOrDefault(a => a > network && a < broadcast && !exclude.Contains(a));
            if (configured != 0) { hostSources[address] = configured; return; }
            uint reuse = hostSources.Values.FirstOrDefault(a => a > network && a < broadcast && !exclude.Contains(a));
            if (reuse != 0) { hostSources[address] = reuse; return; }
            var candidates = new List<uint>();
            uint start = Math.Min(broadcast - 1, (address & 0xffffff00u) + 250);
            if (start <= network) start = broadcast - 1;
            for (uint a = start; a > network && candidates.Count < 4; a--)
                if (!local.Contains(a) && !exclude.Contains(a)) candidates.Add(a);
            if (candidates.Count > 0) Probe(candidates, 0, 3, 330);
            uint free = candidates.FirstOrDefault(a => !owners.ContainsKey(a));
            if (free == 0) throw new IOException("相机子网缺少可用的临时源地址，请检查掩码或地址分配。");
            hostSources[address] = free;
            log("临时源地址  " + Ip.Text(free));
        }
        uint Source(uint target)
        {
            uint src;
            if (!hostSources.TryGetValue(target, out src)) src = sources[target & 0xffffff00u];
            if (owners.ContainsKey(src)) throw new IOException("源地址 " + Ip.Text(src) + " 有其他设备响应，请重新搜索。");
            return src;
        }
        void Query(uint source, Camera camera = null, uint address = uint.MaxValue)
        {
            int port = random.Next(50000, 63000);
            ports.Add(port);
            link.Send(Wire.Datagram(adapter.Mac, camera == null ? Wire.Broadcast : camera.Mac,
                source, address, port, Wire.Query()));
        }
        public Camera[] Search(uint[] subnets)
        {
            Prepare(subnets);
            var addresses = adapter.Addresses.Concat(sources.Values).Distinct().ToArray();
            if (addresses.Length == 0) throw new IOException("请输入要搜索的网段。");
            for (int round = 0; round < 2; ++round)
            {
                foreach (var src in addresses)
                {
                    if (owners.ContainsKey(src)) continue;
                    Query(src);
                    Read(120);
                }
                Read(750);
            }
            return cameras.Values.OrderBy(x => x.Net.Address).ToArray();
        }
        Camera Identify(Camera selected, uint address, int attempts)
        {
            cameras.Remove(selected.Key);
            for (int i = 0; i < attempts; i++)
            {
                uint source = Source(address);
                link.Send(Wire.Arp(adapter.Mac, source, address));
                Read(80);
                Query(source, selected, address);
                Read(550);
                Camera reply;
                if (!cameras.TryGetValue(selected.Key, out reply) || reply.Net.Address != address) continue;
                if (!selected.Matches(reply)) throw new IOException("型号或序列号有变化，需重新搜索。");
                return reply;
            }
            return null;
        }
        void EnsureFree(uint address)
        {
            if (local.Contains(address)) throw new IOException("目标地址已由本机使用。");
            if (owners.ContainsKey(address)) throw new IOException("目标地址有设备响应，已停止。MAC  " + string.Join("、", owners[address]));
        }
        public uint PrepareViewer(Camera camera)
        {
            uint address = camera.Net.Address;
            if (!camera.Supported || local.Contains(address)) throw new IOException("请核对相机型号和地址。");
            uint hosts = ~camera.Net.Mask;
            if (!Ip.Host(address) || camera.Net.Mask == 0 || (hosts & (hosts + 1)) != 0 ||
                (address & hosts) == 0 || (address & hosts) == hosts)
                throw new IOException("相机地址或掩码无效，需先核对网络参数。");
            uint mask = camera.Net.Mask | 0xffffff00u;
            uint network = address & mask, broadcast = network | ~mask;
            if (broadcast - network < 3) throw new IOException("子网没有可用主机地址。");
            var candidates = new List<uint>();
            for (uint n = broadcast - 1; n > network && candidates.Count < 8; n--)
                if (n != address && n != camera.Net.Gateway && !local.Contains(n) && (n & 255) < 247)
                    candidates.Add(n);
            if (candidates.Count == 0)
                for (uint n = broadcast - 1; n > network; n--)
                    if (n != address && n != camera.Net.Gateway && !local.Contains(n)) candidates.Add(n);
            Probe(candidates, 0, 3, 300);
            uint source = candidates.FirstOrDefault(n => !owners.ContainsKey(n));
            if (source == 0) throw new IOException("找不到未占用的调试源地址。");
            hostSources[address] = source;
            var found = Identify(camera, address, 2);
            if (found == null || !found.Net.Same(camera.Net) || owners[address].Count != 1)
                throw new IOException("相机身份或网络配置有变化，请重新搜索。");
            return Source(address);
        }
        public Camera Change(Camera selected, Settings target)
        {
            if (Attempted) throw new InvalidOperationException("已发送过改址请求，请重新搜索。");
            target.Validate();
            uint old = selected.Net.Address, next = target.Address;
            if (next == old) throw new ArgumentException("新 IP 和当前 IP 相同。");
            if (!selected.Supported) throw new IOException("仅支持序列号完整的 G300 或 G300_2。");
            if (local.Contains(old)) throw new IOException("原 IP 与本机地址冲突。");
            EnsureFree(next);
            PrepareHost(old, selected.Net.Mask, old, next, selected.Net.Gateway, target.Gateway);
            PrepareHost(next, target.Mask, old, next, selected.Net.Gateway, target.Gateway);
            log("检查目标地址占用情况  " + Ip.Text(next));
            Probe(new[] { next }, 0, 3, 320);
            EnsureFree(next);
            Probe(new[] { next }, Source(next), 3, 350);
            EnsureFree(next);
            log("核对相机 MAC、序列号和原网络参数");
            var current = Identify(selected, old, 3);
            if (current == null || !current.Net.Same(selected.Net))
                throw new IOException("相机未响应或原设置已变化，请重新搜索。");
            if (owners[old].Count != 1) throw new IOException("原地址有多个 MAC 响应，请先排除 IP 冲突。");
            EnsureFree(next);
            var frame = Wire.Datagram(adapter.Mac, selected.Mac, Source(old), old,
                random.Next(50000, 63000), Wire.Update(selected, target));
            Attempted = true;
            link.Send(frame);
            log("已向所选 MAC 单播一次改址请求，正在新地址复查");
            Read(1300);
            var result = Identify(selected, next, 15);
            if (result == null)
            {
                var prior = Identify(selected, old, 2);
                throw new IOException(prior == null ? "新旧地址都没有确认回复。请等待相机启动后重新搜索。"
                    : "相机仍在原地址响应。请检查设备权限或使用厂商客户端。");
            }
            if (owners[next].Count != 1) throw new IOException("新地址上发现多个 MAC，请立即检查地址冲突。");
            if (!result.Net.Same(target)) throw new IOException("IP 已变化，回读的网络参数与预期不同。\r\n" + result.Net.Describe());
            log("回读一致  " + result.Key + "    " + result.Serial + "    " + Ip.Text(result.Net.Address));
            return result;
        }

        public string Diagnose(uint ip)
        {
            if (!Ip.Host(ip) || local.Contains(ip)) throw new ArgumentException("请输入设备的 IPv4 地址。");
            Prepare(new[] { ip & 0xffffff00u }, ip);
            uint src = Source(ip);
            Probe(new[] { ip }, src, 3, 340);
            if (!owners.ContainsKey(ip)) return Ip.Text(ip) + " 无 ARP 响应。请检查供电、网线、VLAN 和实际 IP。";
            if (owners[ip].Count != 1) return "疑似 IP 冲突  " + string.Join("、", owners[ip]);
            var key = owners[ip].Single();
            var peer = key.Split('-').Select(x => Convert.ToByte(x, 16)).ToArray();
            var result = new Dictionary<int, string> { { 80, "无响应" }, { 30000, "无响应" } };
            uint seq = (uint)random.Next();
            int localPort = random.Next(50000, 63000);
            onTcp = b => {
                int tcp = 14 + (b[14] & 15) * 4;
                if (tcp < 34 || b.Length < tcp + 20 || !Wire.Equal(b, 6, peer) ||
                    Wire.Read32(b, 26) != ip || Wire.Read32(b, 30) != src ||
                    Wire.Read16(b, tcp + 2) != localPort || Wire.Read32(b, tcp + 8) != seq + 1) return;
                int port = Wire.Read16(b, tcp);
                if (!result.ContainsKey(port)) return;
                if ((b[tcp + 13] & 4) != 0) result[port] = "拒绝连接";
                else if ((b[tcp + 13] & 18) == 18)
                {
                    result[port] = "开放";
                    link.Send(Wire.Tcp(adapter.Mac, peer, src, ip, localPort, port, seq + 1, true));
                }
            };
            foreach (int port in result.Keys.ToArray()) link.Send(Wire.Tcp(adapter.Mac, peer, src, ip, localPort, port, seq, false));
            Read(1200);
            onTcp = null;
            return Ip.Text(ip) + "    " + key + "    网页 80 " + result[80] + "    SDK 30000 " + result[30000];
        }
    }
}
