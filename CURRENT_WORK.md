# Live NFO Editor 当前工作交接

> 更新日期：2026-07-10
> 当前活动阶段：阶段 4B，图片会话、快照与安全写入
> 规格入口：[PROJECT_SPEC.md](PROJECT_SPEC.md)

本文件只维护会频繁变化的工作状态、当前阶段清单和下一步边界。永久产品规则属于 `PROJECT_SPEC.md` 路由到的主题规范；继续开发前仍必须实际检查 Git 和工具链，不能只依赖这里的快照。

## 必读文件

开始阶段 4B 前按顺序完整读取：

1. [PROJECT_SPEC.md](PROJECT_SPEC.md)
2. 本文件
3. [docs/spec/roadmap.md](docs/spec/roadmap.md)
4. [docs/spec/images-portability.md](docs/spec/images-portability.md)
5. [docs/spec/filesystem-nas.md](docs/spec/filesystem-nas.md)
6. [docs/spec/engineering.md](docs/spec/engineering.md)
7. [docs/spec/testing.md](docs/spec/testing.md)

阶段 4B 不需要加载 NFO、领域、UI、架构或发布模块。任务如果明确跨越边界，再按 `PROJECT_SPEC.md` 的路由表补读对应权威模块。

## 仓库基线

- 开发分支：`dev`，跟踪 `origin/dev`。
- 待核对最新提交：`20a5fa3 feat: complete image inspection and preview`；具体哈希以实际 `git log` 为准。
- 待核对远程快照：`origin/dev` 预计仍为 `685825d docs: plan stage 4 infrastructure`，本地 `dev` 预计领先 1 个提交；新对话必须实际核对，不得擅自 push。
- `main` 与 `origin/main` 必须保持在 `fd938e4 build: scaffold Live NFO Editor solution`，不得修改、提交或 push `main`。
- 阶段 3 的最终提交为 `c2accbf feat: complete safe nfo saving`；阶段 4A 的完成提交预计为 `20a5fa3`，工作树和暂存区在开始 4B 前应为空。
- 阶段 3 与阶段 4A 已完成；阶段 4 正式拆分为 4A 至 4E，当前只允许实施 4B，4C 至 4E 尚未开始。

## 最近验证

阶段 4A 于 2026-07-10 完成实现、本地验证并归档到 [docs/spec/roadmap.md](docs/spec/roadmap.md)：

- 原样 locked restore：未完成；沙箱内及获准的沙箱外重试都因 NuGet 漏洞数据源 `https://api.nuget.org/v3/index.json` 不可达而产生 `NU1900`，不是锁文件差异或包缺失。
- 离线 locked restore：使用相同 `NuGet.Config`、锁文件和本地缓存，附加 `--ignore-failed-sources --property:NuGetAudit=false` 后通过；没有修改 NuGet 配置或包锁文件。
- `dotnet format --verify-no-changes`：通过。
- Release x64 构建：0 警告、0 错误。
- Core 测试：184 项通过。
- Infrastructure 测试：244 项通过。
- 全解决方案：428 项通过，0 失败、0 跳过；阶段 3 完成时的 384 项测试全部保留，阶段 4A 新增 44 项。

阶段 4B 于 2026-07-10 完成实现和本地验证，仍保留为当前活动阶段且尚未归档：

- 原样 locked restore 在沙箱内因 NuGet 漏洞数据源 `https://api.nuget.org/v3/index.json` 不可达产生 `NU1900`；按环境规则在沙箱外使用完全相同命令重试后成功，五个项目均按现有锁文件还原，因此本轮没有使用禁用审计的离线兜底。
- 没有修改 `NuGet.Config`、集中包版本或任何 `packages.lock.json`；阶段 4A 的沙箱内外在线审计失败历史仍按上文和路线图原样保留。
- `dotnet format --verify-no-changes`：通过。
- Release x64 构建：0 警告、0 错误。
- Core 测试：202 项通过。
- Infrastructure 测试：322 项通过。
- 全解决方案：524 项通过，0 失败、0 跳过；阶段 4A 完成时的 428 项测试全部保留，阶段 4B 新增 96 项。

## 阶段 4B 权威清单

