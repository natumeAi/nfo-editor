# Live NFO Editor 当前工作交接

> 更新日期：2026-07-10
> 当前活动阶段：阶段 4A，图片内容识别与只读预览（已完成，尚未归档）
> 规格入口：[PROJECT_SPEC.md](PROJECT_SPEC.md)

本文件只维护会频繁变化的工作状态、当前阶段清单和下一步边界。永久产品规则属于 `PROJECT_SPEC.md` 路由到的主题规范；继续开发前仍必须实际检查 Git 和工具链，不能只依赖这里的快照。

## 必读文件

开始阶段 4A 前按顺序完整读取：

1. [PROJECT_SPEC.md](PROJECT_SPEC.md)
2. 本文件
3. [docs/spec/images-portability.md](docs/spec/images-portability.md)
4. [docs/spec/filesystem-nas.md](docs/spec/filesystem-nas.md)
5. [docs/spec/engineering.md](docs/spec/engineering.md)
6. [docs/spec/testing.md](docs/spec/testing.md)

阶段 4A 不需要加载 NFO、领域、UI、架构或发布模块。任务如果明确跨越边界，再按 `PROJECT_SPEC.md` 的路由表补读对应权威模块。

## 仓库基线

- 开发分支：`dev`，跟踪 `origin/dev`。
- 待核对最新提交：`docs: plan stage 4 infrastructure`；具体哈希以实际 `git log` 为准。
- 待核对远程快照：`dev` 与 `origin/dev` 预计同步于上述提交；新对话必须实际核对。
- `main` 与 `origin/main` 必须保持在 `fd938e4 build: scaffold Live NFO Editor solution`，不得修改、提交或 push `main`。
- 阶段 3 的最终提交为 `c2accbf feat: complete safe nfo saving`；阶段 4 计划文档预计已单独提交并 push，工作树和暂存区应为空。
- 阶段 3 整体完成；阶段 4 正式拆分为 4A 至 4E，当前只允许实施 4A，4B 至 4E 尚未开始。

## 最近验证

阶段 4A 于 2026-07-10 完成实现和本地验证：

- 原样 locked restore：未完成；沙箱内及获准的沙箱外重试都因 NuGet 漏洞数据源 `https://api.nuget.org/v3/index.json` 不可达而产生 `NU1900`，不是锁文件差异或包缺失。
- 离线 locked restore：使用相同 `NuGet.Config`、锁文件和本地缓存，附加 `--ignore-failed-sources --property:NuGetAudit=false` 后通过；没有修改 NuGet 配置或包锁文件。
- `dotnet format --verify-no-changes`：通过。
- Release x64 构建：0 警告、0 错误。
- Core 测试：184 项通过。
- Infrastructure 测试：244 项通过。
- 全解决方案：428 项通过，0 失败、0 跳过；阶段 3 完成时的 384 项测试全部保留，阶段 4A 新增 44 项。

## 阶段 4A 权威清单

- [x] 在 Core 定义海报与背景图用途、JPEG/PNG 实际格式、图片检查状态和只读预览结果；契约不得引用 WPF、`BitmapSource`、真实文件系统或可变图片对象。
- [x] 在 Infrastructure 使用 Windows Imaging Component / `BitmapDecoder` 识别并实际解码图片；只接受有效 JPEG 或 PNG，零长度、损坏、截断和其他格式必须返回结构化失败。
- [x] 图片格式以解码后的实际内容为准；受支持内容即使源扩展名不匹配也可通过检查，后续规范目标扩展名由实际格式决定，不能只相信文件名。
- [x] 预览 API 接收明确的最大宽高，保持宽高比、禁止放大，只返回与 UI 无关的不可变预览数据；预览不得改变原始格式、像素、质量或源文件。
- [x] 解码使用完整加载语义，返回前关闭流并释放解码器持有的源文件句柄；预览完成后源文件必须可立即替换、移动或删除。
- [x] 在打开解码器前检查编码文件大小，并在读取尺寸后检查像素总量和整数溢出；具体防护阈值须在实现时记录到图片权威规范并以边界测试固定。
- [x] 图片路径只允许指向所选演唱会根目录内的规范图片或用户明确选择的源图片；所有派生目标必须保持在根目录内，且不得访问 `.mkv` / `.strm` 正文。
- [x] 将取消、文件缺失、权限/锁定、内容无效和尺寸超限映射为不含异常文本、图片正文、凭据或未脱敏绝对/NAS 路径的结构化结果。
- [x] 公共异步方法使用 `Async` 后缀并接受适用的 `CancellationToken`；本阶段不在 App、View、ViewModel 或 code-behind 中加入图片业务逻辑。

