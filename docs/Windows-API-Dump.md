# Windows API 反射导出（替代私有 SDK 源码）

EasyBIM 的 `EBAPI.dll` / `GuiDB.dll` 没有随仓库提供源码或 SDK 头文件。本文说明如何用 `tools/EasyBim.ReflectionDump` 在**已安装 EasyBIM 的 Windows 机器上**直接反射这两个程序集，导出真实的 public 签名，用于回填 API 清单里仍标记为 `[待确认]` 的条目。

工具只读元数据，不引用、不复制 EBAPI/GuiDB，也不执行目标程序集里的业务代码（默认 `LoadFrom` 模式只会解析类型与特性的构造参数，不会调用它们）。

## 1. 前置条件

- Windows 10/11 x64；
- 已安装 EasyBIM，安装目录中存在 `EBAPI.dll`、`GuiDB.dll`（部分版本另有 `Fluent.dll`、`PluginsConfig\`）；
- .NET Framework 4.8（Windows 10/11 自带；工具是 net48 控制台，不依赖 Rhino 或 Rhino.Inside）；
- 构建机有 .NET SDK 8（`dotnet build` 用于编译工具本身）。

## 2. 安装路径示例

安装位置随部署方式不同，用 `-EasyBimHome` 指到**包含 EBAPI.dll 的那一层**，不要指到 `Plugins\` 子目录。

| 场景 | 路径写法 |
| --- | --- |
| 默认用户级安装 | `C:\Users\<你>\AppData\Local\CSWADI EasyBIM` |
| 全机安装（常见于 D 盘） | `D:\Program Files\CSWADI EasyBIM` |
| 已设置环境变量 | `$env:EasyBimHome`（脚本与工具都会自动读取） |
| 只想指到程序集目录 | `-AssemblyDir "D:\Program Files\CSWADI EasyBIM"` |

不确定时先确认文件存在：

```powershell
Get-ChildItem "$env:EasyBimHome" -Filter "*.dll" | Where-Object { $_.Name -in @("EBAPI.dll", "GuiDB.dll", "Fluent.dll") } | Select-Object Name, Length, LastWriteTime
```

## 3. 运行

一条命令（推荐，Windows PowerShell 5.1 即可）：

```powershell
.\scripts\dump-api.ps1 -EasyBimHome "D:\Program Files\CSWADI EasyBIM"
```

默认输出到 `artifacts/api-dump/`。脚本会先构建工具（`-c Release -p:Platform=x64`），再运行导出；已构建过可加 `-NoBuild`。

其他常用写法：

```powershell
# 用环境变量（或默认 %LOCALAPPDATA%\CSWADI EasyBIM）
.\scripts\dump-api.ps1

# 只导出 EBAPI.Core 命名空间，加快排查
.\scripts\dump-api.ps1 -EasyBimHome "D:\Program Files\CSWADI EasyBIM" -TypeFilter "EBAPI.Core.*"

# 只读元数据模式（不进入可执行上下文，特性参数可能读不到）
.\scripts\dump-api.ps1 -EasyBimHome "D:\Program Files\CSWADI EasyBIM" -Mode ReflectionOnly

# 指定输出目录
.\scripts\dump-api.ps1 -EasyBimHome "D:\Program Files\CSWADI EasyBIM" -OutDir "D:\api-dump"
```

也可以直接运行构建产物：

```powershell
.\bin\Release\tools\EasyBim.ReflectionDump.exe -EasyBimHome "D:\Program Files\CSWADI EasyBIM" -OutDir artifacts\api-dump
```

| 参数 | 说明 |
| --- | --- |
| `-EasyBimHome <dir>` | EasyBIM 安装目录；缺省取环境变量 `EasyBimHome`，再退回 `%LOCALAPPDATA%\CSWADI EasyBIM` |
| `-AssemblyDir <dir>` | 直接指定程序集目录；与 `-EasyBimHome` 同时给出时，优先在该目录查找 `EBAPI.dll` / `GuiDB.dll`，两者都会加入依赖探测路径 |
| `-OutDir <dir>` | 输出目录，默认 `<当前目录>\artifacts\api-dump` |
| `-TypeFilter <pattern>` | 类型名过滤，逗号/分号分隔，支持 `*` `?`，同时匹配完整名与短名，默认 `*` |
| `-Mode LoadFrom\|ReflectionOnly` | 默认 `LoadFrom`；`ReflectionOnly` 完全不进入执行上下文，但自定义特性参数可能读不到 |
| `-NoBuild`（脚本） | 跳过构建，直接运行已有产物 |

## 4. 输出说明

```text
artifacts/api-dump/
  easybim-api-dump.json    机器可读，回传给 BIM 数据对接/架构角色做 API 对齐
  easybim-api-dump.md      人读版本，含汇总表、问题清单与按类型分组的签名
