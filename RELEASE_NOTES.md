# G300 Studio v1.0.0

**Cross-subnet camera management for Windows · 芊熠 G300 跨网段相机助手**

## Highlights · 版本亮点

- Find cameras on the same Layer 2 network while keeping the PC’s IP address, DHCP and default gateway.
- Compare IPv4 settings, check for address conflicts and verify the selected camera after a single write.
- Switch between main and secondary streams, capture JPEGs, record AVI video and open the vendor panel with matching local components.

电脑和相机在同一二层网络时，可保留电脑的上网配置，跨网段搜索相机。修改地址时先核验设备、检查冲突，再单次写入并回读。配好厂商组件后，可切换主辅码流、抓图、录像和打开官方调试面板。

## Assets · 下载文件

| File / 文件 | Purpose / 用途 |
| --- | --- |
| `G300Studio-v1.0.0-win64.zip` | Windows x64 app, bridge, x86 host and guides / 主程序、转接程序、32 位宿主及使用说明 |
| `checksums.txt` | SHA-256 for the ZIP / 压缩包校验值 |

## Quick start · 快速开始

1. Use Windows 10/11 x64 with .NET Framework 4.8 and [Npcap](https://npcap.com/#download). Verify the ZIP and extract all files.
2. Run `G300.exe`, choose the wired adapter and click **搜索相机** (Search). Match the MAC and serial number before changing settings.
3. For video and vendor controls, follow `docs/runtime.md` and add your licensed x86 components to `Runtime/`.

在 Windows 10/11 x64 上准备 .NET Framework 4.8 和 Npcap。核对校验值，完整解压，运行 `G300.exe`，选择有线网卡并点击 **搜索相机**。修改前核对 MAC 和序列号。预览和官方调试需按包内 `docs/runtime.md` 另行放置获授权的 32 位厂商组件。

## Known limitations · 已知限制

The UI is in Simplified Chinese. The executables are unsigned. VLAN or switch port isolation can prevent discovery. Video and panel login were tested on G300_2 firmware 20.0.439. Firmware upgrades, talkback and batch operations require further testing.

软件为简体中文界面，程序尚未签名。VLAN 或端口隔离会影响发现。视频和控件登录已在 G300_2 固件 20.0.439 上验证。固件升级、对讲及批量操作仍需实机验证。

```powershell
Get-FileHash .\G300Studio-v1.0.0-win64.zip -Algorithm SHA256
```
