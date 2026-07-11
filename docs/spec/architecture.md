# 技术栈与项目结构

> 权威范围：技术选择、发布配置和建议项目目录结构。
> 规格入口：[PROJECT_SPEC.md](../../PROJECT_SPEC.md)

## 11. 技术栈

### 11.1 已选技术

- 语言：C#。
- 运行时：.NET 10 LTS。
- 桌面框架：WPF。
- 目标框架建议：`net10.0-windows10.0.19041.0`。
- 运行时标识：`win-x64`。
- UI 架构：MVVM。
- MVVM 库：`CommunityToolkit.Mvvm`。
- Windows 控件和主题：阶段 5 使用 .NET 10 WPF 原生 `ThemeMode="System"`、系统颜色资源和原生对话框；原生能力已经覆盖首版需求，未采用 `Wpf.Ui`，因此没有增加对应依赖或许可证负担。
- XML：`System.Xml.Linq.XDocument` 配合安全的 `XmlReaderSettings`。
- 设置序列化：`System.Text.Json`。
- 依赖注入：`Microsoft.Extensions.DependencyInjection`。
- 日志抽象：`Microsoft.Extensions.Logging`，配合轻量滚动文件 Provider。
- 图片：Infrastructure 使用 WIC 完成 JPG、PNG 解码与降采样；App 只把 WPF-free BGRA32 快照转换为冻结的 `BitmapSource`，不为首版引入图片转码库。
- 测试：xUnit v3，优先使用框架自带断言，避免不必要的测试依赖。
- 应用组合：直接使用 `Microsoft.Extensions.DependencyInjection` 建立并验证组合根，不引入 Generic Host 或 Host fixture。
- 发布封装：固定目录结构的便携版 ZIP，不使用安装器。
- CI/CD：GitHub Actions。
- 许可证：MIT。

### 11.2 发布配置

- Self-contained，用户无需预装 .NET。
- 首版不启用 trimming，避免 WPF 反射和资源被错误裁剪。
- 首版唯一应用发布产物为固定目录结构的便携版 ZIP；不发布单文件或安装包，便于诊断和许可证随附。
- Release、程序集和文件版本均由 Git 标签派生并保持一致。
- 版本遵循 Semantic Versioning，首版标签为 `v0.1.0`。

### 11.3 不使用的技术

- 不使用 Electron、WebView 或浏览器壳。
- 不使用数据库；一个目录的编辑状态只存在于当前内存会话。
- 不使用字符串拼接解析 XML。
- 不把业务逻辑写入 WPF code-behind。
- 不要求管理员权限或 Windows 服务。

## 12. 建议项目结构

```text
LiveNfoEditor/
├─ src/
│  ├─ LiveNfoEditor.App/
│  │  ├─ Behaviors/
│  │  ├─ Views/
│  │  ├─ ViewModels/
│  │  ├─ Dialogs/
│  │  ├─ Lifecycle/
│  │  ├─ Resources/
│  │  ├─ SystemIntegration/
│  │  └─ App.xaml
│  ├─ LiveNfoEditor.Core/
│  │  ├─ Models/
│  │  ├─ Parsing/
│  │  ├─ Numbering/
│  │  ├─ Validation/
│  │  ├─ Services/
│  │  └─ Workspace/
│  └─ LiveNfoEditor.Infrastructure/
│     ├─ FileSystem/
│     ├─ Nfo/
│     ├─ Images/
│     ├─ Settings/
│     └─ Logging/
├─ tests/
│  ├─ LiveNfoEditor.App.Tests/
│  ├─ LiveNfoEditor.Core.Tests/
│  └─ LiveNfoEditor.Infrastructure.Tests/
├─ docs/
├─ .github/workflows/
├─ Directory.Build.props
├─ Directory.Packages.props
├─ global.json
├─ .editorconfig
├─ .gitignore
├─ LICENSE
├─ README.md
└─ LiveNfoEditor.sln
```
