# Security and privacy · 安全与数据处理

Use the tool only on devices and networks you administer. Keep management interfaces on trusted networks. The configuration protocol uses a fixed compatibility field. Access controls depend on the firmware and SDK.

The app shows adapter details, device identifiers and network settings. Copying the log puts these details on the clipboard. Credentials go to the SDK. The vendor control manages its own storage. Images and recordings under Pictures/G300 include the device address and time in filenames.

Report vulnerabilities privately through **Security → Report a vulnerability** when available. Otherwise request a private channel from the maintainer. Include the affected version, impact and sanitized reproduction steps. Remove credentials, addresses, serials, MACs, paths, license plates and faces from shared material.

## 适用范围

仅在获得管理授权的网络和设备上使用。程序通过 Npcap 访问二层网络，改址会对指定设备写入参数。不同固件的访问控制能力可能不同。协议中固定的兼容字段不能作为操作者身份证明。

请使用可信来源的厂商组件。相机管理网络中的通信保护取决于设备和 SDK。将管理接口限制在受控网络中，避免直接暴露到公网。

## 本地数据

| 数据 | 使用位置 |
| --- | --- |
| 网卡及设备标识 | 窗口、操作记录和设备身份复核 |
| IP、掩码、网关、DNS | 改址确认、冲突检查和结果回读 |
| 登录凭据 | 账号登录时直接交给 SDK。主程序不将密码写入操作记录或子进程参数 |
| 图片与录像 | 用户触发保存后写入图片目录的 G300 子目录，文件名包含设备地址与时间 |
| 剪贴板 | 点击「复制记录」会复制当前操作记录，可能包含设备标识和网络配置 |

厂商控件在独立进程中运行，其自身的记录和保存行为由厂商实现。共享问题报告时请将真实地址、序列号、MAC、用户名、文件路径、车牌和人脸替换或遮盖。建议用模拟数据复现。

## 安全问题报告

请通过维护者提供的私密渠道报告。若仓库启用了 GitHub 私密漏洞报告，可在 Security 页面选择 Report a vulnerability。若入口不可用，可先请求维护者提供私密联系方式，公开讨论仅说明需要联系。

报告中提供受影响版本、触发条件、可观察的影响和脱敏的复现步骤。请保留现场原始记录在本地，避免公开凭据、原始抓包或可识别个人的影像。
