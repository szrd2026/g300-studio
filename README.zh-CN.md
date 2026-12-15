# G300 Studio · 芊熠 G300 相机助手

**电脑和相机接在同一二层网络时，即便 IPv4 网段不同，也能保留电脑的上网 IP、DHCP 和默认网关，完成相机搜索、改址与预览。**

![Windows](https://img.shields.io/badge/platform-Windows%2010%2F11%20x64-0078D4)
![.NET Framework](https://img.shields.io/badge/.NET%20Framework-4.8-512BD4)
[![Windows CI](https://github.com/szrd2026/g300-studio/actions/workflows/windows.yml/badge.svg?branch=main)](https://github.com/szrd2026/g300-studio/actions/workflows/windows.yml)
[![Release](https://img.shields.io/github/v/release/szrd2026/g300-studio)](https://github.com/szrd2026/g300-studio/releases/latest)

[English](README.md) · [下载](https://github.com/szrd2026/g300-studio/releases) · [版本说明](RELEASE_NOTES.md) · [更新记录](CHANGELOG.md)

## 功能

| 任务 | 使用方式 | 运行条件 |
| --- | --- | --- |
| 发现设备 | 选择有线网卡，搜索本机和附加网段，按 MAC、序列号核对设备 | Npcap |
| 调整 IPv4 配置 | 对照新旧参数，检查冲突，单次写入后回读验证 | Npcap，设备支持兼容的改址协议 |
| 诊断连接 | 检查指定设备的 ARP、网页和 SDK 服务响应 | Npcap |
| 实时预览 | 切换主辅码流、全屏、保存 JPG 和本地 AVI | Npcap 和配套 32 位厂商组件 |
| 官方调试 | 在独立窗口中打开实时视频、专家模式和数据查询 | 同上，具体菜单取决于固件与账号权限 |

## 界面

![相机助手主窗口，显示模拟网卡和一台示例相机](docs/main-window.png)

界面使用简体中文，截图中的网卡和相机数据均为模拟数据。

## 下载与安装

前往 **[Releases](https://github.com/szrd2026/g300-studio/releases)** 下载以下两个文件。

| 文件 | 用途 |
| --- | --- |
| `G300Studio-v1.0.0-win64.zip` | 主程序、网络转接程序、32 位控件宿主、指南及许可文本 |
| `checksums.txt` | 压缩包的 SHA-256 校验值 |

使用 Windows 10/11 x64、.NET Framework 4.8 和 [Npcap](https://npcap.com/#download)。程序尚未签名。用 PowerShell 计算校验值，与发布页和 `checksums.txt` 核对后完整解压。

```powershell
Get-FileHash .\G300Studio-v1.0.0-win64.zip -Algorithm SHA256
```

搜索、改址和诊断只需上述环境。预览及官方调试需从获授权的厂商安装目录准备配套的 x86 SDK、OCX、语言包和运行库，详见[组件清单](docs/runtime.md)。

## 快速开始

1. 启动 `G300.exe`，选择连接相机的物理网卡，点击 **搜索相机**。设备位于其他网段时，在附加网段中填写 IPv4 地址的前三段，例如 `192.0.2`。
2. 核对型号、MAC 和序列号。只发现一台时，程序会自动选中该行。点击 **检测端口** 查看连接情况。
3. 改址前关闭正在使用的相机窗口，核对 IP、掩码、网关和 DNS，点击 **检查并修改**。以设备回读结果确认修改是否成功。结果待确认时，先重新搜索设备。
4. 双击设备行进入预览，按 F11 切换全屏，或选中相机后点击 **官方调试**。

## 从源码构建

准备 Windows x64、.NET Framework 4.8 编译器及 Go 1.23.1 或更高版本。在项目根目录执行以下命令。

```powershell
.\Build.cmd test
.\dist\G300.exe
```

首次构建需要下载 Go 模块。自动测试使用模拟交换机，编译和测试均可离线使用本地依赖缓存。项目结构和 GitHub Actions 操作见[构建与发布](docs/build.md)。

## 通信方式

主程序通过 Npcap 收发二层报文，先检查候选临时地址是否有其他设备响应。预览和调试使用独立 TCP 协议栈，将本机回环连接转到选中的相机。关闭相机窗口后，程序释放会话。

```mermaid
flowchart LR
    UI["相机助手 · x64"] <-->|Npcap| Camera["G300 相机"]
    UI <-->|标准输入与输出| Link["独立 TCP 协议栈"]
    Link <-->|本机回环| Host["预览或调试窗口 · x86"]
```

## 常见问题

**程序能预览，为什么浏览器打不开？** 转接程序只为所选相机的 SDK 会话服务，浏览器仍按 Windows 路由访问。VLAN 和交换机端口隔离也会影响通信。

**哪些功能做过实机验证？** G300_2 固件 20.0.439 已验证搜索、预览、码流切换、重连、抓图、录像及官方控件登录。设备升级、外设联动、语音对讲、批量管理以及需要额外端口的功能仍需按设备验证。

**录像在哪里？** 在预览窗口点击 **打开目录**，可查看当前用户图片目录中的 G300 文件夹。更多细节见[现场操作与排障](docs/guide.md)。

## 授权与反馈

原创部分保留所有权利。详见[权利声明](LICENSE)、[第三方组件说明](THIRD_PARTY_NOTICES.md)、[数据处理说明](SECURITY.md)和[贡献指南](CONTRIBUTING.md)。
