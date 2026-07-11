# Live NFO Editor 当前工作交接

> 更新日期：2026-07-11
> 当前活动阶段：阶段 5，WPF 用户界面（仅完成阶段切换，尚未开始实现）
> 规格入口：[PROJECT_SPEC.md](PROJECT_SPEC.md)

本文件只维护会频繁变化的工作状态、当前阶段清单和下一步边界。永久产品规则属于 `PROJECT_SPEC.md` 路由到的主题规范；继续开发前仍必须实际检查 Git 和工具链，不能只依赖这里的快照。

## 必读文件

开始阶段 5 实现前按顺序完整读取：

1. [PROJECT_SPEC.md](PROJECT_SPEC.md)
2. 本文件
3. [docs/spec/product.md](docs/spec/product.md)
4. [docs/spec/domain.md](docs/spec/domain.md)
5. [docs/spec/nfo.md](docs/spec/nfo.md)
6. [docs/spec/images-portability.md](docs/spec/images-portability.md)
7. [docs/spec/ui.md](docs/spec/ui.md)
8. [docs/spec/architecture.md](docs/spec/architecture.md)
9. [docs/spec/engineering.md](docs/spec/engineering.md)
10. [docs/spec/testing.md](docs/spec/testing.md)

只有阶段 5 的实际实现需要改变文件系统/NAS、发布或其他既有语义时，才按 `PROJECT_SPEC.md` 路由补读对应权威模块；不得为了界面接入复制或改写 Core/Infrastructure 已有业务规则。

## 仓库基线

- 开发分支：`dev`，跟踪 `origin/dev`；本快照必须在新对话中用 Git 重新核对。
- 2026-07-11 阶段 4E 归档前实际核对：`dev` 为 `9bc49ad feat: complete portable settings and window state`，`origin/dev` 为 `685825d docs: plan stage 4 infrastructure`，本地领先 4 个提交。
- 本轮已获用户明确授权归档 4E、提交并 push `dev`；阶段 4 完成提交的实际哈希和 push 后远程状态必须以本轮最终 Git 输出及下一对话复核为准，不能在该提交自身中预写哈希。
- `main` 与 `origin/main` 于 2026-07-11 实际核对均为 `fd938e4 build: scaffold Live NFO Editor solution`，不得修改、提交或 push `main`。
- 阶段 3 的最终提交为 `c2accbf feat: complete safe nfo saving`；阶段 4A、4B、4C、4D 的完成提交依次为 `20a5fa3`、`4cddad8`、`4d049a7`、`9bc49ad`。
- 阶段 3 与阶段 4A 至 4E 均已完成；阶段 4 的完整清单、测试验收、验证记录、即时非目标和仍未验证边界已归档到 [docs/spec/roadmap.md](docs/spec/roadmap.md)。阶段 5 尚未开始实现。
- 阶段 4E 归档前的未提交工作只包含阶段 4E 实现、测试和权威规范更新。工具私有目录 `.agents/`、`.codex/` 被忽略，不得修改、清理或提交。
- 最近实际核对工具链为 Git 2.54.0.windows.1、.NET SDK 10.0.100、Windows x64；`rg` 不可用，搜索使用 Git 或 PowerShell 的等价只读方式。

## 进入阶段 5 的验证基线

阶段 4E 的完整记录已归档到 [docs/spec/roadmap.md](docs/spec/roadmap.md)。阶段 4A 至 4D 的 NuGet/NU1900 历史均按发生顺序原样保留，没有改写、合并或删除失败记录。

