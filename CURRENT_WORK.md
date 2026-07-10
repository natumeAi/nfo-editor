# Live NFO Editor 当前工作交接

> 更新日期：2026-07-10
> 当前活动阶段：阶段 4C，便携路径、隐私日志与降级
> 规格入口：[PROJECT_SPEC.md](PROJECT_SPEC.md)

本文件只维护会频繁变化的工作状态、当前阶段清单和下一步边界。永久产品规则属于 `PROJECT_SPEC.md` 路由到的主题规范；继续开发前仍必须实际检查 Git 和工具链，不能只依赖这里的快照。

## 必读文件

开始阶段 4C 前按顺序完整读取：

1. [PROJECT_SPEC.md](PROJECT_SPEC.md)
2. 本文件
3. [docs/spec/roadmap.md](docs/spec/roadmap.md)
4. [docs/spec/images-portability.md](docs/spec/images-portability.md)
5. [docs/spec/filesystem-nas.md](docs/spec/filesystem-nas.md)
6. [docs/spec/engineering.md](docs/spec/engineering.md)
7. [docs/spec/testing.md](docs/spec/testing.md)

阶段 4C 不需要加载 NFO、领域、UI、架构或发布模块。任务如果明确跨越边界，再按 `PROJECT_SPEC.md` 的路由表补读对应权威模块。

## 仓库基线

- 开发分支：`dev`，跟踪 `origin/dev`。
- 待核对最新提交：`4cddad8 feat: complete safe image saving`；具体哈希以实际 `git log` 为准。
- 待核对远程快照：`origin/dev` 预计仍为 `685825d docs: plan stage 4 infrastructure`，本地 `dev` 预计领先 2 个提交；新对话必须实际核对，不得擅自 push。
- `main` 与 `origin/main` 必须保持在 `fd938e4 build: scaffold Live NFO Editor solution`，不得修改、提交或 push `main`。
- 阶段 3 的最终提交为 `c2accbf feat: complete safe nfo saving`；阶段 4A 的完成提交为 `20a5fa3 feat: complete image inspection and preview`；阶段 4B 的完成提交为 `4cddad8`。
- 阶段 3、4A 和 4B 已完成；阶段 4C 实现与本地验证已完成但仍保留为当前活动阶段，4D 和 4E 尚未开始。

## 最近验证

阶段 4B 于 2026-07-10 完成实现、本地验证并归档到 [docs/spec/roadmap.md](docs/spec/roadmap.md)：

- 原样 locked restore 在沙箱内因 NuGet 漏洞数据源 `https://api.nuget.org/v3/index.json` 不可达产生 `NU1900`；按环境规则在沙箱外使用完全相同命令重试后成功，五个项目均按现有锁文件还原，因此该轮没有使用禁用审计的离线兜底。
- 没有修改 `NuGet.Config`、集中包版本或任何 `packages.lock.json`；阶段 4A 在沙箱内外在线审计失败、随后完成离线 locked restore 的历史记录仍在路线图中如实保留。
- `dotnet format --verify-no-changes`：通过。
- Release x64 构建：0 警告、0 错误。
- Core 测试：202 项通过。
- Infrastructure 测试：322 项通过。
- 全解决方案：524 项通过，0 失败、0 跳过；阶段 4A 完成时的 428 项测试全部保留，阶段 4B 新增 96 项。

阶段 4C 于 2026-07-10 完成实现和本地验证，仍保留为当前活动阶段且尚未归档：

- 本轮首次原样 locked restore 在沙箱内因 NuGet 漏洞数据源 `https://api.nuget.org/v3/index.json` 不可达产生 `NU1900`；按环境规则在沙箱外使用完全相同命令重试后成功。最终边缘修复完成后，最终代码状态再次在沙箱内执行原样 locked restore 亦成功，五个项目均按现有锁文件还原；本轮没有使用禁用审计的离线兜底。
- 没有修改 `NuGet.Config`、集中包版本或任何 `packages.lock.json`；阶段 4A 和阶段 4B 的历史 NuGet 验证记录仍在本文件和路线图中如实保留。
- `dotnet format --verify-no-changes`：通过。
- Release x64 构建：0 警告、0 错误。
- Core 测试：252 项通过。
- Infrastructure 测试：403 项通过。
- 全解决方案：655 项通过，0 失败、0 跳过；阶段 4B 完成时的 524 项测试全部保留，阶段 4C 新增 131 项。

