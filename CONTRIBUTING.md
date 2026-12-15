# Contributing · 贡献指南

Start with the [build guide](docs/build.md) and [security policy](SECURITY.md). Keep changes focused and compatible with the .NET Framework compiler. Format Go code with `gofmt`. Run `Build.cmd test` and `git diff --cached --check` before submitting.

Describe the use case, compatibility impact, simulated checks and any hardware tests. For changes that write settings, explain the failure behavior. Use simulated devices and sample addresses in examples. Keep vendor files, credentials and captured data on your own machine.

提交改动前，请先阅读[构建说明](docs/build.md)和[数据处理说明](SECURITY.md)。

## 本地开发

1. 从 main 创建用途明确的短分支，每次提交聚焦一个问题。
2. 保持 C# 源码与项目的 .NET Framework 编译器兼容。Go 代码使用 `gofmt` 格式化。
3. 执行 `Build.cmd test`。涉及发现、身份核验、冲突检查和单次写入的改动，应在模拟交换机中验证成功路径和失败路径。
4. 通过 `git diff --cached --check` 和暂存文件清单检查提交范围。文档示例采用保留示例网段、虚构序列号和本地管理 MAC。

## 提交变更

标题说明变更目的。拉取请求中描述使用场景、验证方法及兼容性影响。实机验证需标明测试边界，涉及设备写入时说明失败后的行为。

需要更新主界面截图时，执行 `dist\Checks.exe preview docs\main-window.png`，检查画面只含模拟数据后再提交。厂商组件、本机配置和采集文件保留在本地。