- 阶段 4E 原样 locked restore 直接成功，没有触发新的 `NU1900`，没有使用离线或禁用审计兜底。
- `dotnet format --verify-no-changes` 通过；Release x64 构建为 0 警告、0 错误。
- Core 测试基线：326 项，全部为 Unit。
- Infrastructure 测试基线：554 项，其中 Unit 409 项、Integration 145 项、EndToEnd 0 项。
- 全解决方案基线：880 项，Unit 735 项、Integration 145 项、EndToEnd 0 项，0 失败、0 跳过。
- 默认开发运行通过 `Speed!=Slow` 排除唯一 100 次真实文件并发日志写入慢测，共运行 879 项；阶段验收与 CI 通过 `RunSlowTests=true` 运行全部 880 项。
- 阶段 4 的 DI 容器包含 31 个单例描述符并逐项实际解析。
- 当前自动化测试没有数据库；阶段 4 验收未启动完整 WPF 应用、真实 Explorer、真实 NAS 或任何真实用户文件。每项可变文件系统测试继续使用独立 GUID 临时根，进程级共享状态继续使用禁用并行的专用 collection 隔离。

## 阶段 5 当前状态

阶段 5 仅完成活动阶段切换，尚未实现、验证或勾选任何条目。本轮 4E 归档、提交和 push 不包含阶段 5 生产代码或测试。

## 阶段 5 权威清单

- [ ] 实现主工具栏、目录显示、状态栏和忙碌状态。
- [ ] 实现节目信息页。
- [ ] 实现分集信息页、DAY 分组和未分组列表。
- [ ] 实现图片预览、选择、替换和删除操作。
- [ ] 实现问题展示、冲突对话框、重建对话框和重新编号预览。
- [ ] 实现未保存修改保护与快捷键。
- [ ] 实现 Windows 深浅主题跟随和中文资源。
- [ ] 完成 DPI、键盘、长文本和窄窗口检查。

## 阶段 5 测试验收

- App 和 WPF 层只负责组合、生命周期、显示器/主题系统边界及 UI 交互；领域、NFO、图片、保存、设置和日志规则继续复用 Core/Infrastructure 服务，不放入 View、ViewModel 或 code-behind。
- 主窗口覆盖选择或重新打开演唱会目录、加载状态、忙碌/取消、状态栏反馈和可恢复错误；耗时工作不得阻塞 UI 线程，也不得并发触发相互冲突的操作。
- 节目信息和分集信息编辑准确投影既有会话；DAY 分组、未分组列表、自然顺序、编号冲突、重新编号预览和日期状态不得在 UI 层重新实现。
- 图片预览、选择、替换、删除和确认流程复用阶段 4A/4B 服务；UI 不持有可变解码对象，不自行判断图片格式、路径或提交安全。
- 问题、冲突、重建和重新编号对话框只显示结构化结果与允许的建议动作，不展示异常文本、凭据、正文、候选字节或不必要的绝对/NAS 路径。
- 用户显式保存时调用阶段 4E 统一编排；准确展示全部成功、无需写入、失败、冲突、取消、部分成功和未尝试项，并只允许符合最新批次结果的选择性重试及逐项明确强制覆盖。
- 未保存修改保护覆盖切换目录、重新加载、关闭窗口和其他会丢弃编辑的导航；不得引入自动保存、自动覆盖或备份。
- 设置接入覆盖最近目录、窗口位置/尺寸/状态、显示器工作区规整、损坏或不可写降级；不持久化主题，Windows 主题跟随和资源切换不得改变既有设置语义。
- 键盘导航、焦点顺序、快捷键、中文资源、长文本、窄窗口、缩放和 DPI 行为按 [ui.md](docs/spec/ui.md) 验证；控件文本不得被裁切、重叠或遮挡关键操作。
- ViewModel 与适配器逻辑使用确定性 Unit 测试；WPF 边界测试保持隔离，不使用真实用户数据、真实 Explorer、数据库或共享可变测试目录。
- 保留阶段 4 的 880 项全量行为覆盖以及既有 `TestType` / `Speed` 分类；新增测试按风险补齐，不以删除既有覆盖代替阶段 5 验收。
- 不读取、验证、哈希、记录、修改、移动、删除或重命名任何 `.mkv` / `.strm` 正文。

## 本阶段明确不做

