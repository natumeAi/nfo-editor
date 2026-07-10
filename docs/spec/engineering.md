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
- `ISettingsService`
- `IAppLogService`

## 13. 开发约定

### 13.1 C# 与架构

- 启用 nullable reference types。
- 启用集中包版本管理，依赖版本写入 `Directory.Packages.props`。
- 公共异步方法以 `Async` 结尾并接受适用的 `CancellationToken`。
- 除 WPF 必需事件处理外不使用 `async void`。
- View 不直接访问文件系统，ViewModel 不直接操作 `XDocument`。
- 文件读写必须集中在 Infrastructure 服务中。
- 业务规则应为可单元测试的纯逻辑，避免依赖静态全局状态。
- 不静默吞掉异常；把技术异常映射为用户可理解的问题，并记录脱敏诊断信息。
- 注释只解释不明显的约束和原因，不复述代码。
- 代码、类型名、文件名和日志事件名使用英文；用户可见文本使用简体中文资源。

### 13.2 文件和 XML

- 所有派生目标路径必须验证仍位于用户选择的演唱会根目录。
- 临时文件名包含应用前缀和随机标识，不能与媒体文件混淆。
- 使用结构化 API 处理 XML、JSON 和路径。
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
