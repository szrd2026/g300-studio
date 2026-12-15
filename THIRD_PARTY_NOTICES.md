# 第三方组件

## 编译依赖

Go 模块版本及校验和分别记录在 [go.mod](src/Bridge/go.mod) 和 [go.sum](src/Bridge/go.sum)。下表列出本项目使用的组件和随附许可文本。

| 组件 | 版本 | 用途 | 许可文本 |
| --- | --- | --- | --- |
| Go 标准库及运行时 | 以构建工具链为准 | 转接程序 | [Go](licenses/go.txt) |
| github.com/noisysockets/netstack | v0.9.0 | 用户态 TCP/IP 协议栈 | [Apache-2.0](licenses/netstack-0.9.0.txt) |
| github.com/google/btree | v1.1.2 | 间接依赖 | [Apache-2.0](licenses/btree-1.1.2.txt) |
| golang.org/x/sys | v0.19.0 | 间接依赖 | [BSD](licenses/x-sys-0.19.0.txt) |
| golang.org/x/time | v0.5.0 | 间接依赖 | [BSD](licenses/x-time-0.5.0.txt) |

## 本地运行依赖

Windows、.NET Framework、Visual C++ 运行库、Npcap、相机厂商 SDK、ActiveX 控件、语言包及相关原生库由各自供应方提供。请按相应使用条款另行安装或取得。仓库仅提供调用这些接口的项目源码和运行布局说明。

项目中使用的产品名称及商标归各自权利人所有。
