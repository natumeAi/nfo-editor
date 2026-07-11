# Live NFO Editor 当前工作交接

> 更新日期：2026-07-11
> 当前活动阶段：无；阶段 6 已由用户取消，阶段 7 尚未开始
> 规格入口：[PROJECT_SPEC.md](PROJECT_SPEC.md)

本文件只维护会频繁变化的工作状态、最近验证、即时非目标和下一步边界。已完成阶段的详细记录归档在 [docs/spec/roadmap.md](docs/spec/roadmap.md)；继续工作前仍必须实际检查 Git 和工具链，不能只依赖这里的快照。

## 必读文件

开始任何后续任务时：

1. 用 UTF-8 完整读取 [PROJECT_SPEC.md](PROJECT_SPEC.md)。
2. 用 UTF-8 完整读取本文件。
3. 根据用户明确任务和 `PROJECT_SPEC.md` 路由完整读取对应权威主题模块。
4. 当前没有活动实施阶段；阶段 6 不再执行，阶段 7 未获用户明确指示前不得移入本文件或开始实现。

## 仓库基线

- 开发分支：`dev`，跟踪 `origin/dev`；本快照必须在新对话中用 Git 重新核对。
- 2026-07-11 实际核对：`dev` 与 `origin/dev` 均为 `c05ca58 feat: complete wpf user interface`，本地与远程没有领先或落后提交。
- `main` 与 `origin/main` 于 2026-07-11 实际核对均为 `fd938e4 build: scaffold Live NFO Editor solution`，不得修改、提交或 push `main`。
- 阶段 3 的最终提交为 `c2accbf feat: complete safe nfo saving`；阶段 4A、4B、4C、4D、4E 的完成提交依次为 `20a5fa3`、`4cddad8`、`4d049a7`、`9bc49ad`、`5fdeaed`。
- 阶段 3、阶段 4A 至 4E 和阶段 5 均已完成；详细清单、测试验收、验证记录、明确未做和仍未验证边界已归档到 [docs/spec/roadmap.md](docs/spec/roadmap.md)。
- 2026-07-11 用户明确取消阶段 6 的真实 NAS/SMB、UNC、映射盘和 Emby 专项验收；当前未提交工作只更新该范围决定及受影响的权威规范，提交或 push 仍须另行授权。
- 工具私有目录 `.agents/`、`.codex/` 被忽略，不得修改、清理或提交。最近实际核对工具链为 Git 2.54.0.windows.1、.NET SDK 10.0.100、Windows x64；`rg` 不可用，搜索使用 Git 或 PowerShell 的等价只读方式。

## 最近验证

- 阶段 5 最终候选依次完成原样 locked restore、`dotnet format --verify-no-changes`、Release x64 build 和 `RunSlowTests=true` 全量测试。
- 受限环境中的首次原样 restore 因 NuGet 漏洞数据源不可达触发 `NU1900`；沙箱外使用完全相同命令重试后成功，未使用离线或禁用审计兜底，也未修改 `NuGet.Config`、集中包版本或既有锁文件。
- Release x64 构建为 0 警告、0 错误；Core 352 项 Unit、Infrastructure 554 项、App 60 项全部通过。
- 全解决方案 966 项通过，0 失败、0 跳过；Unit 810 项、Integration 155 项、EndToEnd 1 项。默认开发运行排除唯一 `Speed=Slow` 日志并发测试，共运行 965 项。
- 唯一 EndToEnd 实际创建并驱动完整 WPF 主窗口；本机在单显示器、150% DPI、浅色系统外观下目视检查 `1120x760` DIP 与最小 `760x480` DIP 窗口。完整证据与准确限制见路线图阶段 5 记录。

## 当前状态与下一步边界

- 用户只要求在本地目录中读取、编辑并安全保存 NFO；阶段 5 已交付该核心目标。
- 阶段 6 在开始前即被用户取消，不视为已完成，也不再构成 v0.1.0 或发布门槛。既有通用路径、文件错误、冲突检测和安全写入边界继续保护本地 NFO，但不代表 NAS/Emby 兼容声明。
- 阶段 7“打包、文档与 v0.1.0”只是下一候选阶段，尚未开始，仍需用户明确指示。
- 不修改、提交或 push `main`；不创建标签、GitHub Release 或发布产物。

## 仍未验证

- 100%、125%、200% DPI，真实 Windows 系统主题运行时切换，以及真实多显示器、负坐标、DPI 变化、显示器拔插和工作区变化后的窗口恢复行为。
- 真实便携目录中 `Data\settings.json`、`Data\Logs` 的创建、安全替换、并发行为、轮转、损坏恢复、目录打开和应用目录不可写降级提示。
- 真实用户设置从旧版本或损坏内容恢复后的体验，以及真实最近演唱会目录的存在、权限和故障状态。
- 用户真实 JPG/JPEG/PNG 的内容识别、预览质量、图片替换/删除、安全写入、超大图片边界及与 NFO 的统一保存/部分成功/重试体验。
- 真实用户 NFO、图片和设置未用于开发或自动化测试；这是隐私与证据边界，不是收集用户数据或外部产品兼容验收的要求。
- 干净 Windows 10 22H2、Windows 11 x64 和无预装 .NET 的便携发布环境。