### 阶段 4A 测试验收

- 人工生成的有效 JPEG、PNG 及大小写、无扩展名和错误扩展名输入按实际内容识别。
- 零长度、截断、损坏、伪装、GIF/BMP 等不支持内容和尺寸防护边界被拒绝。
- 预览保持宽高比、不放大并满足请求的最大宽高；输出不暴露 WPF 类型。
- 预览和失败后均释放文件句柄，可立即替换、移动或删除源图片。
- 检查和预览前后源图片字节、长度和时间戳不变。
- 文件缺失、锁定、权限失败和取消产生结构化、脱敏结果。
- 明确选择的根目录外源图片可以只读检查；未经选择的根外路径、错误用途和任何派生路径逃逸必须在解码前拒绝。
- 可观察边界证明不读取、验证、哈希、记录或修改任何 `.mkv` / `.strm` 正文。
- 保留阶段 3 完成后的 384 项既有测试，不得用新测试替换既有覆盖。

## 本阶段明确不做

- 不暂存、复制、替换、删除或哈希规范图片，不实现图片外部冲突检测；这些属于阶段 4B。
- 不实现便携路径、设置、日志或窗口状态；这些属于阶段 4C、4D。
- 不实现 NFO 与图片统一保存编排；这属于阶段 4E。
- 不实现 WPF 界面、ViewModel、对话框、图片选择器或预览控件；这些属于阶段 5。
- 不转码、裁剪、缩放或重写用户原图；降采样只用于内存预览。
- 不读取、验证、哈希、记录、修改、移动、删除或重命名 `.mkv` / `.strm` 正文。
- 不创建提交或 push，除非用户明确要求。

## 完成与交接规则

阶段 4A 完成后：

1. 只勾选本文件中实际完成的 4A 条目，并记录实际测试数与四项验证结果。
2. 更新受影响的图片、工程和测试权威规范；不得提前实现 4B 的图片写入、快照或删除。
3. 开始 4B 时再把 4A 清单和验证记录归档到 [docs/spec/roadmap.md](docs/spec/roadmap.md)，并将完整 4B 清单移入本文件。
4. 保持真实用户图片、真实 NAS/SMB、UNC、映射盘和干净 Windows 环境准确标记为未验证。

最终验证依次运行：

```powershell
dotnet restore LiveNfoEditor.sln --configfile NuGet.Config --locked-mode --property:Platform=x64
dotnet format LiveNfoEditor.sln --verify-no-changes --no-restore
dotnet build LiveNfoEditor.sln --configuration Release --no-restore --property:Platform=x64
dotnet test LiveNfoEditor.sln --configuration Release --no-build --no-restore --property:Platform=x64
```

## 仍未验证

- 用户真实 JPG/JPEG/PNG 的内容识别、预览质量和超大图片边界。
- 用户真实 NFO 和真实 Emby 往返行为。
- 真实 STRM 与同名 NFO 的 Emby 关联。
- 真实 NAS/SMB、UNC、映射盘和故障场景。
- 干净 Windows 10 22H2、Windows 11 x64 和无预装 .NET 的便携发布环境。
