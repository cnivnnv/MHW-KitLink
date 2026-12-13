# 从源码构建 KitLink

构建在 Windows x64 上完成。编译和默认测试不需要安装游戏、Steam、Stracker’s Loader 或提供个人存档。请在仓库根目录运行命令。

## 环境

| 工具 | 验证使用的版本及用途 |
| --- | --- |
| [PowerShell](https://github.com/PowerShell/PowerShell) | 7，运行构建脚本，命令为 `pwsh` |
| [Python](https://www.python.org/downloads/windows/) | 3.14，脚本使用 3.10 起提供的标准库功能，命令为 `python` |
| [.NET SDK x64](https://dotnet.microsoft.com/download/dotnet) | 11.0.101，编译目标为 .NET 8 Windows 自包含面板和 .NET Framework 检查器 |
| [Zig](https://ziglang.org/download/) | 0.14.1，使用 Windows x86_64 完整发行包，将含 `zig.exe` 和 `lib` 的目录加入 PATH |
| Windows 组件 | 安装检查器需要 .NET Framework 4.x，识图需要 [Visual C++ x64 运行库](https://learn.microsoft.com/zh-cn/cpp/windows/latest-supported-vc-redist)。识图测试会用到微软雅黑、Segoe UI 和 Yu Gothic 字体。 |

这些是开发环境要求。玩家运行本版无需单独安装 SDK、Python、Zig、SharpPluginLoader 或 .NET 11 桌面运行库。

## 构建和测试

```powershell
pwsh -NoProfile -File .\stracker\build.ps1 -Test -Package
```

脚本遇到依赖校验失败、编译失败或测试失败时会停止。仅编译可以去掉两个开关。建议用独立的 PowerShell 进程运行，临时环境变量随进程退出而释放。

1. [装备数据清单](tools/catalog.lock.json) 固定三个公开仓库的提交及 29 份 JSON 的 SHA-256。构建时从 GitHub 获取，生成 `src/Catalog.tsv`，再核对完整表的哈希。原始数据与生成表均不跟踪。
2. [OCR 获取脚本](tools/Fetch-Ocr.ps1) 从 ModelScope 获取 PP-OCRv5 移动版模型，从 GitHub 获取配套许可。模型和许可均校验 SHA-256。依赖缓存在 `dev/`。
3. .NET 从 NuGet 还原依赖。项目使用 ONNX Runtime 1.22.1 和 Windows x64 运行时 8.0.34。[运行文件清单](stracker/runtime.sha256) 固定 297 个非项目文件，结合新编译的 4 个面板文件生成插件与检查器使用的清单。升级运行库时请先核查来源、版本与许可，不要跳过校验。
4. Zig 构建原生插件。加上 `-Test` 后还会运行模拟游戏、组合栏重排、异常空栏隔离与只读保护、共用目录、装备箱、分享码、备份、界面、识图与安装路径测试。测试图片由程序生成，输出在 `dev/stracker/ocr-check/`。这些测试不包含真实游戏写入或存档恢复验收。
5. 加上 `-Package` 后，脚本只选择清单内的文件、插件和许可声明，分别生成完整版和精简版并逐项回读。精简版通过 `SelfContained=false` 单独发布，复用同一份面板 DLL 和 OCR 数据。面板有独立的 12 项文件清单，插件由该清单重新编译。两份插件都保留文件验证。

首次构建需要访问 GitHub、ModelScope 和 NuGet。后续可复用已校验的缓存。使用完整的本地 NuGet 包源时可以加上 `-NuGetSource <目录>`。在多套 SDK 共存的电脑上，先用 `dotnet --version` 和 `zig version` 核对实际选中的版本。

## 产物

| 文件 | 使用方法 |
| --- | --- |
| `dist/KitLink-0.4.0-beta6-完整版.zip` | 自带 .NET 8 桌面运行库 |
| `dist/KitLink-0.4.0-beta6-精简版.zip` | 依赖本机 .NET 8 桌面运行库 x64 |
| `dist/KitLink-Check.exe` | 核对本次构建的插件与面板文件，不能证明实际游戏兼容性 |
| `dist/先看这里.txt`、`LICENSE`、`SHA256SUMS.txt` | 使用说明、许可与文件校验值 |

先退出游戏和面板，将一份本体 ZIP 拖入狩技盒子，或解压后将 nativePC 合并到 MonsterHunterWorld.exe 所在目录。不要进入游戏里的 nativePC 再解压。切换版本前备份并移走原 KitLink，避免旧运行库残留。加载器请从[原作者页面](https://www.nexusmods.com/monsterhunterworld/mods/1982?tab=files)单独取得。不要把整个开发目录、面板测试目录、历史记录或个人游戏目录打包分发。再分发前请阅读[使用许可](LICENSE)和[第三方声明](src/vendor/SOURCES.md)。
