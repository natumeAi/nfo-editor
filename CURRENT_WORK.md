# Live NFO Editor 当前工作交接

> 更新日期：2026-07-11
> 当前活动阶段：阶段 4D，设置与窗口状态
> 规格入口：[PROJECT_SPEC.md](PROJECT_SPEC.md)

本文件只维护会频繁变化的工作状态、当前阶段清单和下一步边界。永久产品规则属于 `PROJECT_SPEC.md` 路由到的主题规范；继续开发前仍必须实际检查 Git 和工具链，不能只依赖这里的快照。

## 必读文件

开始阶段 4D 前按顺序完整读取：

1. [PROJECT_SPEC.md](PROJECT_SPEC.md)
2. 本文件
3. [docs/spec/roadmap.md](docs/spec/roadmap.md)
4. [docs/spec/images-portability.md](docs/spec/images-portability.md)
5. [docs/spec/filesystem-nas.md](docs/spec/filesystem-nas.md)
6. [docs/spec/engineering.md](docs/spec/engineering.md)
7. [docs/spec/testing.md](docs/spec/testing.md)

阶段 4D 不需要加载 NFO、领域、UI、架构或发布模块。任务如果明确跨越边界，再按 `PROJECT_SPEC.md` 的路由表补读对应权威模块。

## 仓库基线

- 开发分支：`dev`，跟踪 `origin/dev`。
- 待核对最新提交：`4d049a7 feat: complete portable paths and privacy logging`；具体哈希以实际 `git log` 为准。
- 待核对远程快照：`origin/dev` 为 `685825d docs: plan stage 4 infrastructure`，本地 `dev` 领先 3 个提交；新对话必须实际核对，不得擅自 push。
- `main` 与 `origin/main` 必须保持在 `fd938e4 build: scaffold Live NFO Editor solution`，不得修改、提交或 push `main`。
- 阶段 3 的最终提交为 `c2accbf feat: complete safe nfo saving`；阶段 4A、4B、4C 的完成提交依次为 `20a5fa3`、`4cddad8`、`4d049a7`。
- 阶段 3、4A、4B 和 4C 已完成；阶段 4D 是当前活动阶段，4E 尚未开始。
- 2026-07-11 阶段切换检查时没有已跟踪文件修改；存在未跟踪的工具私有目录 `.agents/`、`.codex/`，不得修改、清理或提交。

## 进入阶段 4D 的验证基线

阶段 4C 的完整清单、初次 655 项验证、测试治理后的 730 项验证、NuGet/NU1900 历史和仍未验证边界已归档到 [docs/spec/roadmap.md](docs/spec/roadmap.md)，不得在本阶段改写或合并失败记录。

- Core 测试基线：280 项，全部为 Unit。
- Infrastructure 测试基线：450 项，其中 Unit 313 项、Integration 137 项、EndToEnd 0 项。
- 全解决方案基线：730 项，Unit 593 项、Integration 137 项、EndToEnd 0 项。
- 默认开发运行通过 `Speed!=Slow` 排除唯一 100 次真实文件并发日志写入慢测，共运行 729 项；阶段验收与 CI 通过 `RunSlowTests=true` 运行全部 730 项。
- 当前自动化测试没有数据库，不启动完整 WPF 应用或 Explorer；每项可变文件系统测试继续使用独立 GUID 临时根，进程级共享状态继续使用禁用并行的专用 collection 隔离。

## 阶段 4D 最近验证

阶段 4D 于 2026-07-11 完成实现、本地验证和测试验收，仍保留为当前活动阶段且未归档：