- [x] 将海报和背景图的当前状态、替换源或显式删除意图纳入 Core 编辑会话；替换源与显式删除意图互斥，删除确认由后续 UI 负责，Core/Infrastructure 只接受已经明确的删除意图。
- [x] 扫描所选演唱会根目录当前层级的 `poster` / `fanart` `.jpg`、`.jpeg`、`.png` 大小写变体；为已有受管规范图片保存 SHA-256、长度和 UTC 最后写入时间快照，`folder.jpg`、`backdrop.jpg` 等非规范图片只能提示，不能自动管理或删除。
- [x] 建立图片保存计划，只纳入实际变化目标；复用阶段 4A 的内容检查和实际格式结果，写入服务不得复制 JPEG/PNG 解码、格式判断或防护阈值。
- [x] 为图片建立独立文件操作边界、应用临时文件前缀和扩展名白名单；不得放宽或复用 NFO 专属写入边界操作图片，且所有派生目标和临时文件都保持在所选根目录内。
- [x] 在最终目标所在目录创建唯一临时文件，以 `CreateNew` 语义安全复制源图片，完整写入、刷新并关闭后才提交；目标存在时安全替换，目标不存在时不覆盖移动，不创建备份，不移动、修改、转码、裁剪、缩放或哈希源图片。
- [x] 正确处理源图片就是当前目标：识别为无操作，或经安全临时副本提交，不能破坏目标；成功、失败、冲突和取消后均释放源、目标和临时文件句柄，并尽力清理本软件拥有的临时文件。
- [x] 新图片成功提交后才清理同用途其他受支持规范扩展名和大小写变体；清理失败报告结构化部分成功，不回滚已提交新图，也不误删非规范图片。
- [x] 显式删除海报或背景图时只删除受管规范目标并保留结构化逐项结果；目标已不存在、逐项删除失败和取消均有明确状态。
- [x] 图片替换和删除前复核初始快照，检测外部创建、删除、修改或替换；支持重新加载、取消和明确强制覆盖，强制覆盖仍执行图片内容、用途、扩展名白名单、根目录和派生路径验证。
- [x] 结果不包含异常文本、图片正文、凭据、源图片字节或未脱敏绝对/NAS 路径；公共异步方法以 `Async` 结尾并接受适用的 `CancellationToken`。
- [x] 保持 Core 独立于 WPF、Infrastructure、注册表和真实文件系统，不修改 App、View、ViewModel、对话框或 code-behind；不访问任何 `.mkv` / `.strm` 媒体正文。

### 阶段 4B 测试验收

- 当前图片不存在、单个规范图片、大小写变体和多个同用途变体的扫描。
- `poster` / `fanart` 用途隔离，非规范图片只提示且不被管理。
- SHA-256、长度和 UTC 时间快照，以及同长度同时间戳内容替换。
- 保存计划只包含实际变化；替换源和显式删除意图互斥。
- JPEG/PNG 实际格式和规范目标名称复用 4A 结果，不在写入层重复解码。
- 源文件即目标、目标存在和目标不存在。
- 安全临时复制、写入、刷新、关闭、替换、移动及各阶段失败。
- 外部创建、删除、长度变化、时间戳变化和内容变化。
- 普通保存冲突、重新加载、取消和明确强制覆盖。
- 新图提交后变体清理成功与失败；清理失败产生部分成功且不回滚新图。
- 显式删除、目标已不存在、删除失败和取消。
- 不创建备份，不遗留应用临时文件，源图片字节、长度和时间戳不变。
- 成功、失败、冲突和取消后文件句柄释放。
- 派生路径逃逸、错误用途、不支持扩展名、根外目标和媒体路径在文件操作前拒绝。
- 可观察边界证明 `.mkv` / `.strm` 正文零访问。
- 结构化结果不暴露异常、凭据、图片正文或未脱敏路径。
- 保留现有 428 项测试，不得用新测试替换既有覆盖。

## 本阶段明确不做

- 不实现便携 `Data` 路径、设置、日志、日志脱敏或窗口状态；这些属于阶段 4C、4D。
- 不实现 NFO 与图片统一保存计划或统一批次编排；这些属于阶段 4E。
- 不修改 App、View、ViewModel、对话框或 code-behind。
- 不实现图片选择器、删除确认 UI 或预览控件。
- 不开始阶段 5 或任何发布工作。
- 不创建真实用户图片、真实 NFO、真实 NAS 路径或媒体正文测试夹具。
- 不读取、验证、哈希、记录、修改、移动、删除或重命名 `.mkv` / `.strm` 正文。
- 不创建提交或 push，除非用户明确要求。

## 完成与交接规则

阶段 4B 完成后：

1. 只勾选本文件中实际完成的 4B 条目，并记录实际测试数与验证结果。
2. 更新 `images-portability.md`、`filesystem-nas.md`、`engineering.md`、`testing.md` 及其他实际受影响的权威规范。
3. 不归档 4B，不开始 4C。
4. 保持真实用户图片、真实 NAS/SMB、UNC、映射盘和干净 Windows 环境准确标记为未验证。

最终验证依次运行：

```powershell
dotnet restore LiveNfoEditor.sln --configfile NuGet.Config --locked-mode --property:Platform=x64
dotnet format LiveNfoEditor.sln --verify-no-changes --no-restore
dotnet build LiveNfoEditor.sln --configuration Release --no-restore --property:Platform=x64
dotnet test LiveNfoEditor.sln --configuration Release --no-build --no-restore --property:Platform=x64
```

如果原样 locked restore 因外部 NuGet 漏洞数据源产生 `NU1900`，先按环境权限规则在沙箱外原样重试。若仍不可达，保留原始失败证据，不修改 `NuGet.Config` 或包锁文件；再使用相同配置、锁文件和本地缓存执行：

```powershell
dotnet restore LiveNfoEditor.sln --configfile NuGet.Config --locked-mode --property:Platform=x64 --ignore-failed-sources --property:NuGetAudit=false
```

随后重新执行格式、构建和测试，并明确区分在线审计失败与离线 locked restore 成功。

## 仍未验证

- 用户真实 JPG/JPEG/PNG 的内容识别、预览质量、图片替换/删除、安全写入和超大图片边界。
- 用户真实 NFO 和真实 Emby 往返行为。
- 真实 STRM 与同名 NFO 的 Emby 关联。
- 真实 NAS/SMB、UNC、映射盘和故障场景。
- 干净 Windows 10 22H2、Windows 11 x64 和无预装 .NET 的便携发布环境。
