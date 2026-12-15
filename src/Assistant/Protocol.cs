using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Collections.Generic;

namespace G300
{
    internal class Adapter
    {
        public string Id, Name;
        public byte[] Mac;
        public uint[] Addresses;
        public bool Preferred;

        public override string ToString()
        {
            return Name + "    " + (Addresses.Length == 0 ? "无 IPv4" : string.Join("  /  ", Addresses.Select(Ip.Text)));
        }

        public static Adapter[] List()
        {
            var result = new List<Adapter>();
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                var mac = nic.GetPhysicalAddress().GetAddressBytes();
                if (nic.OperationalStatus != OperationalStatus.Up || mac.Length != 6 ||
                    nic.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                    nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                var cfg = nic.GetIPProperties();
                result.Add(new Adapter {
                    Id = nic.Id, Name = nic.Name, Mac = mac,
                    Addresses = cfg.UnicastAddresses.Where(x => x.Address.AddressFamily == AddressFamily.InterNetwork)
                        .Select(x => Wire.Read32(x.Address.GetAddressBytes(), 0)).ToArray(),
                    Preferred = cfg.GatewayAddresses.Any(x => x.Address.AddressFamily == AddressFamily.InterNetwork)
                });
            }
            return result.OrderByDescending(x => x.Preferred).ThenBy(x => x.Name).ToArray();
        }
    }