```

`artifacts/` 已在 `.gitignore` 中，导出结果默认不入库；需要共享时直接回传 JSON（通常几百 KB 到几 MB）。

退出码：

| 码 | 含义 |
| --- | --- |
| 0 | 两个目标程序集都导出成功，无错误 |
| 2 | 有程序集/类型/依赖加载失败，失败项已写入输出文件，导出未中断 |
| 1 | 参数或环境错误（目录不存在、找不到 `EBAPI.dll`/`GuiDB.dll` 等） |

### 4.1 JSON 结构

顶层字段（`schemaVersion: "1"`）：

| 字段 | 内容 |
| --- | --- |
| `tool` / `toolVersion` / `generatedAtUtc` | 工具与生成时间 |
| `mode` / `inputs` / `probeDirectories` | 加载模式、输入参数、依赖探测目录 |
| `stats` | 类型/构造函数/方法/属性/字段/事件/特性/Obsolete/错误/警告计数与耗时 |
| `assemblies[]` | 每个目标程序集：版本、文件版本、信息版本、SHA256、字节数、`targetFramework`、引用列表、`types[]`、`warnings[]` |
| `issues[]` | 加载失败记录：`severity`（error/warning）、`stage`（locate/load/resolve/metadata/member）、`target`、`message`、`exceptionType` |
| `dependencies[]` | 依赖解析记录：请求名、请求方、解析到的路径或失败原因 |

每个类型对象包含：

- 标识：`fullName`、`name`、`namespace`、`kind`（class/struct/interface/enum/delegate）、`visibility`、`declaringType`、`baseType`、`interfaces`；
- 修饰：`isAbstract`、`isSealed`、`isStaticClass`、`isGeneric`、`genericParameters`；
- 废弃标记：`isObsolete`、`obsoleteMessage`、`obsoleteIsError`（其余特性在 `attributes[]`，含构造参数与命名参数）；
- 成员：`constructors[]`、`methods[]`、`properties[]`、`fields[]`、`events[]`，每项都有 `signature`（接近 C# 的单行签名）与结构化字段（返回类型、参数 `type`/`modifier`/`defaultValue`、getter/setter 可访问性、常量值等）；
- `warnings[]`：该类型下读取失败的成员（例如依赖缺失导致的 `FileNotFoundException`）。

示例（节选）：

```json
{
  "fullName": "EBAPI.Core.IExternalCommand",
  "kind": "interface",
  "isObsolete": false,
  "methods": [
    {
      "name": "Execute",
      "signature": "public GuiDB.Result Execute(EBAPI.Core.ExternalCommandData commandData)",
      "returnType": "GuiDB.Result",
      "parameters": [
        { "name": "commandData", "type": "EBAPI.Core.ExternalCommandData", "modifier": "", "isOptional": false }
      ]
    }
  ]
}
```

### 4.2 Markdown

`easybim-api-dump.md` 依次是：元信息表 → 统计表 → 程序集清单（版本、SHA256 前 16 位、成员计数）→ **问题与警告** → 依赖解析 → 每个程序集的详细类型列表。类型详细段落用代码块列出 public 构造函数、方法、属性（含 `private set` 等非公开访问器）、字段（含 `const` 值）、事件，以及 `[Obsolete("...", true)]` 标记。

## 5. 回传 JSON 后的对齐流程

1. **确认输入可信**：在 EasyBIM 主界面“关于”或安装目录 `version.txt` 记录 EasyBIM 版本；在导出文件里核对 `generatedAtUtc`、`assemblies[].assemblyVersion/fileVersion`、`sha256`、`probeDirectories`，确保指向的是正在使用的那套安装。
2. **登记基线**：把 JSON 与 MD 一起归档（例如 `artifacts/api-dump/<日期>/`），在 API 清单顶部记录 EasyBIM 版本 + 两个程序集版本 + SHA256 前缀，后续每次导出对比这三项即可判断是否发生签名漂移。
3. **逐项回填**：只使用 `assemblies[].types[]` 中实际存在的类型/成员替换 `[待确认]`；命名空间、程序集（`EBAPI` 还是 `GuiDB`）、是否 `[Obsolete]` 都以导出结果为准。注意 `Result`、`CommandTypeAttribute`、`TextAlignType` 等在本机实测位于 `GuiDB` 命名空间，不能按直觉填到 `EBAPI.*`。
4. **标注差异与降级**：清单中保留“计划使用但导出里不存在”的条目，写明“该版本未暴露，需降级/改用 X”；若某成员被 `isObsolete: true` 标记，记录消息与 `obsoleteIsError`，不要在实现里继续依赖。
5. **同步契约**：把确认后的签名更新到 `Contracts`/实现代码与 `build/EasyBim.Api.Stub`（占位程序集只补真实用到的签名），再重编插件。
6. **复现验证**：在 Windows 上重跑 `.\scripts\build.ps1` 并确认无 `EBAPI stub` 警告，随后按 [M0 手动验证](M0-手动验证.md) 跑回归；本工具不替代运行期验证。
7. **版本更新后重跑**：EasyBIM 自动更新可能覆盖 `EBAPI.dll`/`GuiDB.dll`/`Plugins\`。更新后先重新导出，对比 `assemblies[].sha256` 与类型计数，再决定是否重编。

## 6. 已知限制

- **只导出 public 成员**：`protected`/`internal`/`private` 与 internal 类型不导出；嵌套类型只导出 `public` 的。
- **只含自身声明的成员（DeclaredOnly）**：继承成员沿 `baseType` 查父类型；接口成员的实现需要结合 `interfaces[]` 看。
- **签名是渲染结果，不是编译单元**：`System.String` 而非 `string`，泛型约束写在 `where` 尾部；`decimal`/`DateTime` 等特性常量参数、极少数编组参数可能只显示为 `default` 或数值。
- **`ReflectionOnly` 模式**下自定义特性的构造参数可能读不到（.NET Framework 的只读上下文限制）；需要完整特性值时用默认 `LoadFrom`。
- **依赖解析按简单名**匹配探测目录中的同名 dll，不校验公钥标记/版本；探测深度为 2 层，安装目录结构非常规时可能漏找依赖（会把失败写入 `issues[]`/`dependencies[]`）。
- 解析失败不会中断导出，但受影响成员可能只有名字没有签名，需结合 `warnings[]` 判断可信度。
- 若 `EBAPI.dll` / `GuiDB.dll` 是混合模式（含原生依赖）程序集，Windows 加载器只在工具自身目录与系统路径中找原生 dll。遇到这种情况，可把 `bin\Release\tools\` 内容临时复制到 EasyBIM 安装目录后从那里运行（工具不依赖工作目录）。
- 导出只反映静态元数据，不保证运行期可加载（例如缺少原生依赖、许可证、宿主初始化顺序），运行期行为仍以 [M0 手动验证](M0-手动验证.md) 为准。
- 对齐后的签名以**导出的那套 EasyBIM 版本**为准，不承诺跨版本稳定。

## 7. 验证记录

- 构建：`dotnet build tools/EasyBim.ReflectionDump/EasyBim.ReflectionDump.csproj -c Debug -p:Platform=x64` → 0 警告 / 0 错误（net48）。
- 逻辑冒烟（Linux CI 无 .NET Framework 运行时，无法直接跑 net48 exe）：用**同一份源码**编成 net8 控制台，分别对
  - `bin/Debug/R8/stub/EBAPI.dll`（仓库占位程序集，net48）与
  - 合成的两个程序集（含泛型、`ref/out/params`、默认参数、枚举、委托、索引器、事件、`[Obsolete]`、自定义特性、跨程序集依赖），

  验证了类型/成员导出、JSON 可被 `json.load` 解析、`-TypeFilter` 过滤、依赖缺失时记录 `resolve` 警告并继续导出；上述源码仅用于本机验证，未提交。
- **未验证**：真实 Windows 上的 `EBAPI.dll`/`GuiDB.dll` 导出、`ReflectionOnly` 模式、以及不同 EasyBIM 版本（2025-3.73 / 2025-3.82）的签名差异。这三项需要在装有 EasyBIM 的 Windows 机器上执行第 3 节命令确认。