- 原样 locked restore 在沙箱内直接成功，所有项目均为最新；没有触发新的 `NU1900`，没有使用离线或禁用审计兜底，也没有修改 `NuGet.Config`、集中包版本或任何 `packages.lock.json`。阶段 4A 至 4C 的 NuGet/NU1900 历史仍在路线图中原样保留。
- `dotnet format --verify-no-changes`：通过。
- Release x64 构建：0 警告、0 错误。
- Core 测试：316 项通过，全部为 Unit。
- Infrastructure 测试：521 项通过，其中 Unit 379 项、Integration 142 项、EndToEnd 0 项。
- 全解决方案：837 项通过，0 失败、0 跳过；Unit 合计 695 项、Integration 合计 142 项、EndToEnd 0 项。阶段 4C 的 730 项全量行为覆盖全部保留，阶段 4D 新增 107 项。
- 默认开发运行继续只排除原有唯一 `Speed=Slow` 日志并发测试，共运行 836 项；阶段验收使用 `RunSlowTests=true` 显式运行全部 837 项。
- 自动化测试使用人工内存值、可观察替身和逐测试 GUID 临时目录；没有数据库，没有启动完整 WPF 应用、真实显示器枚举或 Explorer，也没有读取任何 `.mkv` / `.strm` 正文。

## 阶段 4D 权威清单

- [x] 定义带版本的设置模型，保存最近演唱会目录、窗口位置、尺寸和状态；主题继续跟随 Windows，模型与 JSON 均不持久化主题值。
- [x] 使用 `System.Text.Json` 和结构化路径 API 加载及安全写入固定的 `Data\settings.json`；设置缺失使用默认值，损坏或不兼容 JSON 恢复默认、产生脱敏警告且不阻止启动。
- [x] 便携 `Data` 不可写时只使用进程内设置，不向 `%LocalAppData%`、注册表、当前工作目录、系统临时目录或其他持久位置降级；写入失败返回结构化状态并保留当前内存值。
- [x] 将窗口位置规整为调用方提供的显示器工作区，保证窗口可见且不恢复为最小化；Core/Infrastructure 只处理中立几何数据，实际显示器枚举和 WPF 生命周期接入属于阶段 5。
- [x] 最近目录不存在或不可访问时不阻止启动，保留当前设置值并返回结构化状态，供后续 UI 提示、重试或重新选择。
- [x] 注册并测试阶段 4C 的路径、日志服务以及新增设置服务；覆盖默认值、往返、未知字段、版本、损坏 JSON、不可写、窗口越界/显示器变化和并发保存。

### 阶段 4D 测试验收

- 设置契约位于 Core，使用不可变或防御性复制的值对象；不引用 WPF、Infrastructure、注册表、环境变量、真实文件系统或 `System.Text.Json` 类型。
- 设置模型包含明确的当前 schema 版本、可空最近演唱会目录、中立窗口矩形和窗口状态；默认值稳定，不包含主题字段，最小化状态不得作为恢复结果。
- 设置加载明确区分缺失、已加载、损坏、版本不支持、读取失败和取消；除成功加载外均返回可用的进程内设置，损坏/不兼容内容不得导致未处理异常或阻止启动。
- JSON 使用 `System.Text.Json` 的明确 DTO 和选项；已知字段往返稳定，未知字段忽略，缺失可选字段使用默认值，无效数值、枚举、类型、根值和尾随内容被结构化拒绝。
- 设置文件操作使用独立于 NFO、图片、日志和媒体的窄边界，只能处理固定 `Data\settings.json` 及同目录、应用专属的设置临时文件；不得接受调用方任意路径。
- 安全写入在 `Data` 下以 `CreateNew` 语义创建唯一临时文件，完整写入、异步刷新、落盘刷新并关闭后再提交；目标存在时无备份替换，目标不存在时不覆盖移动，不以删除目标降级，不遗留可确认由本次保存创建的临时文件。
- 同一进程内的加载与保存通过共享边界串行化；保存先在边界内更新当前内存值，并发保存不会产生截断 JSON、交错写入或文件状态与最后完成的内存状态分离，取消和逐阶段失败有稳定结果。
- 更新请求先更新进程内设置，再尝试持久化；目录创建、临时创建、写入、刷新、关闭、替换、移动或清理失败均保留最新内存值并返回结构化降级状态，不寻找第二持久位置。
- 设置损坏、版本不支持或持久化失败通过现有封闭日志契约写入脱敏警告；不得传入 JSON 正文、异常、原始设置路径、最近目录、凭据或任意自由消息。日志失败不能改变设置加载/保存结果。
- 最近目录状态至少区分未设置、可访问、不存在、不可访问和取消；探测只使用目录边界，不枚举目录、不打开 NFO/图片/媒体，也不读取 `.mkv` / `.strm` 正文。
- 窗口规整只接收中立矩形、状态和调用方提供的一个或多个工作区；覆盖空工作区、无效数值/尺寸、完全越界、部分可见、负坐标、显示器移除、工作区缩小和最大化恢复，结果保证可见且绝不为最小化。
- DI 测试覆盖路径、脱敏、日志写入、日志目录、设置文件边界、设置服务、最近目录探测和窗口规整服务的描述符、容器构建和实际解析。
- 可观察替身证明设置实现不访问 `%LocalAppData%`、注册表、当前工作目录、系统临时目录、网络、NFO/图片正文或任何 `.mkv` / `.strm` 媒体正文。
- 保留阶段 4C 的 730 项全量行为覆盖；新增测试继续使用 `TestType=Unit` / `Integration` / `EndToEnd` 与独立 `Speed=Slow` 分类，不引入数据库、完整应用启动或真实 Explorer。

