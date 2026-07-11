# Live NFO Editor 项目规格入口

> 文档版本：0.6-draft
> 整理日期：2026-07-11
> 目标首版：v0.1.0
> 当前状态：阶段 4A 至 4E 与阶段 5“WPF 用户界面”均已完成并归档，Release x64 构建与 966 项全量测试通过，默认开发运行排除 1 项慢测共 965 项；用户已取消阶段 6 的 NAS/Emby 专项验收，当前没有活动实施阶段，阶段 7 尚未开始；剩余边界以 `CURRENT_WORK.md` 为准
> 目标目录：`G:\AI\codex\nfo-editor`

本文件是 Live NFO Editor 规格体系的单一入口，不再承载全部细节。它与下方路由到的权威主题模块共同组成完整规格。除非用户明确变更，后续设计和实现必须遵守本入口、当前工作交接和任务所涉及的权威模块。

## 1. 新对话读取协议

开始任何开发、评审或规格工作前：

1. 用 UTF-8 完整读取本文件。
2. 用 UTF-8 完整读取 [CURRENT_WORK.md](CURRENT_WORK.md)。
3. 根据 `CURRENT_WORK.md` 的“必读文件”或本文第 5 节路由表，只完整读取当前任务涉及的主题模块。
4. 不默认加载无关模块；任务跨越多个主题时，必须补读所有受影响的权威模块。
5. 简要总结本轮约束与实施顺序，再实际检查工作区、分支、Git 状态、远程、最近提交、现有修改和工具链。
6. Git 与工具输出决定当前仓库事实；交接快照只能作为待核对预期。

仓库级代理工作协议位于 [AGENTS.md](AGENTS.md)。`AGENTS.md` 只规定读取、范围、Git、工程边界和验证方式，不替代产品规格。

推荐的新对话启动指令：

```text
请在 G:\AI\codex\nfo-editor 继续开发 Live NFO Editor。
先遵守仓库根目录 AGENTS.md，用 UTF-8 完整读取 PROJECT_SPEC.md 和 CURRENT_WORK.md，
再按 CURRENT_WORK.md 的必读清单完整读取当前阶段的权威主题模块，不加载无关模块。
简要总结约束和实施顺序后，核对工作区、分支、Git 状态、远程和最近提交，不要覆盖已有修改。
本轮只处理 CURRENT_WORK.md 标记的活动阶段；提交或 push 必须另有明确授权。
```

如果任务不是当前活动阶段，应在指令中明确目标；代理随后按第 5 节选择模块，并在必要时更新 `CURRENT_WORK.md`。

## 2. 权威与决定标记

### 2.1 规格权威

- 本文件是唯一入口和跨模块硬约束的权威来源。
- `docs/spec/` 下每个主题模块对其登记范围拥有唯一内容所有权。
- [CURRENT_WORK.md](CURRENT_WORK.md) 唯一维护活动阶段、当前清单、开放决定、最近验证和即时非目标。
- [docs/spec/roadmap.md](docs/spec/roadmap.md) 维护已完成阶段记录、非活动阶段清单和未来候选功能。
- 同一详细规则不得在多个主题模块复制；其他文档应链接到其所有者。
- README、提示词和交接摘要不是规范来源，不得覆盖权威模块。

发生冲突时按以下顺序处理：

1. 用户在当前对话中的明确新决定。
2. 本文件的跨模块硬约束和所有权登记。
3. 对应主题的权威模块。
4. `CURRENT_WORK.md` 中的活动阶段范围和状态。
5. 路线图中的历史记录或未来计划。

如果用户的新决定改变产品语义，必须先更新对应权威模块和测试预期，不能只在代码或交接文本中体现。

### 2.2 决定标记

- **已确认**：用户明确同意的决定，不应擅自更改。
- **工程默认**：为补全实现细节而选定的默认方案；遇到明确技术约束时可提出调整并记录原因。
- **发布前必须验证**：当前缺少真实环境或样例，不能宣称已经兼容或完成。

## 3. 跨模块硬约束

以下规则由本入口统一拥有，适用于所有阶段：

