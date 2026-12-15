# Changelog · 更新记录

## v1.0.0

### Camera management · 设备管理

- Select a network adapter, search additional subnets and check a camera’s connectivity.
- Check for address conflicts, verify identity and read back IPv4 settings after a change.

支持选择网卡、附加搜索网段和诊断指定设备端口。改址前检查冲突并核对身份，写入后回读配置。

### Video and configuration · 视频与调试

- Switch live streams, enter full screen, capture images, record clips and reconnect.
- Host the vendor control in an x86 process and connect over a user-space TCP/IP stack.

支持切换主辅码流、全屏、抓图、录像和重连。独立 32 位进程加载厂商控件，借助用户态 TCP/IP 协议栈沿用电脑网络配置。

### Build and release · 构建与发布

- Build on Windows, verify Go modules and test with simulated devices.
- Package the desktop app, bridge and host with bilingual instructions and a SHA-256 checksum.

Windows 自动构建包含 Go 模块校验与模拟交换机测试。发布包提供三个程序、双语说明和配套校验值。
