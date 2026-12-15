# Build and release · 构建与发布

## Local build

Use Windows x64, .NET Framework 4.8 with the Framework64 compiler and Go 1.23.1 or later. Use PowerShell 7 for packaging. The first build requires access to Go modules. Hardware access requires Npcap. The build and simulated checks work without camera hardware.

```powershell
.\Build.cmd test
pwsh -NoProfile -File .\scripts\Package.ps1 -Tag v1.0.0
```

The packaging command runs the build and tests itself. Omit `-Tag` to preview the version in [RELEASE_NOTES.md](../RELEASE_NOTES.md). Outputs land in `artifacts/<tag>/`. The ZIP includes three programs and an explicit set of documentation, dependency metadata and license files. The hash in `checksums.txt` and `release.md` covers that exact ZIP. Separate builds can produce different hashes.

## GitHub Actions

| Event | Result |
| --- | --- |
| Pull request, push to `main` or manual run | Check Go formatting, compile, verify modules, run vet and simulated tests, package and verify every ZIP entry. Keep the build artifact for seven days. |
| Push a stable version tag | Run the same checks, verify the tag and its history, then publish from the verified artifact in a separate job. |

1. Update the version heading, bilingual notes and ZIP filenames in `RELEASE_NOTES.md`, both READMEs and this guide. Record the changes in `CHANGELOG.md`. Use `vMAJOR.MINOR.PATCH` with decimal components and no leading zeros.
2. Merge to `main` and review the successful Windows build. Download the Actions artifact and inspect `release.md`, the ZIP and `checksums.txt`.
3. From the reviewed commit, push only the intended tag. For example, run `git tag v1.0.0` and then `git push origin refs/tags/v1.0.0`. The tag must resolve to the built commit on `main`.
4. The publish job in `szrd2026/g300-studio` uses the repository token with `contents: write`. It checks the ZIP hash, creates a draft, uploads both assets and verifies their server digests before publishing. The build job has read access. Manual runs only preview a build.
5. On interruption, rerun the failed job from the same run. It can resume its own draft. A published release is skipped. Inspect any unrelated draft before retrying. If the artifact has expired, rerun all jobs. Use a new version for fixes to published files.

See the [Windows workflow](../.github/workflows/windows.yml) and [packaging script](../scripts/Package.ps1).

## 中文说明

## 开发环境

- Windows x64，安装 .NET Framework 4.8，系统目录中需有 Framework64 版 C# 编译器。
- Go 1.23.1 或更高版本，确保 `go` 可从命令行调用。持续集成使用 Go 1.26 系列。
- 实机操作需要 Npcap，按安装时设置的访问权限运行。模拟测试及编译无需驱动。

从仓库根目录执行。项目对 C# 源文件显式使用 UTF-8 编码。

| 命令 | 结果 |
| --- | --- |
| `.\Build.cmd` | 编译三个可执行文件 |
| `.\Build.cmd test` | 编译，校验 Go 模块，运行 go vet 和模拟测试 |
| `.\Build.cmd link` | 仅重新构建 TCP 转接程序 |
| `.\dist\Checks.exe preview docs\main-window.png` | 在 Windows 桌面环境下，以模拟数据重新生成主窗口示例图 |

## 输出目录

```text
dist/
├── G300.exe
├── G300.Link.exe
├── Checks.exe                 仅测试构建
└── Runtime/
    └── G300.Console.exe
```

从 `dist\G300.exe` 启动。构建脚本会保留已放入 Runtime 的本地组件。执行更新前先关闭占用这些文件的程序。准备运行目录时按[组件清单](runtime.md)检查依赖。

## 模块职责

| 路径 | 内容 |
| --- | --- |
| `src/Assistant` | x64 WinForms 主窗口、网卡、协议、身份核验及会话管理 |
| `src/Console` | x86 预览播放器、官方控件宿主和免注册清单 |
| `src/Bridge` | Go 用户态 TCP 协议栈、会话内端口转接 |
| `tests/Checks.cs` | 模拟交换机、离线断言、示例截图及可选的手动诊断入口 |

## 验证范围

默认测试在内存中运行，覆盖发现与去重、短报文、临时地址冲突、设备替换、子网边界、写入失败和回读不一致。测试要求每次已发出的修改只写入一次。退出码为 0 表示成功。

## 打包与自动发布

在 Windows 使用 PowerShell 7 执行 `pwsh -NoProfile -File .\scripts\Package.ps1 -Tag v1.0.0`。脚本自动编译、测试，按清单打包并逐项校验。省略 `-Tag` 可直接预演版本说明中的版本。输出位于 `artifacts/<标签>/`。

1. 更新版本说明首行、双语内容、两份 README 和本文的文件名，在更新记录中登记变更。
2. 拉取请求、推送 main 或手动触发均执行只读构建，产物保留 7 天。在 Actions 下载并核对发布文案、压缩包和校验值。
3. 在已审核的 main 提交上创建正式版本标签，例如 `git tag v1.0.0`，再执行 `git push origin refs/tags/v1.0.0`。只有正式标签推送能触发发布。
4. 独立发布任务复核标签、提交和 ZIP，创建草稿，上传附件，核对两份附件的服务端 SHA-256 后公开发布。发布页校验值以当次构建为准。
5. 中断时在原运行记录中重新运行失败任务，可继续该次草稿。产物已过期时重新运行全部任务。若发现其他草稿，先核对来源。已发布的版本会跳过，后续修复使用新版本。
