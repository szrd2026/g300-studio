# Field guide · 现场操作与排障

## Discovery and address changes

Select the physical adapter and click **搜索相机**. The extra prefixes default to `192.168.0` and `192.168.1`. Enter up to 12 comma-separated /24 prefixes. Select the camera by model, MAC and serial number.

Close the viewer and panel. Compare the planned IP, mask, gateway and DNS against your address records. An offline device may miss the conflict check. Select **检查并修改**, review both configurations and confirm. The app sends one update and verifies the device identity and all four settings. If verification is inconclusive, wait for startup and search again at both addresses before taking further action.

## Video and troubleshooting

Double-click a camera to open the secondary stream. Select **高清 · 主码流** for the main stream. F11 toggles full screen and Esc exits it. Stop recording before switching streams or reconnecting. **打开目录** opens the G300 folder under Pictures. Open one viewer or panel at a time. Use the camera’s actual address for external services.

| Symptom | Check |
| --- | --- |
| Missing adapter | Cable, adapter state, Npcap installation and permissions |
| Empty results | Camera power, startup, subnet prefixes, VLANs and port isolation |
| Multiple devices at one address | Identify the physical device and resolve duplicate addresses first |
| Black video | [Runtime files](runtime.md), account permissions and session log for ports 30000, 40000 and 50000 |
| Browser cannot connect | The SDK bridge is application-specific. The browser uses Windows routes. |
| Port busy or session limit reached | Close other clients and retry |

**检测端口** checks ARP and TCP ports 80 and 30000 for the specified camera. Video requires additional connections.

## 中文说明

## 发现设备

选择接入相机网络的有线网卡。默认附加搜索网段为 `192.168.0` 和 `192.168.1`，也可输入其他前三段，用逗号分隔。每项代表一个 /24 搜索前缀，最多可添加 12 项。

搜索依赖设备响应厂商发现协议。程序会优先使用合适的现有网卡地址，必要时选择临时源地址。退出后无需恢复电脑 IP。选中设备后，诊断栏自动填入设备地址。也可手动输入已知 IP。相机已被改址时，按 MAC 和序列号核对设备，避免仅凭出厂地址判断。

## 更改设备地址

1. 关闭预览或官方调试窗口。选择目标相机，对照设备标签核对身份。
2. 填写新地址及子网掩码。跨网段时重新核对网关、DNS 和现场地址分配表。离线设备可能不会响应占用检查。
3. 点击 **检查并修改**，确认框会同时显示原配置和拟写入配置。提交后相机已有连接可能中断。
4. 程序重新核验设备、检查地址冲突，向所选 MAC 单播一次修改请求。新地址的身份和四项参数一致后才报告成功。
5. 若提示结果待确认，等待相机启动后重新搜索，核对原地址和新地址。先确认实际状态，再决定下一步。

官方控件内部的保存操作直接作用于设备。需要改址时优先使用主窗口，便于获得冲突检测和回读结果。

## 预览与调试

- 双击相机行进入预览。默认辅码流，点 **高清 · 主码流** 查看细节。切换后等待关键帧。双击画面或按 F11 切换全屏，Esc 退出。
- **抓图** 保存 JPG，**开始录像** 保存本地 AVI。切换码流或重连前先停止录像。点 **打开目录** 查看当前用户图片目录中的 G300 文件夹。
- 一次打开一个相机窗口。选择 **官方调试** 可使用厂商面板。顶部显示设备真实地址，`127.71.*.*` 只供本机转接使用。
- 设备、平台和推送服务应使用各自真实可达的地址。若在控件内执行重启或网络修改，关闭窗口并重新搜索。

## 故障排查

| 现象 | 建议核对 |
| --- | --- |
| 没有网卡或无法打开网卡 | 网线、适配器状态、Npcap 安装状态及权限 |
| 搜索不到设备 | 实际网段、相机电源、启动状态、VLAN 和端口隔离 |
| 检测到多个 MAC 响应同一 IP | 先排除重复地址，按标签和交换机端口确认设备 |
| 搜索正常，视频黑屏 | 核对厂商组件和登录权限，查看操作记录中 30000、40000、50000 的连接状态 |
| 能预览，浏览器无法打开 | 应用内部通道只服务选中设备的 SDK 连接，浏览器按 Windows 路由访问 |
| 端口冲突或连接数已满 | 关闭其他占用端口或设备会话的客户端，然后重试 |

**检测端口** 对指定设备检查 ARP 以及 TCP 80、30000 的响应。预览和调试需要额外的连接，单个端口可达只表明该服务有回应。