本轮测试治理于 2026-07-10 完成并在当前阶段 4C 代码状态上复验；上述 655 项仍是阶段 4C 初次完成时的历史记录：

- 原样 locked restore 在沙箱内直接成功，所有项目均为最新；没有触发新的 `NU1900`，也没有使用离线或禁用审计兜底。阶段 4A、4B 和 4C 初次验证的 NuGet 历史记录均原样保留。
- `dotnet format --verify-no-changes`：通过。
- Release x64 构建：0 警告、0 错误。
- 删除 3 个经逐项审计确认的重复 case；相似 Facts 改为 Theory，复合场景拆成 78 个可独立发现的数据行。测试方法从 471 个降至 436 个，行为覆盖未减少。
- Core 测试：280 项通过；全部为 Unit。
- Infrastructure 测试：450 项通过；其中 Unit 313 项、Integration 137 项，EndToEnd 0 项。
- 全解决方案：730 项通过，0 失败、0 跳过；Unit 合计 593 项、Integration 合计 137 项、EndToEnd 0 项。阶段 4B 的 524 项行为覆盖继续保留。
- 仅 1 项 100 次真实文件并发日志写入测试标记为 `Speed=Slow`；默认开发运行 729 项并排除该项，CI 与阶段验收通过 `RunSlowTests=true` 显式运行全部 730 项。
- 当前自动化测试没有数据库，也不启动完整 WPF 应用或 Explorer；可变临时目录继续逐测试使用 GUID，进程级当前目录与日志静态写入门闩使用各自禁用并行的 collection 隔离。

## 阶段 4C 权威清单

