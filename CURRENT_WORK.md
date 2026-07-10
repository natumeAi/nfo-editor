# Live NFO Editor 当前工作交接

> 更新日期：2026-07-10
> 当前活动阶段：阶段 3C，就地更新与序列化（已完成；阶段 3D 尚未开始）
> 规格入口：[PROJECT_SPEC.md](PROJECT_SPEC.md)

本文件只维护会频繁变化的工作状态、当前阶段清单和下一步边界。永久产品规则属于 `PROJECT_SPEC.md` 路由到的主题规范；继续开发前仍必须实际检查 Git 和工具链，不能只依赖这里的快照。

## 必读文件

开始阶段 3C 前按顺序完整读取：

1. [PROJECT_SPEC.md](PROJECT_SPEC.md)
2. 本文件
3. [docs/spec/nfo.md](docs/spec/nfo.md)
4. [docs/spec/engineering.md](docs/spec/engineering.md)

阶段 3C 默认不需要加载图片、UI、发布或完整 NAS 模块。任务如果明确跨越边界，再按 `PROJECT_SPEC.md` 的路由表补读对应权威模块。

## 仓库基线

- 开发分支：`dev`，跟踪 `origin/dev`。
- 待核对最新提交：`feat: implement nfo candidate generation`；具体哈希以实际 `git log` 为准。
- 上一实现提交：`485f200 feat: add safe nfo document loading`；再上一实现提交为 `a659631 feat: implement concert folder scanning`。
- 待核对远程快照：`origin/dev` 为 `252ddd2 feat: support strm media entries`，`dev` 预计领先 4 个提交，仍未 push。
- `main` 与 `origin/main` 必须保持在 `fd938e4 build: scaffold Live NFO Editor solution`，不得修改、提交或 push `main`。
- 阶段 3C 的实现、测试和文档修改已提交；工作树和暂存区应为空，新对话必须重新核对。
- 阶段 3A、3B 和 3C 已完成并提交；阶段 3D、3E 尚未开始。

## 最近验证

阶段 3C 于 2026-07-10 按本文件规定顺序完成最终验证：

- Locked restore：通过。
- `dotnet format --verify-no-changes`：通过。
- Release x64 构建：0 警告、0 错误。
- Core 测试：130 项通过。
- Infrastructure 测试：91 项通过。
- 全解决方案：221 项通过，0 失败、0 跳过；原有 165 项测试全部保留。

## 阶段 3C 已确认决定

- 2026-07-10 用户确认：同一可选受管元素重复出现时，用户明确清空字段应删除全部同名受管元素，避免剩余重复项在重新读取后重新成为有效值。
- 普通非空更新仍只更新第一个受管元素，保留其他重复项并报告警告。
- 该语义已记录到 [docs/spec/nfo.md](docs/spec/nfo.md)；阶段 3C 按此实现和测试。

## 阶段 3C 权威清单

- [x] 使用 `XDocument` 就地更新受管元素，不重建整个有效文档。
- [x] 语义保留未知元素、属性、注释、重复内容和原有元素顺序；按已确认规则处理重复受管元素。
- [x] 清空可选字段时删除对应元素，不写空元素；XML 特殊字符由结构化 API 转义。
- [x] 新建 NFO 使用 UTF-8 无 BOM 并保留文件末尾换行；已有文件尽量保留受支持的编码、BOM 和换行风格。
- [x] 只生成内存中的候选内容和变更结果，本阶段不写入真实目标文件。
- [x] 完成新建、更新、清空、未知内容保留、重复元素、编码、换行和无实际变化测试。

### 阶段 3C 测试验收

- 新建节目和分集 NFO。
- 更新全部受管字段。
- 清空 `year`、`plot`、`aired`。
- 必填标题拒绝空白。
- 中文、XML 特殊字符和多行简介。
- 未知元素、属性、注释、处理指令和元素顺序保留。
- 重复受管元素普通更新与用户确认后的清空语义。
- UTF-8、UTF-8 BOM、UTF-16 LE/BE 和换行风格保留。
- 新建文档使用 UTF-8 无 BOM 并保留末尾换行。
- 无实际变化结果。
- 通过可观察边界证明没有调用真实文件写入、替换或删除 API。
- 保留现有 165 项测试，不得用新测试替换既有覆盖。

## 本阶段明确不做

- 不实现内容哈希或文件快照。
- 不检测外部修改。
- 不写入、替换、移动、删除或重建真实 NFO。
- 不创建临时文件或备份。
- 不实现强制覆盖、单文件安全写入或多文件保存。
- 不实现图片、设置、日志、UI、Emby API 或 NAS 专用逻辑。
- 不读取、修改或哈希 `.mkv` / `.strm` 正文。
- 不创建提交或 push，除非用户明确要求。

## 完成与交接规则

阶段 3C 完成后：

1. 只勾选本文件中实际完成的 3C 条目并添加验证记录和实际测试数。
2. 保持 [docs/spec/roadmap.md](docs/spec/roadmap.md) 中 3D、3E 及后续阶段未完成。
3. 明确真实写回、哈希、外部冲突、临时替换、多文件保存及真实环境仍未验证。
4. 下一阶段开始时，再把 3C 的最终清单和验证记录归档到路线图，并用 3D 清单替换本文件的活动阶段内容。

最终验证依次运行：

```powershell
dotnet restore LiveNfoEditor.sln --configfile NuGet.Config --locked-mode --property:Platform=x64
dotnet format LiveNfoEditor.sln --verify-no-changes --no-restore
dotnet build LiveNfoEditor.sln --configuration Release --no-restore --property:Platform=x64
dotnet test LiveNfoEditor.sln --configuration Release --no-build --no-restore --property:Platform=x64
```

## 仍未验证

- 真实 NFO 写回尚未实现或验证。
- 内容哈希、文件快照和外部修改冲突检测尚未实现或验证。
- 同目录临时文件、原子替换、失败恢复和强制覆盖尚未实现或验证。
- 单文件安全写入和多文件保存编排尚未实现或验证。
- 用户真实 NFO 和真实 Emby 往返行为。
- 真实 STRM 与同名 NFO 的 Emby 关联。
- 真实 NAS/SMB、UNC、映射盘和故障场景。
- 干净 Windows 10 22H2、Windows 11 x64 和无预装 .NET 的便携发布环境。
