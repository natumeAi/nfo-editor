# 工程边界与开发约定

> 权威范围：项目职责、核心抽象、C#、异步、文件、XML、Git 和评审约定。
> 规格入口：[PROJECT_SPEC.md](../../PROJECT_SPEC.md)

## 12.1 职责边界

- **App**：WPF View、ViewModel、对话框、主题、命令和应用生命周期。
- **Core**：领域模型、DAY/PART 解析、自然排序、编号分配、验证和保存计划；不依赖 WPF 或真实文件系统。
- **Infrastructure**：NFO、图片、NAS 文件操作、冲突检测、设置、日志和系统集成。
- 文件系统、时钟和内容哈希通过接口封装，便于测试。
- Core 不弹窗、不访问注册表、不写日志文件。

建议核心模型：

- `ConcertEditSession`
- `ShowMetadata`
- `EpisodeMetadata`
- `DayGroup`
- `ImageSelection`
- `ValidationIssue`
- `FileSnapshot`
- `SavePlan` / `SaveItemResult`

建议核心服务：

- `IConcertFolderScanner`
- `IFilenameParser`
- `IEpisodeNumberingService`
- `INfoDocumentService`
- `IImageAssetService`
- `IFileConflictDetector`
- `INfoSaveRequestValidator`
- `INfoFileSaveService`
- `INfoRebuildService`
- `INfoSaveProblemMapper`
- `INfoSavePlanService`
- `INfoSaveOrchestrator`
- `IImageAssetScanner`
- `IImageFileConflictDetector`
- `IImageFileSaveService`
- `IImageSaveRequestValidator`
- `IImageSavePlanService`
- `IConcertSavePlanService`
- `IConcertSaveOrchestrator`
- `IApplicationPathProvider`
- `ILogPathRedactor`
- `ISettingsService`
- `IRecentConcertDirectoryService`
- `IWindowPlacementNormalizer`
- `IAppLogService`
- `IAppLogDirectoryService`

## 13. 开发约定

### 13.1 C# 与架构