## 本阶段明确不做

- 不把设置接入 App、View、ViewModel、`MainWindow`、对话框、code-behind、WPF 生命周期、真实显示器枚举或 Windows 主题事件；这些属于阶段 5。
- 不持久化主题值、主题覆盖或任何当前未确认的界面偏好；主题继续跟随 Windows。
- 不实现 NFO 与图片统一保存计划或统一批次编排；这些属于阶段 4E。
- 不修改 NFO、图片、媒体扫描或保存语义，不访问真实用户 NFO、图片、NAS 目录或媒体正文。
- 不向 `%LocalAppData%`、注册表、当前工作目录、系统临时目录、Windows Event Log 或其他位置保存设置。
- 不实际启动 Explorer，不启动完整 WPF 应用，不引入数据库、Host fixture 或共享可变测试目录。
- 不开始阶段 5、阶段 6、阶段 7、README 隐私声明、`portable.flag` 产物或发布工作。
- 不创建或记录真实用户设置、真实 NAS/UNC/映射盘路径、凭据、令牌、NFO/STRM 正文或用户图片夹具。
- 不读取、验证、哈希、记录、修改、移动、删除或重命名 `.mkv` / `.strm` 正文。
- 不创建提交或 push，除非用户明确要求。

## 完成与交接规则

阶段 4D 完成后：

1. 只勾选本文件中实际完成的 4D 条目，并记录实际测试数与验证结果。
2. 更新 `images-portability.md`、`filesystem-nas.md`、`engineering.md`、`testing.md` 及其他实际受影响的权威规范。
3. 不归档 4D，不开始 4E。
4. 保持真实便携目录、真实用户设置、真实 NAS/SMB、UNC、映射盘、真实多显示器和干净 Windows 环境准确标记为未验证。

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

- 真实便携目录中 `Data\settings.json` 的创建、安全替换、并发保存、损坏恢复和应用目录不可写降级提示。
- 真实用户设置从旧版本或损坏内容恢复后的体验，以及真实最近演唱会目录的存在、权限和故障状态。
- 真实 Windows 多显示器、负坐标、DPI 变化、显示器拔插和工作区变化后的窗口恢复行为。
- 真实 Windows 用户目录、UNC、映射盘和 NAS 路径上的设置、日志与错误脱敏行为。
- 用户真实 JPG/JPEG/PNG 的内容识别、预览质量、图片替换/删除、安全写入和超大图片边界。
- 用户真实 NFO 和真实 Emby 往返行为，以及真实 STRM 与同名 NFO 的 Emby 关联。
- 真实 NAS/SMB、UNC、映射盘和故障场景。
- 干净 Windows 10 22H2、Windows 11 x64 和无预装 .NET 的便携发布环境。