- 产品为完全离线的 Windows 10/11 x64 WPF 工具，首版不要求管理员权限、数据库、WebView、TMDB、Emby API、账号或云服务。
- 用户每次只打开一个演唱会根目录；媒体扫描只处理当前层级，不递归 DAY 子目录。
- v0.1.0 只识别 `.mkv` 和 `.strm`，扩展名匹配不区分大小写。
- `.strm` 是不透明媒体入口。软件绝不读取、验证、哈希、记录、修改、移动、删除或重命名 STRM 正文；同样不得访问或修改 MKV 媒体内容。
- 同基名 `.mkv` / `.strm` 按 Windows 不区分大小写语义竞争同一个 NFO 时，必须产生阻止错误，不合并、不自动选择、不修改媒体文件。
- NFO 必须使用结构化 XML API；读取时禁止 DTD 和外部实体，普通编辑必须语义保留未知 XML 内容。
- 保存由用户明确触发；不自动保存，不创建 NFO 或图片备份，并保护未保存修改。
- v0.1.0 只承诺本地目录中的 NFO 编辑和保存，不实现或验收 NAS/SMB、UNC、映射盘及 Emby 集成；通用 Windows 路径行为可以保留，但不得宣称远程存储或 Emby 兼容。
- 软件不保存网络共享用户名、密码、访问令牌或其他凭据。
- 软件无遥测、崩溃自动上传或后台联网；日志不得包含 NFO/STRM 正文、凭据或不必要的绝对/网络路径。
- 设置和日志仅持久化到应用目录旁的 `Data\`；不可写时明确降级，不静默改用 `%LocalAppData%` 或注册表。
- 本地自动化测试不等于外部产品或远程存储兼容验证。真实用户文件可以保持未使用；STRM/Emby、NAS/SMB、UNC 和映射盘属于明确范围外，不作为完成门槛，也不得宣称兼容。
- 不得因当前阶段可以预见后续接口而提前实现后续阶段。

## 4. 权威文档注册表

| 文档 | 唯一拥有的内容 |
|---|---|
| [CURRENT_WORK.md](CURRENT_WORK.md) | 当前分支预期、活动阶段、开放决定、当前清单、最近测试数、即时非目标 |
| [docs/spec/product.md](docs/spec/product.md) | 产品目标、用户环境、已确认顶层决定、v0.1.0 范围、术语 |
| [docs/spec/nfo.md](docs/spec/nfo.md) | NFO 字段映射、XML 写入规则、未知内容保留、编码、损坏文档 |
| [docs/spec/domain.md](docs/spec/domain.md) | DAY/PART、自然排序、编号、重新编号、DAY 日期 |
| [docs/spec/filesystem-nas.md](docs/spec/filesystem-nas.md) | 扫描、路径、NAS、保存安全、外部修改和文件系统错误 |
| [docs/spec/images-portability.md](docs/spec/images-portability.md) | 图片、便携设置、日志位置与隐私 |
| [docs/spec/ui.md](docs/spec/ui.md) | WPF 布局、交互、主题、DPI 和可访问性 |
| [docs/spec/architecture.md](docs/spec/architecture.md) | 技术栈、发布配置和建议项目目录结构 |
| [docs/spec/engineering.md](docs/spec/engineering.md) | 项目职责、核心抽象、编码、文件、XML、Git 和评审约定 |
| [docs/spec/testing.md](docs/spec/testing.md) | Core、Infrastructure、UI 和真实环境测试矩阵 |
| [docs/spec/release.md](docs/spec/release.md) | CI/CD、便携产物、签名、完成定义和发布前风险 |
| [docs/spec/roadmap.md](docs/spec/roadmap.md) | 已完成阶段记录、非活动阶段计划、未来候选功能 |

## 5. 任务路由表

所有任务都先完整读取本文件与 `CURRENT_WORK.md`。下表列出额外必读模块：

| 任务或阶段 | 额外完整读取 |
|---|---|
| 阶段 3C：就地更新与序列化 | `nfo.md`、`engineering.md`；阶段测试验收在 `CURRENT_WORK.md` |
| 阶段 3D：快照与单文件写入 | `nfo.md`、`filesystem-nas.md`、`engineering.md`、`testing.md` |
| 阶段 3E：多文件保存编排 | `nfo.md`、`domain.md`、`filesystem-nas.md`、`engineering.md`、`testing.md` |
| 阶段 4：图片、设置和日志 | `images-portability.md`、`filesystem-nas.md`、`engineering.md`、`testing.md` |
| 阶段 5：WPF UI | `product.md`、`domain.md`、`nfo.md`、`images-portability.md`、`ui.md`、`architecture.md`、`engineering.md`、`testing.md` |
| 阶段 6：NAS 稳健性与验收（已取消） | 不执行；范围决定见 `roadmap.md` |
| 阶段 7：打包与发布 | `product.md`、`images-portability.md`、`architecture.md`、`engineering.md`、`testing.md`、`release.md` |
| 产品范围或术语变更 | `product.md` 及所有受影响模块 |
| 领域规则变更 | `domain.md`、`testing.md`，必要时补读 `nfo.md` 或 `ui.md` |
| NFO/XML 行为变更 | `nfo.md`、`engineering.md`、`testing.md`，涉及真实写入时补读 `filesystem-nas.md` |
| 代码评审或缺陷修复 | 受影响模块、`engineering.md`、`testing.md` |
| 发布审计或完整规格审计 | 完整读取全部主题模块 |

`CURRENT_WORK.md` 的活动阶段清单可以收窄路由，但不能省略表中与实际改动直接相关的模块。

## 6. 维护流程

- 产品决定、NFO 映射、保存语义、兼容范围或发布方式变化时，在同一变更中更新其权威模块和测试。
- 当前阶段只在 `CURRENT_WORK.md` 维护详细清单和验证记录；不要在路线图复制活动清单。
- 阶段完成后先在 `CURRENT_WORK.md` 勾选实际完成项并记录验证。开始下一阶段时，将完成记录归档到 `roadmap.md`，再把下一阶段清单移入 `CURRENT_WORK.md`。
- `CURRENT_WORK.md` 中的提交、远程和工作树信息必须标明为待核对快照；新对话始终重新执行 Git 检查。
- 每个主题规则只保留一个权威正文。需要跨文档说明时使用链接和简短边界描述，不复制整段规范。
- 不因文档整理改变已确认决定、完成状态、测试数量或未验证风险。
- 示例 NFO、文件名和路径必须人工构造或彻底脱敏；任何文档不得包含真实凭据、STRM 正文或用户隐私数据。