- 启用 nullable reference types。
- 启用集中包版本管理，依赖版本写入 `Directory.Packages.props`。
- 公共异步方法以 `Async` 结尾并接受适用的 `CancellationToken`。
- 除 WPF 必需事件处理外不使用 `async void`。
- View 不直接访问文件系统，ViewModel 不直接操作 `XDocument`。
- 文件读写必须集中在 Infrastructure 服务中。
- 图片实际格式识别和降采样使用 Infrastructure 内部的 Windows Imaging Component / `BitmapDecoder`；Core 和公共服务结果保持 WPF-free，不暴露 `BitmapSource`、解码器、流或其他持有文件句柄的对象。
- 图片公共契约只包含不可变请求、用途、实际格式、结构化状态、规范文件名和只读 BGRA32 预览快照；WIC 对象和图片文件访问抽象均保持在 Infrastructure 内部。同步 WIC 工作在后台任务中执行，阈值、路径和取消检查位于解码与分配之前，具体兼容边界由[图片权威规范](images-portability.md#83-内容检查与只读预览工程边界)拥有。
- 图片会话、受管变体快照、替换/删除意图、保存计划、冲突分类和逐项结果位于 Core，且保持不可变或防御性复制；目录枚举、SHA-256、源图复检、临时复制、替换、移动和删除只在 Infrastructure 实现。
- 图片读取、快照和写入使用独立于 NFO 的窄接口。图片写入服务直接调用 `IImageAssetService` 复检所选源和已关闭的稳定临时副本，不复制 WIC 解码、实际格式判断或防护阈值。
- 图片保存请求预检契约位于 Core，只有封闭状态且不暴露路径、异常或图片正文；Infrastructure 实现复用同一图片保存路径验证和 `IImageAssetService`。统一计划在任何写入前调用，图片写入服务在执行和临时副本关闭后再次调用，不在 Core 访问真实文件系统。
- NFO 元数据探测、内容读取、临时文件写入/刷新/关闭、替换、移动和清理通过 Core 契约注入；Core 只定义不可变快照、请求和结构化结果，不执行真实文件操作或内容哈希。
- 保存计划直接封装 3C 候选和 3D 单文件请求；多文件编排逐项调用 `INfoFileSaveService`，不得复制 XML、路径验证或文件提交规则，也不得在 WPF、View 或 code-behind 中实现业务判断。
- App 可见的保存问题和批次结果不得引用包含目标路径或候选正文的计划对象，也不得携带异常文本、凭据、正文或未脱敏 NAS 路径；重试由调用方显式传入原计划、最新批次结果和所选项目。
- 统一演唱会计划、无路径的 NFO/图片项目身份、结果、问题和重试选择位于 Core。计划内部封装既有 NFO 与图片子计划；公开统一结果只包含计划标识、尝试序号、稳定项目身份、状态、结构化问题和建议动作，不公开子计划、请求或子结果。
- 统一编排位于 Core 并只依赖 `INfoSaveOrchestrator` 与 `IImageFileSaveService`；真实文件操作仍由 Infrastructure 实现。编排按 NFO 既有顺序、海报、背景图串行，项目级部分成功视为停止条件，不实现跨文件事务、回滚或补偿写入。
- 同一统一计划的尝试使用随计划生命周期存在的进程内串行状态并保留最新结果；NFO 子批次只作为统一结果的非公开续跑状态，旧统一结果在任何重试写入前被拒绝，计划释放后不得由单例服务永久保留状态。成功或部分成功项目不能进入同一计划的后续重试选择；逐项强制覆盖只以本次重试清单为来源并转换为既有 NFO 或图片冲突选择，不能继承更早尝试的强制状态。
- 便携路径、脱敏路径引用、日志事件、字段联合类型以及写入和目录打开结果位于 Core；Core 只使用结构化路径组合和不可变契约，不读取环境、创建目录、启动进程或写日志文件。`AppContext.BaseDirectory`、系统临时目录、用户目录和 Windows 目录由 Infrastructure 的惰性环境边界提供。
- 日志契约使用逐事件 schema 和防御性复制，只允许封闭字段名及操作码、失败码、存储模式或脱敏路径值；不得加入自由消息、模板、任意字符串/对象字典、异常或正文参数。日志序列化使用 `Utf8JsonWriter` 生成 UTF-8 JSONL，不使用拼接 JSON 或第三方通用日志入口绕过字段白名单。
- 日志低层文件操作只接受存储位置枚举和受限归档序号，固定派生受管文件；轮转、临时降级和 Explorer 启动规则由[图片、设置、便携运行与隐私规范](images-portability.md#143-便携路径与日志工程边界)拥有。构造路径、日志和目录服务不得产生文件系统或进程副作用；阶段 4C 提供可直接构造的实现，路径、日志与阶段 4D 设置服务的 DI 注册仍由阶段 4D 统一完成。
- 设置模型、设置结果、最近目录状态、窗口矩形与窗口规整结果位于 Core，并保持 WPF-free、JSON-free 和文件系统无关。窗口规整是纯逻辑；显示器枚举、DPI 和 WPF 生命周期不得进入阶段 4D 服务。
- 设置 JSON DTO、`System.Text.Json` 序列化、固定设置文件读取、安全临时写入、异常分类和最近目录属性探测位于 Infrastructure。设置低层边界只派生固定 `Data\settings.json` 和应用专属临时文件，不接收调用方路径，也不复用 NFO、图片或日志文件边界。
- 设置加载和保存结果使用封闭状态、阶段、失败码和清理状态；损坏恢复与持久化失败日志只使用新增的封闭设置事件以及操作、失败和存储字段。任何设置或日志结果都不得携带 JSON、最近目录、设置路径、异常、凭据或媒体正文。
- 阶段 4D 统一把阶段 4C 路径、脱敏、日志写入、日志目录服务和设置、最近目录、窗口规整服务注册为单例；容器构建和实际解析必须有集成测试。
- 阶段 4E 在同一容器中注册图片无写入预检、统一计划和统一编排服务；阶段 4 的全部服务描述符、单例生命周期、容器构建和实际解析必须共同验证。
- 业务规则应为可单元测试的纯逻辑，避免依赖静态全局状态。
- 不静默吞掉异常；把技术异常映射为用户可理解的问题，并记录脱敏诊断信息。
- 注释只解释不明显的约束和原因，不复述代码。
- 代码、类型名、文件名和日志事件名使用英文；用户可见文本使用简体中文资源。

### 13.2 文件和 XML

- 所有派生目标路径必须验证仍位于用户选择的演唱会根目录。
- 临时文件名包含应用前缀和随机标识，不能与媒体文件混淆。
- 图片临时文件和规范目标使用封闭的 `.jpg` / `.png` 提交白名单；`.jpeg` 仅作为可扫描、复核和清理的既有受管变体。图片临时文件与目标必须同目录、同扩展名，且均为所选根目录直接子项。
- 使用结构化 API 处理 XML、JSON 和路径。
- 设置 JSON 只通过明确的 `System.Text.Json` DTO 往返；设置文件使用同目录应用临时文件、落盘刷新、关闭后替换/移动和失败清理，不创建备份或第二持久化位置。
- 日志只能使用结构化 JSON 写入器；单条记录、轮转、降级诊断和目录打开结果不得携带异常文本、原始路径或正文。
- 写文件前先验证，写文件后确认流已刷新和关闭。
- 图片预览不得长期持有文件句柄。
- 不因格式化或重构顺便修改与当前任务无关的文件。

### 13.3 Git 与评审

- 主分支建议为 `main`，功能开发使用短生命周期分支。
- 提交信息建议使用 `feat:`、`fix:`、`test:`、`docs:`、`build:` 等清晰前缀。
- Pull Request 必须通过 restore、build、test。
- 共享行为或文件格式变更必须带测试。
- 不提交构建产物、日志、用户设置、真实 NFO、NAS 路径或媒体图片。
- 示例 NFO 必须为人工构造或彻底脱敏的数据。
