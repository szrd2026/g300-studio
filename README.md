# G300 Studio

**Find a G300 camera, change its IPv4 settings and open live video while keeping your PC’s Internet connection on its usual IP address.**

![Windows](https://img.shields.io/badge/platform-Windows%2010%2F11%20x64-0078D4)
![.NET Framework](https://img.shields.io/badge/.NET%20Framework-4.8-512BD4)
[![Windows CI](https://github.com/szrd2026/g300-studio/actions/workflows/windows.yml/badge.svg?branch=main)](https://github.com/szrd2026/g300-studio/actions/workflows/windows.yml)
[![Release](https://img.shields.io/github/v/release/szrd2026/g300-studio)](https://github.com/szrd2026/g300-studio/releases/latest)

[Download](https://github.com/szrd2026/g300-studio/releases) · [中文说明](#中文说明) · [完整中文版](README.zh-CN.md) · [Release notes](RELEASE_NOTES.md)

## Features

- **Cross-subnet discovery** — select the Ethernet adapter and search for cameras on the same switch network, even when the PC and camera have different IPv4 prefixes.
- **Address changes** — compare the old and new settings, check for conflicts, verify the device identity, send one update and read back the result.
- **Diagnostics** — check the selected camera’s address resolution, web service and SDK connectivity.
- **Live view** — switch streams, go full screen, save a JPEG or record an AVI.
- **Vendor controls** — open the matching 32-bit configuration panel in a separate process. Video and panel features require the vendor runtime.

## Screenshot

![G300 Studio with a simulated Ethernet adapter and camera](docs/main-window.png)

The interface is in Simplified Chinese. The screenshot uses simulated device data.

## Download

Get the Windows package and checksum from **[Releases](https://github.com/szrd2026/g300-studio/releases)**.

| Asset | Purpose |
| --- | --- |
| `G300Studio-v1.0.0-win64.zip` | Desktop app, network bridge, 32-bit host, guides and licenses |
| `checksums.txt` | SHA-256 of the ZIP |

Use Windows 10/11 x64 with .NET Framework 4.8 and [Npcap](https://npcap.com/#download). The executables are unsigned. Compare the hash with the value on the release page before extracting the entire ZIP.

```powershell
Get-FileHash .\G300Studio-v1.0.0-win64.zip -Algorithm SHA256
```

For **live view and vendor controls**, supply the matching x86 SDK, OCX, language files and runtime libraries from your authorized installation. See the [runtime checklist](docs/runtime.md).

## Usage

1. Run `G300.exe`. Select the adapter connected to the camera and click **搜索相机** (Search). To add a subnet, enter its first three octets, such as `192.0.2`.
2. Match the model, MAC and serial number to the device label. Click **检测端口** (Check ports) to diagnose connectivity.
3. To change the camera address, close its viewer, enter the IPv4 address, mask, gateway and DNS, then click **检查并修改** (Check and apply). Review the confirmation and wait for readback. If the result is uncertain, search again before retrying.
4. Double-click the camera for **实时预览** (Live view), or choose **官方调试** (Vendor panel). Press F11 to toggle full screen in the viewer.

## Build from source

Use Windows x64, the .NET Framework 4.8 C# compiler and Go 1.23.1 or later. The first build downloads Go modules. The offline tests use a simulated switch.

```powershell
.\Build.cmd test
.\dist\G300.exe
```

| Path | Role |
| --- | --- |
| `src/Assistant` | WinForms UI, device discovery, address checks and session management |
| `src/Bridge` | User-space TCP/IP stack and loopback connections |
| `src/Console` | x86 player and registration-free ActiveX host |
| `tests/Checks.cs` | Simulated cameras and regression checks |

See [build and release instructions](docs/build.md) and the [changelog](CHANGELOG.md).

## How it works

A PC on `192.0.2.0/24` can communicate with a camera on `198.51.100.0/24` if they share a Layer 2 network. G300 Studio checks a temporary source address for conflicts and sends frames through Npcap. For video, the local bridge connects the SDK to the camera through a user-space TCP/IP stack. Windows keeps its IP, DHCP, routes and gateway.

```mermaid
flowchart LR
    UI["G300 Studio · x64"] <-->|Npcap| Camera["G300"]
    UI <-->|Pipes| Bridge["TCP/IP bridge"]
    Bridge <-->|Loopback| Host["Player or vendor panel · x86"]
```

## FAQ

**Why can the app see a camera that my browser cannot reach?** The bridge serves the selected camera’s SDK session. Your browser follows the Windows routing table. VLANs and isolated switch ports can also prevent discovery.

**Which devices have been tested?** G300_2 with firmware 20.0.439 was tested for discovery, live view, stream switching, reconnect, snapshots, recording and panel login. Firmware upgrades, accessories, talkback and batch operations need separate device testing.

**Where are recordings saved?** Open **打开目录** in the viewer to find the G300 folder under Pictures. See the [field guide](docs/guide.md) for troubleshooting.

## License

Original work © 2026 G300 Studio contributors. All rights reserved. [License](LICENSE) · [Third-party notices](THIRD_PARTY_NOTICES.md) · [Security](SECURITY.md) · [Contributing](CONTRIBUTING.md)

---

## 中文说明

**G300 Studio 是一款 Windows 芊熠 G300 相机助手。电脑与相机在同一二层网络时，可保留电脑上网 IP、DHCP 和默认网关，跨 IPv4 网段搜索、改址和预览。**

从 [Releases](https://github.com/szrd2026/g300-studio/releases) 下载 Windows 压缩包和 `checksums.txt`，核对 SHA-256 后完整解压。安装 Npcap，运行 `G300.exe`，选择有线网卡，点击 **搜索相机**。核对 MAC 和序列号后再修改地址。预览及官方调试需另行配置厂商组件。

[完整中文说明](README.zh-CN.md) · [组件清单](docs/runtime.md) · [现场排障](docs/guide.md) · [构建与发布](docs/build.md)
