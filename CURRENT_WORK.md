# Live NFO Editor 当前工作交接

> 更新日期：2026-07-10
> 当前活动阶段：无（阶段 3A 至 3E 已完成；阶段 4 尚未开始）
> 规格入口：[PROJECT_SPEC.md](PROJECT_SPEC.md)

本文件只维护会频繁变化的工作状态、当前阶段清单和下一步边界。永久产品规则属于 `PROJECT_SPEC.md` 路由到的主题规范；继续开发前仍必须实际检查 Git 和工具链，不能只依赖这里的快照。

## 必读文件

复核阶段 3 完成交接或开始后续工作前按顺序完整读取：

1. [PROJECT_SPEC.md](PROJECT_SPEC.md)
2. 本文件
3. [docs/spec/nfo.md](docs/spec/nfo.md)
4. [docs/spec/domain.md](docs/spec/domain.md)
5. [docs/spec/filesystem-nas.md](docs/spec/filesystem-nas.md)
6. [docs/spec/engineering.md](docs/spec/engineering.md)
7. [docs/spec/testing.md](docs/spec/testing.md)

在用户明确开始阶段 4 前，不加载或实施图片、UI 或发布模块。新任务按 `PROJECT_SPEC.md` 的路由表补读其权威模块。

## 仓库基线

- 开发分支：`dev`，跟踪 `origin/dev`。
- 待核对最新提交：`feat: complete safe nfo saving`；具体哈希以实际 `git log` 为准。
- 待核对远程快照：`origin/dev` 为 `252ddd2 feat: support strm media entries`，`dev` 预计领先 5 个提交，仍未 push。
- `main` 与 `origin/main` 必须保持在 `fd938e4 build: scaffold Live NFO Editor solution`，不得修改、提交或 push `main`。
- 阶段 3D、3E 的文档、实现、测试和锁文件修改已提交；工作树和暂存区预计为空，新对话必须重新核对，push 仍需用户明确授权。
- 阶段 3A、3B、3C、3D 和 3E 已完成；阶段 3 整体完成，阶段 4 尚未开始。

## 最近验证

阶段 3E 于 2026-07-10 按规定顺序完成最终验证：

- Locked restore：通过。
- `dotnet format --verify-no-changes`：通过。
- Release x64 构建：0 警告、0 错误。
- Core 测试：174 项通过。
- Infrastructure 测试：210 项通过。
- 全解决方案：384 项通过，0 失败、0 跳过；阶段 3D 完成时的 331 项测试全部保留。

## 阶段 3E 权威清单

- [x] 在 Core 建立节目 NFO 与多个分集 NFO 的保存计划，只纳入实际发生变化且候选内容有效的目标；未变化或候选失败目标不得进入写入队列。
- [x] 保存计划保持明确、稳定的项目身份和顺序，并携带 3C 候选内容、初次加载快照、NFO 类型和强制覆盖选择；不在计划器中复制 XML、路径或文件写入规则。
- [x] 多文件编排逐项复用 3D `INfoFileSaveService`，不实现跨文件事务，并逐项记录成功、失败和未尝试结果。
- [x] 中途失败或取消后不得报告全部成功；已成功项保持已保存状态，尚未执行项明确标为未尝试。
- [x] 为失败项建立明确重试输入；重试只执行失败或用户明确选择的未尝试项，不重复写入已成功项。
- [x] 外部冲突、取消和明确强制覆盖的单文件结果完整传播到逐项及批次结果；部分成功状态不能被冲突或取消覆盖。
- [x] 将候选/XML、路径和文件系统失败映射为 App 可转换成用户提示的结构化问题代码、影响范围和建议动作，不暴露异常文本、凭据、NFO/STRM 正文或不必要的 NAS 路径。
- [x] 注册并测试阶段 3 的文档、冲突、单文件保存、重建、保存计划和多文件编排服务依赖关系，确保容器可构建和解析。
- [x] Core 保持独立于 Infrastructure、WPF、注册表和真实文件系统；不向 View 或 ViewModel 暴露 `XDocument`，不把业务逻辑放入 WPF、View 或 code-behind。
- [x] 所有公共异步方法以 `Async` 结尾并接受适用的 `CancellationToken`。

### 阶段 3E 测试验收

- 仅变化目标进入保存计划，无变化和候选失败目标被结构化排除。
- 节目与多个分集全部成功，且按计划各写入一次。
- 中途失败后的成功、失败和未尝试状态准确，批次结果为部分成功而非全部成功。
- 失败项重试不重复写入已成功项，并保留此前成功状态。
- 外部冲突、取消和强制覆盖结果由 3D 单文件结果传播到编排结果。
- 文件系统/XML 错误映射为结构化问题，结果和问题不含异常文本、凭据、正文或未脱敏绝对/NAS 路径。
- 依赖注入描述符、容器构建和阶段 3 服务解析。
- 集成测试不打开、读取、验证、哈希、记录或改动任何 `.mkv` / `.strm` 正文。
- 保留阶段 3D 完成后的 331 项既有测试，不得用新测试替换既有覆盖。

## 本阶段明确不做

- 不实现 WPF、View、ViewModel、对话框或 code-behind 保存流程。
- 不实现图片、设置、日志、UI、Emby API 或阶段 4 内容。
- 不实现跨文件事务或持久备份。
- 不读取、修改或哈希 `.mkv` / `.strm` 正文。
- 不创建提交或 push，除非用户明确要求。

## 完成与交接状态

- 阶段 3E 清单、权威规范和验证记录已完成，并已归档到 [docs/spec/roadmap.md](docs/spec/roadmap.md)。
- 阶段 3 已标记完成；阶段 4 清单未移入本文件，相关实现尚未开始。
- 下一阶段必须由用户明确启动；提交或 push 仍需单独授权。

最终验证依次运行：

```powershell
dotnet restore LiveNfoEditor.sln --configfile NuGet.Config --locked-mode --property:Platform=x64
dotnet format LiveNfoEditor.sln --verify-no-changes --no-restore
dotnet build LiveNfoEditor.sln --configuration Release --no-restore --property:Platform=x64
dotnet test LiveNfoEditor.sln --configuration Release --no-build --no-restore --property:Platform=x64
```

## 仍未验证

- 用户真实 NFO 和真实 Emby 往返行为。
- 真实 STRM 与同名 NFO 的 Emby 关联。
- 真实 NAS/SMB、UNC、映射盘和故障场景。
- 干净 Windows 10 22H2、Windows 11 x64 和无预装 .NET 的便携发布环境。
