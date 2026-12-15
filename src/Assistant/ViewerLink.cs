using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace G300
{
    internal sealed class ViewerLink : IDisposable
    {
        readonly Adapter adapter;
        readonly Camera camera;
        readonly uint source;
        readonly Process bridge = new Process();
        readonly ManualResetEventSlim ready = new ManualResetEventSlim();
        readonly Action<string> log;
        volatile bool stopping;
        string failure;
        Task receive, transmit;
        public readonly string Endpoint;
        public string Failure { get { return Volatile.Read(ref failure); } }

        public ViewerLink(Adapter nic, Camera c, uint ip, Action<string> report)
        {
            adapter = nic; camera = c; source = ip; log = report;
            Endpoint = "127.71." + c.Mac[4] + "." + (1 + c.Mac[5] % 253);
        }

        public void Start()
        {
            string exe = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "G300.Link.exe");
            bridge.StartInfo = new ProcessStartInfo(exe, Ip.Text(source) + " " + Ip.Text(camera.Net.Address) + " " + Endpoint)
            {
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardInput = true, RedirectStandardError = true
            };
            bridge.ErrorDataReceived += (s, e) => {
                if (stopping) return;
                string line = e.Data;
                if (line == null) { Fail("跨网段连接进程已结束。"); return; }
                if (line == "READY") ready.Set();
                else if (line.StartsWith("ERROR ")) Fail(line);
                else if (line.StartsWith("OPEN ")) log("相机已接受连接  " + line.Substring(5));
                else if (line.StartsWith("DIAL ")) log("通道连接失败  " + line.Substring(5));
                else if (line.StartsWith("CLOSED ")) log("通道关闭  端口 / 接收字节  " + line.Substring(7));
            };
            bridge.Start();
            bridge.BeginErrorReadLine();
            if (!ready.Wait(5000)) throw new IOException("连接进程启动超时。");
            if (failure != null) throw new IOException(failure);
            string filter = "arp or (ether src " + camera.Key.Replace('-', ':') + " and tcp and src host " +
                Ip.Text(camera.Net.Address) + " and dst host " + Ip.Text(source) + ")";
            var input = new Npcap(adapter, filter);
            receive = Task.Factory.StartNew(() => Pump(input), TaskCreationOptions.LongRunning);
            transmit = Task.Factory.StartNew(Transmit, TaskCreationOptions.LongRunning);
            log("跨网段调试  " + Ip.Text(source) + " → " + Ip.Text(camera.Net.Address));
        }
        void Fail(string message)
        {
            if (stopping) return;
            if (Interlocked.CompareExchange(ref failure, message, null) == null) ready.Set();
        }
        void Pump(Npcap input)
        {
            try
            {
                using (input)
                {
                    var output = bridge.StandardInput.BaseStream;
                    while (!stopping && failure == null)
                    {
                        input.Read(25, b => {
                            if (stopping || failure != null || Wire.Equal(b, 6, adapter.Mac)) return;
                            if (Wire.Read16(b, 12) == 0x0806)
                            {
                                uint claim = Wire.Read32(b, 28);
                                if (claim == source || (claim == camera.Net.Address && !Wire.Equal(b, 22, camera.Mac)))
                                {
                                    Fail("检测到地址冲突，请重新搜索。");
                                    return;
                                }
                                if (claim == camera.Net.Address && Wire.Read32(b, 38) == source && Wire.Read16(b, 20) == 1)
                                    input.Send(Wire.Arp(adapter.Mac, source, camera.Net.Address, camera.Mac));
                                return;
                            }
                            int size = Wire.Read16(b, 16);
                            if (size < 40 || size > 1500 || b.Length < size + 14 || !Wire.Equal(b, 0, adapter.Mac)) return;
                            Wire.Put16(b, 12, size);
                            output.Write(b, 12, size + 2);
                            output.Flush();
                        });
                    }
                }
            }
            catch (Exception e) { Fail(e.Message); }
        }
        static void ReadAll(Stream stream, byte[] buffer, int start, int count)
        {
            while (count > 0)
            {
                int n = stream.Read(buffer, start, count);
                if (n <= 0) throw new EndOfStreamException();
                start += n;
                count -= n;
            }
        }
        void Transmit()
        {
            try
            {
                using (var output = new Npcap(adapter, "ether proto 0xffff"))
                {
                    var stream = bridge.StandardOutput.BaseStream;
                    byte[] prefix = new byte[2];
                    while (!stopping && failure == null)
                    {
                        ReadAll(stream, prefix, 0, 2);
                        int size = Wire.Read16(prefix, 0);
                        if (size < 40 || size > 1500) throw new IOException("无效的相机数据包。");
                        var packet = new byte[size + 14];
                        ReadAll(stream, packet, 14, size);
                        if (packet[23] != 6 || Wire.Read32(packet, 26) != source ||
                            Wire.Read32(packet, 30) != camera.Net.Address) continue;
                        camera.Mac.CopyTo(packet, 0);
                        adapter.Mac.CopyTo(packet, 6);
                        Wire.Put16(packet, 12, 0x0800);
                        output.Send(packet);
                    }
                }
            }
            catch (Exception e) { Fail(e.Message); }
        }
        public void Dispose()
        {
            if (stopping) return;
            stopping = true;
            try { if (!bridge.HasExited) bridge.Kill(); }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
            if (receive != null && transmit != null) Task.WaitAll(new[] { receive, transmit }, 1800);
            bridge.Dispose();
        }
    }
}
