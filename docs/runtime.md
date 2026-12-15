# Video and vendor controls · 配置预览与调试组件

Discovery, address changes and diagnostics require Npcap. To use live video and the vendor panel, add **32-bit Windows components** that match your camera firmware. The desktop app is x64 and the host is x86.

1. Obtain one compatible set from the vendor or an authorized installation. The tested combination was G300_2 firmware 20.0.439, OcxConfig 3.20.47 and NetSDK 3.2.4.8.
2. In the extracted package, place the files in `Runtime/` beside `G300.Console.exe`. For source builds, use `dist/Runtime/`. Keep the language folders and filenames shown below.
3. Check the x86 Visual C++ 2005 SP1 runtime and the dependencies supplied with your component set. The host activates the control through its application manifest.
4. Launch `G300.exe`, select the camera and test **实时预览** (Live view) before **官方调试** (Vendor panel). Use **账号登录** if prompted. The viewer and panel have independent login sessions.

If loading fails, check architecture, version, language files and x86 runtimes. For video issues, see the [field guide](guide.md).

## 中文说明

搜索、改址和网络诊断由主程序和 Npcap 提供。实时预览及官方调试还需要与固件配套的 **32 位 Windows 组件**。主程序为 x64，加载组件的进程为 x86。

## 准备文件

1. 从设备厂商或已获授权的安装目录取得同一版本的组件。已验证的组合为 OcxConfig 3.20.47、NetSDK 3.2.4.8 和 G300_2 固件 20.0.439。
2. 使用发布包时，将组件放入解压目录的 `Runtime\`。自行构建时，先运行 `Build.cmd`，再将组件放入 `dist\Runtime\`。保留已有的 `G300.Console.exe`。各文件名及语言目录层级应与原厂配套包一致。
3. 检查 Microsoft Visual C++ 2005 SP1 x86 运行库及配套组件依赖。程序通过清单在进程内激活控件，无需 IE 或手动注册 OCX。
4. 从主程序选中设备，先验证实时预览，再打开官方调试。

已验证版本的文件布局如下。不同版本的可选功能可能依赖其他文件。

```text
Runtime/
├── G300.Console.exe
├── OcxConfig.ocx
├── Config.ini
├── Languages/
│   ├── ChineseSimplified.ini
│   ├── ChineseTraditional.ini
│   ├── English.ini
│   └── Portuguese.ini
├── NetSDK.dll
├── CommModule.dll
├── DecodeSdk.dll
├── PlaySdk.dll
├── RtspRecvSdk.dll
├── DevSearchHelper.dll
├── DevSearchHelperBatch.dll
├── Log.dll
├── QRGenerator.dll
├── SpecialCode.dll
├── Talk.dll
├── ZlibHelper.dll
├── msvcp120.dll
└── msvcr120.dll
```

## 登录与兼容性

预览优先调用 SDK 的标准连接接口。若要求认证，选择 **账号登录**。官方调试可手动登录，或通过 **自动登录** 调用控件自带接口。两个窗口各自管理登录状态。

调试控件加载期间主窗口会显示等待时间。控件界面按至少 1366 × 768 布局，小屏幕可滚动。若控件退出后仍在释放资源，等待主窗口恢复可操作状态后再打开。

若提示加载失败，先核对进程位数、组件版本和语言文件，再检查 x86 运行库。若已连上设备却无法显示画面，参见[故障排查](guide.md)。