- [x] 以可测试路径边界封装 `AppContext.BaseDirectory`，固定派生 `Data\settings.json` 与 `Data\Logs\`，不使用当前工作目录、`%LocalAppData%` 或注册表。
- [x] 建立窄接口的结构化日志事件和字段白名单；调用方不得传入任意 NFO/STRM 正文、图片内容、凭据或未脱敏路径。
- [x] 实现 Windows 用户目录、UNC 服务器/共享名和演唱会根路径脱敏；只在必要时保留文件基名。
- [x] 实现每份 5 MiB、最多 7 份的滚动日志，并处理并发写入、关闭、轮转失败和目录不可写。
- [x] `Data` 不可写时不切换持久化位置；仅把必要、已脱敏诊断写入系统临时目录，并向上层返回明确降级状态。
- [x] 建立安全创建和打开日志目录的系统边界；测试使用进程启动器替身，不在自动化测试中实际打开 Explorer。
- [x] 覆盖路径基准、目录创建、脱敏、滚动上限、并发、不可写降级、无注册表/LocalAppData 写入和零敏感正文测试。

### 阶段 4C 测试验收

- 应用基目录通过可替换边界提供；当前工作目录变化不影响 `Data`、`settings.json` 或 `Logs` 的派生结果。
- 路径使用结构化 API 组合并规范化；`Data\settings.json` 与 `Data\Logs\` 固定在应用基目录下，不读取或写入 `%LocalAppData%`、注册表或其他持久目录。
- 日志公共契约只接受封闭事件、级别和按事件定义的结构化字段；拒绝未知事件、未知字段、重复字段、空字段名和未经允许的值类型。
- 日志内容覆盖 Windows 用户目录、盘符绝对路径、UNC 服务器与共享名、演唱会根路径和必要文件基名的脱敏；不得泄露 NFO/STRM 正文、简介、图片内容、凭据、令牌或未脱敏绝对/NAS 路径。
- 单份日志在 5 MiB 边界内滚动，最多保留当前文件及历史文件合计 7 份；轮转顺序、陈旧文件清理和边界值由自动化测试固定。
- 同一进程内并发日志写入不交错或破坏单条记录；关闭后写入返回结构化状态；目录创建、长度探测、写入、刷新、轮转和清理失败均有稳定、无异常文本的结果。
- `Data` 或 `Logs` 不可写时不改变便携持久化基准；只允许把最小且已脱敏的降级诊断写入系统临时目录，并向上层报告明确降级状态。
- 系统临时目录同样通过可测试边界提供；临时诊断失败不能导致未处理异常，也不能继续寻找其他持久化位置。
- 打开日志目录会先安全创建固定日志目录，再通过窄进程启动边界请求 Explorer 打开；自动化测试只使用替身并覆盖创建失败、启动失败和取消。
- 可观察替身证明阶段 4C 不访问注册表、`%LocalAppData%`、网络、NFO/图片正文或任何 `.mkv` / `.strm` 媒体正文。
- 保留阶段 4B 的 524 项行为覆盖；测试治理只允许删除经审计确认的重复 case，并以参数化保持或增强独立报告，不得降低产品覆盖。

## 本阶段明确不做

- 不定义或持久化设置模型，不读写 `settings.json`，不实现损坏设置恢复、最近目录或窗口位置；这些属于阶段 4D。
- 不实现窗口状态规整、显示器工作区、主题设置或任何 WPF 生命周期接入。
- 不实现 NFO 与图片统一保存计划或统一批次编排；这些属于阶段 4E。
- 不修改 App、View、ViewModel、对话框或 code-behind，不把日志接入现有业务服务。
- 不在自动化测试中实际启动 Explorer，不打开真实用户日志目录。
- 不开始阶段 5 或任何发布、README 隐私声明、`portable.flag` 产物工作。
- 不创建或记录真实用户图片、真实 NFO、真实 NAS 路径、凭据、令牌或媒体正文测试夹具。
- 不读取、验证、哈希、记录、修改、移动、删除或重命名 `.mkv` / `.strm` 正文。
- 不创建提交或 push，除非用户明确要求。

## 完成与交接规则

阶段 4C 完成后：

1. 只勾选本文件中实际完成的 4C 条目，并记录实际测试数与验证结果。
2. 更新 `images-portability.md`、`filesystem-nas.md`、`engineering.md`、`testing.md` 及其他实际受影响的权威规范。
3. 不归档 4C，不开始 4D。
4. 保持真实便携目录、真实用户日志、真实 NAS/SMB、UNC、映射盘和干净 Windows 环境准确标记为未验证。

最终验证依次运行：

```powershell
dotnet restore LiveNfoEditor.sln --configfile NuGet.Config --locked-mode --property:Platform=x64
dotnet format LiveNfoEditor.sln --verify-no-changes --no-restore
dotnet build LiveNfoEditor.sln --configuration Release --no-restore --property:Platform=x64
dotnet test LiveNfoEditor.sln --configuration Release --no-build --no-restore --property:Platform=x64 --property:RunSlowTests=true
```

如果原样 locked restore 因外部 NuGet 漏洞数据源产生 `NU1900`，先按环境权限规则在沙箱外原样重试。若仍不可达，保留原始失败证据，不修改 `NuGet.Config` 或包锁文件；再使用相同配置、锁文件和本地缓存执行：

```powershell
dotnet restore LiveNfoEditor.sln --configfile NuGet.Config --locked-mode --property:Platform=x64 --ignore-failed-sources --property:NuGetAudit=false
```

随后重新执行格式、构建和测试，并明确区分在线审计失败与离线 locked restore 成功。

## 仍未验证

- 真实便携目录中 `Data` / `Logs` 的创建、写入、轮转、打开和不可写降级提示。
- 真实 Windows 用户目录、UNC、映射盘和 NAS 路径日志的脱敏效果，以及真实 Explorer 打开日志目录行为。
- 用户真实 JPG/JPEG/PNG 的内容识别、预览质量、图片替换/删除、安全写入和超大图片边界。
- 用户真实 NFO 和真实 Emby 往返行为。
- 真实 STRM 与同名 NFO 的 Emby 关联。
- 真实 NAS/SMB、UNC、映射盘和故障场景。
- 干净 Windows 10 22H2、Windows 11 x64 和无预装 .NET 的便携发布环境。
