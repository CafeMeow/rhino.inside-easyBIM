# rhino.inside-easyBIM

在 EasyBIM 宿主内通过 Rhino.Inside 启动 Rhino，并逐步打通 Rhino 与 BIM 工作流。

当前阶段：**M0 已在真实 EasyBIM 宿主内验证通过（2026-12-18，EasyBIM 2025-3.73 + Rhino 8.37，正式 Ribbon 入口完成 Brep→Mesh：6 Mesh / 24 顶点 / 6 面，RhinoCore 冷启动约 13.5 s 且二次点击复用同一会话）**。验证证据、Visual Studio 调试启动方式与真机踩坑记录见 [M0 手动验证](docs/M0-手动验证.md)（第 4.1、8、9 节）。真实退出时的 RhinoCore 释放、独立 Rhino `/netfx`、多专业与 EasyBIM 2025-3.82 回归仍为遗留项。

## M0 目标

在 EasyBIM 的插件命令中执行：

```csharp
RhinoInside.Resolver.Initialize();
new RhinoCore(args, WindowStyle.Hidden, hostWindowHandle);
```

随后创建一个 Box Brep 并转换为 Mesh，校验 Brep 有效性、Mesh 顶点/面数与包围盒。

## 目录结构

```text
src/
  EasyBim.RhinoInside.Core/         Rhino.Inside 启动、M0 Brep→Mesh、日志
  EasyBim.RhinoInside.Commands/     EasyBIM IExternalCommand 命令
  EasyBim.RhinoInside.Addin/        EasyBIM IExternalApplication 入口 + Ribbon
  EasyBim.RhinoInside.RhinoPlugin/  独立 .rhp 插件与验证命令
build/
  RhinoApi.targets                  Rhino 7/8 API 版本矩阵
  EasyBim.Api.Stub/                 无 EasyBIM 环境的编译占位程序集（禁止部署）
config/
  RhinoInsideEasyBIM.config        EasyBIM 插件注册模板
scripts/
  build.ps1 / deploy.ps1            Windows 构建与部署
docs/
  M0-手动验证.md                     Windows 验证结论、判定标准、调试启动方式、排障与真机踩坑记录
  api-inventory.md                  M0.5 EasyBIM API 能力清单（EBC/PLT 条目、公开面普查、文档缺口）
  api-integration-matrix.md          M0.5 对接矩阵（方向/承载层/适配器/降级/里程碑/用例 + 待对齐项）
  api-surface.csv                   3272 个 public 类型的逐条分诊结论（机读）
```

## 构建

```powershell
$env:EasyBimHome = "C:\Users\<你>\AppData\Local\CSWADI EasyBIM"
.\scripts\build.ps1 -Configuration Debug -RhinoVersion 8
```

要求：

- Windows x64；
- .NET Framework 4.8；
- Rhino 8（预留 `-p:RhinoVersion=7` 的 Rhino 7 单腿）；
- EasyBIM 安装目录含 `EBAPI.dll` / `Fluent.dll` 与 `PluginsConfig\`。

产物位于 `bin\<Configuration>\R8\`（Rhino 7 为 `R7`）。Linux/CI 无 EasyBIM 时会自动使用 `build/EasyBim.Api.Stub` 占位程序集，只证明代码可编译，产物不可部署。

## 部署

```powershell
.\scripts\deploy.ps1 -EasyBimHome "$env:EasyBimHome" -Apply
```

## 验证

见 [M0 手动验证](docs/M0-手动验证.md)。关键入口：

- EasyBIM：`Rhino.Inside` 选项卡 → `Brep 转 Mesh`。
- 独立 Rhino 8：以 `/netfx` 模式启动后加载 `EasyBim.RhinoInside.RhinoPlugin.rhp` → 命令 `EasyBimM0BrepToMesh`。

EasyBIM API 的能力边界、优先级与对接方式见 M0.5 交付物：[API 能力清单](docs/api-inventory.md) 与 [对接矩阵](docs/api-integration-matrix.md)。

## 许可与参考

本项目使用 MIT。启动方式参考 `mcneel/rhino.inside-revit`（MIT）与 `gitee.com/glodon/rhinoinside-gna`（MIT）；EasyBIM 接口参考 `gitee.com/eb-worker/easybim-api`（MIT）。`easybim2rhino` 无 LICENSE，未复制其代码。