    internal static class Ip
    {
        public static uint Parse(string input, string field = "IP 地址")
        {
            var parts = input.Trim().Split('.');
            uint result = 0;
            if (parts.Length != 4) throw new ArgumentException(field + " 应为四段十进制数字。");
            foreach (var p in parts)
            {
                if (p.Length < 1 || p.Length > 3 || (p.Length > 1 && p[0] == '0') ||
                    p.Any(c => c < '0' || c > '9') || int.Parse(p) > 255)
                    throw new ArgumentException(field + " 格式错误，请用 0 到 255 的数字，去掉前导零。");
                result = result * 256 + uint.Parse(p);
            }
            return result;
        }
        public static string Text(uint n)
        {
            return string.Format("{0}.{1}.{2}.{3}", n >> 24, (n >> 16) & 255, (n >> 8) & 255, n & 255);
        }
        public static bool Host(uint n)
        {
            return (n >> 24) > 0 && (n >> 24) < 224 && (n >> 24) != 127;
        }
        public static uint[] Segments(string input)
        {
            var result = new List<uint>();
            foreach (string part in input.Split(new[] { ',', '，', ' ', ';', '；', '\t' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var s = part.EndsWith("/24") ? part.Substring(0, part.Length - 3) : part;
                if (s.Count(c => c == '.') == 2) s += ".0";
                uint prefix = Parse(s, "搜索网段") & 0xffffff00u;
                if (!Host(prefix)) throw new ArgumentException("搜索网段无效。");
                if (!result.Contains(prefix)) result.Add(prefix);
            }
            if (result.Count > 12) throw new ArgumentException("一次最多搜索 12 个附加网段。");
            return result.ToArray();
        }
    }

    internal sealed class Settings
    {
        public uint Address, Mask, Gateway, Dns;
        public void Validate()
        {
            uint hosts = ~Mask;
            if (Mask == 0 || hosts < 3 || (hosts & (hosts + 1)) != 0)
                throw new ArgumentException("子网掩码必须连续，且至少留出两个主机地址。");
            if (!Ip.Host(Address) || (Address & hosts) == 0 || (Address & hosts) == hosts)
                throw new ArgumentException("请输入可用的主机地址，避开网络地址和广播地址。");
            if (Gateway != 0 && (!Ip.Host(Gateway) || (Address & Mask) != (Gateway & Mask) ||
                Gateway == Address || (Gateway & hosts) == 0 || (Gateway & hosts) == hosts))
                throw new ArgumentException("网关应在新 IP 所在子网内，且不能与新 IP 相同。无网关可填 0.0.0.0。");
            if (Dns != 0 && !Ip.Host(Dns)) throw new ArgumentException("DNS 地址无效。");
        }
        public bool Same(Settings other)
        {
            return Address == other.Address && Mask == other.Mask && Gateway == other.Gateway && Dns == other.Dns;
        }
        public string Describe()
        {
            return string.Format("IP  {0}      掩码  {1}\r\n网关  {2}      DNS  {3}",
                Ip.Text(Address), Ip.Text(Mask), Ip.Text(Gateway), Ip.Text(Dns));
        }
    }

    internal sealed class Camera
    {
        public string Model, Serial, Firmware;
        public byte[] Mac;
        public Settings Net;
        public string Key { get { return BitConverter.ToString(Mac); } }
        public bool Supported { get { return (Model == "G300_2" || Model == "G300") && Serial.Length != 0; } }
        public bool Matches(Camera c)
        {
            return c != null && c.Key == Key && c.Serial == Serial && c.Model == Model;
        }
    }

    // All wire integers use network byte order. Offsets below refer to the UDP data, not the Ethernet header.
    internal static class Wire
    {
        public static readonly byte[] Broadcast = Enumerable.Repeat((byte)255, 6).ToArray();
        public static ushort Read16(byte[] b, int offset)
        {
            return (ushort)((b[offset] << 8) | b[offset + 1]);
        }
        public static uint Read32(byte[] b, int offset)
        {
            return ((uint)Read16(b, offset) << 16) | Read16(b, offset + 2);
        }
        public static void Put16(byte[] b, int offset, int value)
        {
            b[offset] = (byte)(value >> 8);
            b[offset + 1] = (byte)value;
        }
        public static void Put32(byte[] b, int offset, uint value)
        {
            Put16(b, offset, (int)(value >> 16));
            Put16(b, offset + 2, (int)(value & 65535));
        }
        public static bool Equal(byte[] buffer, int offset, byte[] value)
        {
            for (int i = 0; i < value.Length; ++i)
                if (buffer[offset + i] != value[i]) return false;
            return true;
        }
        static string Field(byte[] b, int offset)
        {
            int length = 0;
            while (length < 64 && b[offset + length] != 0) length++;
            return Encoding.ASCII.GetString(b, offset, length).Trim();
        }
        public static Camera Parse(byte[] packet)
        {
            if (packet.Length < 618 || Read16(packet, 12) != 0x0800 || packet[23] != 17 ||
                packet[14] >> 4 != 4 || (Read16(packet, 20) & 0x3fff) != 0) return null;
            int header = (packet[14] & 15) * 4;
            int start = 14 + header + 8;
            if (header < 20 || packet.Length < start + 576 || Read16(packet, 16) != header + 584 ||
                Read16(packet, start - 4) != 584 || Read32(packet, start + 4) != 0x3001f013) return null;
            var address = Read32(packet, start + 532);
            var mac = packet.Skip(start + 568).Take(6).ToArray();
            if (!Ip.Host(address) || address != Read32(packet, 26) || !Equal(packet, 6, mac) ||
                (mac[0] & 1) != 0 || mac.All(x => x == 0)) return null;
            var model = Field(packet, start + 336);
            var serial = Field(packet, start + 400);
            if (model.Length == 0 || model.Any(char.IsControl) || serial.Any(char.IsControl)) return null;
            return new Camera {
                Model = model, Serial = serial, Firmware = Field(packet, start + 144), Mac = mac,
                Net = new Settings { Address = address, Mask = Read32(packet, start + 536),
                    Gateway = Read32(packet, start + 540), Dns = Read32(packet, start + 544) }
            };
        }
        public static byte[] Query()
        {
            var b = new byte[1440];
            Put32(b, 0, 2);
            Put32(b, 4, 0x2001f013);
            return b;
        }
        public static byte[] Update(Camera c, Settings target)
        {
            if (!c.Supported) throw new InvalidOperationException("该型号或序列号不符合写入条件。");
            target.Validate();
            var b = new byte[240];
            Put32(b, 4, 0x11025);
            Put32(b, 20, target.Address);
            Put32(b, 24, target.Mask);
            Put32(b, 28, target.Gateway);
            Put32(b, 32, target.Dns);
            // Fixed token used by this version of the vendor's ModifyDevIp helper.
            using (var md5 = MD5.Create()) md5.ComputeHash(Encoding.ASCII.GetBytes("admin")).CopyTo(b, 56);
            c.Mac.CopyTo(b, 72);
            return b;
        }
        public static byte[] Arp(byte[] from, uint source, uint target, byte[] replyTo = null)
        {
            var b = new byte[42];
            (replyTo ?? Broadcast).CopyTo(b, 0);
            from.CopyTo(b, 6);
            Put16(b, 12, 0x0806);
            Put16(b, 14, 1);
            Put16(b, 16, 0x0800);
            b[18] = 6; b[19] = 4;
            Put16(b, 20, replyTo == null ? 1 : 2);
            from.CopyTo(b, 22);
            Put32(b, 28, source);
            if (replyTo != null) replyTo.CopyTo(b, 32);
            Put32(b, 38, target);
            return b;
        }
        static int Checksum(byte[] b, int offset, int length, uint sum = 0)
        {
            for (int i = 0; i < length; i += 2) sum += Read16(b, offset + i);
            while ((sum >> 16) != 0) sum = (sum & 65535) + (sum >> 16);
            return (int)(~sum & 65535);
        }
        static byte[] Frame(byte[] from, byte[] to, uint source, uint target, byte protocol, int size)
        {
            var b = new byte[34 + size];
            to.CopyTo(b, 0); from.CopyTo(b, 6);
            Put16(b, 12, 0x0800);
            b[14] = 0x45;
            Put16(b, 16, 20 + size);
            b[22] = 64; b[23] = protocol;
            Put32(b, 26, source); Put32(b, 30, target);
            Put16(b, 24, Checksum(b, 14, 20));
            return b;
        }
        public static byte[] Datagram(byte[] from, byte[] to, uint source, uint target, int port, byte[] message)
        {
            var b = Frame(from, to, source, target, 17, message.Length + 8);
            Put16(b, 34, port); Put16(b, 36, 60010);
            Put16(b, 38, message.Length + 8);
            message.CopyTo(b, 42);
            return b;
        }
        public static byte[] Tcp(byte[] from, byte[] to, uint src, uint dst, int local, int port, uint seq, bool reset)
        {
            var b = Frame(from, to, src, dst, 6, 20);
            Put16(b, 34, local); Put16(b, 36, port); Put32(b, 38, seq);
            b[46] = 80; b[47] = (byte)(reset ? 4 : 2);
            Put16(b, 48, 16384);
            uint pseudo = (src >> 16) + (src & 65535) + (dst >> 16) + (dst & 65535) + 6 + 20;
            Put16(b, 50, Checksum(b, 34, 20, pseudo));
            return b;
        }
    }
}