- 不改变阶段 2 至 4 已确认的领域、NFO/XML、图片、统一保存、设置、日志、路径或文件提交语义；若实际实现确需改变，先补读并更新对应权威模块和测试。
- 不把业务规则复制到 App、View、ViewModel、对话框或 code-behind，不向界面公开 `XDocument`、候选字节、文件句柄或 WIC 可变对象。
- 不实现跨文件事务、回滚、自动保存、自动强制覆盖、NFO/图片备份、媒体改名或媒体正文处理。
- 不开始阶段 6 的真实 NAS/SMB、UNC、映射盘、故障注入或 Emby 人工验收。
- 不开始阶段 7 的 README 隐私声明、`portable.flag`、self-contained 发布、打包、签名、标签或 GitHub Release。
- 不引入数据库、WebView、Emby API、云服务、遥测、凭据存储或后台联网。
- 不创建或记录真实 NAS/UNC/映射盘路径、凭据、令牌、NFO/STRM 正文、用户图片或用户设置夹具。
- 不修改、提交或 push `main`；后续提交或 push 仍须用户明确授权。

## 完成与交接规则

阶段 5 实现与验证完成后：

1. 只勾选本文件中实际完成的阶段 5 条目，并记录实际测试数、自动化验证和已执行的人工 UI 检查。
2. 更新 `ui.md`、`architecture.md`、`engineering.md`、`testing.md` 及其他实际受影响的权威规范。
3. 未经用户明确要求，不归档阶段 5，不开始阶段 6。
4. 保持真实用户数据、真实 NAS/SMB、UNC、映射盘、Emby 和干净 Windows/便携发布环境准确标记为未验证，除非实际执行并记录。

最终验证依次运行：

```powershell
dotnet restore LiveNfoEditor.sln --configfile NuGet.Config --locked-mode --property:Platform=x64
dotnet format LiveNfoEditor.sln --verify-no-changes --no-restore
dotnet build LiveNfoEditor.sln --configuration Release --no-restore --property:Platform=x64
dotnet test LiveNfoEditor.sln --configuration Release --no-build --no-restore --property:Platform=x64 --property:RunSlowTests=true
```

如果原样 locked restore 因外部 NuGet 漏洞数据源产生 `NU1900`，先按环境权限规则在沙箱外原样重试。若仍不可达，保留原始失败证据，不修改 `NuGet.Config`、集中包版本或包锁文件；再使用相同配置、锁文件和本地缓存执行：

```powershell
dotnet restore LiveNfoEditor.sln --configfile NuGet.Config --locked-mode --property:Platform=x64 --ignore-failed-sources --property:NuGetAudit=false
```

随后重新执行格式、构建和测试，并明确区分在线审计失败与离线 locked restore 成功。

## 仍未验证

- 阶段 5 的完整 WPF 工作流、真实 Windows 主题切换、键盘/快捷键、中文资源、长文本、窄窗口和 DPI 行为。
- 真实便携目录中 `Data\settings.json`、`Data\Logs` 的创建、安全替换、并发行为、轮转、损坏恢复、目录打开和应用目录不可写降级提示。
- 真实用户设置从旧版本或损坏内容恢复后的体验，以及真实最近演唱会目录的存在、权限和故障状态。
- 真实 Windows 多显示器、负坐标、DPI 变化、显示器拔插和工作区变化后的窗口恢复行为。
- 真实 Windows 用户目录、UNC、映射盘和 NAS 路径上的设置、日志与错误脱敏行为，以及真实 Explorer 打开日志目录行为。
- 用户真实 JPG/JPEG/PNG 的内容识别、预览质量、图片替换/删除、安全写入、超大图片边界及与 NFO 的统一保存/部分成功/重试体验。
- 用户真实 NFO 和真实 Emby 往返行为，以及真实 STRM 与同名 NFO 的 Emby 关联。
- 真实 NAS/SMB、UNC、映射盘、断线、权限、锁定和外部修改场景。
- 干净 Windows 10 22H2、Windows 11 x64 和无预装 .NET 的便携发布环境。
