# Live NFO Editor

Live NFO Editor 是一个面向 Windows 的离线 WPF 工具，计划用于编辑 Emby 电视节目媒体库中的演唱会 NFO 与本地图片。当前已完成 Core 领域逻辑、演唱会根目录扫描和安全只读 NFO 加载；NFO 编辑/写回、图片管理、完整 UI 和最终用户发布包尚未完成。

[PROJECT_SPEC.md](PROJECT_SPEC.md) 是产品与工程规格的单一入口，并按任务路由到 `docs/spec/` 下的权威主题模块；当前活动阶段和最近验证见 [CURRENT_WORK.md](CURRENT_WORK.md)。

## 当前技术基线

- C#、.NET SDK 10.0.100
- WPF，目标框架 net10.0-windows10.0.19041.0
- win-x64
- MVVM：CommunityToolkit.Mvvm
- 依赖注入：Microsoft.Extensions.DependencyInjection
- 测试：xUnit v3
- 许可证：MIT

所有依赖版本集中维护在 Directory.Packages.props，并为每个项目保留 NuGet 锁文件。

## 项目结构

    src/
      LiveNfoEditor.App/              WPF、ViewModel 和应用生命周期
      LiveNfoEditor.Core/             纯领域逻辑
      LiveNfoEditor.Infrastructure/   文件与系统集成
    tests/
      LiveNfoEditor.Core.Tests/
      LiveNfoEditor.Infrastructure.Tests/

## 本地开发

先安装 x64 .NET SDK 10.0.100 和 Git。在仓库根目录执行：

    dotnet restore LiveNfoEditor.sln --configfile NuGet.Config --locked-mode
    dotnet build LiveNfoEditor.sln --configuration Debug --no-restore --property:Platform=x64
    dotnet test LiveNfoEditor.sln --configuration Debug --no-build --no-restore --property:Platform=x64
    dotnet run --project src/LiveNfoEditor.App/LiveNfoEditor.App.csproj --no-restore

只有依赖清单有意发生变化时，才使用以下命令重新计算锁文件：

    dotnet restore LiveNfoEditor.sln --configfile NuGet.Config --force-evaluate

## 隐私与当前限制

产品目标是完全离线运行，不连接 Emby API、不上传遥测，也不保存 NAS 凭据。上述行为仍需随功能实现逐阶段验证；当前空白骨架不能代表 v0.1.0 已完成或已具备 Emby/NAS 兼容性。

GitHub Actions 已配置 Windows 上的 restore、build、test 基础流程。当前仓库没有远程，因此该工作流尚未在 GitHub 执行。

## 许可证

本项目采用 [MIT License](LICENSE)。
