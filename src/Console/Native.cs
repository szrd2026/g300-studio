using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace G300
{
    internal sealed class CameraPanel : AxHost
    {
        public CameraPanel() : base("21DD5DD0-454D-4EDA-BF2F-F71C51317845") { }
        public dynamic ControlObject { get { return GetOcx(); } }
    }

    internal static class Sdk
    {
        const string Library = "NetSDK.dll";
        [DllImport(Library)] internal static extern int Net_Init();
        [DllImport(Library)] internal static extern void Net_UNinit();
        [DllImport(Library)] internal static extern int Net_SetSynTimePeriod(ushort seconds);
        [DllImport(Library)] internal static extern int Net_AddCamera(string ip);
        [DllImport(Library)] internal static extern int Net_DelCamera(int camera);
        [DllImport(Library)] internal static extern int Net_ConnCamera(int camera, ushort port, ushort timeout);
        [DllImport(Library)] internal static extern int Net_ConnCameraEx(int camera, ushort port, ushort timeout, string user, string password);
        [DllImport(Library)] internal static extern int Net_DisConnCamera(int camera);
        [DllImport(Library)] internal static extern int Net_StartVideo(int camera, int stream, IntPtr window);
        [DllImport(Library)] internal static extern int Net_StopVideo(int camera);
        [DllImport(Library)] internal static extern int Net_QueryConnState(int camera);
        [DllImport(Library)] internal static extern int Net_QueryVideoState(int camera);
        [DllImport(Library)] internal static extern int Net_SaveJpgFile(int camera, string file);
        [DllImport(Library)] internal static extern int Net_StartRecord(int camera, string path);
        [DllImport(Library)] internal static extern int Net_StopRecord(int camera);
    }
}
