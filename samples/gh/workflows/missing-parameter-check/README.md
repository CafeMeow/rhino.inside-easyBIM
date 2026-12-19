# 缺参与补默认值检查（missing-parameter-check）

找出缺少目标参数的构件，列出它们已有的参数，再一键补默认值。

## 连线

```text
EasyBIM Document ──Document──┬──► EasyBIM Query Elements ──Elements──► EasyBIM Filter Elements ──Elements──┬──► EasyBIM Element Parameters ──Keys──► Panel ExistingKeys
                             │            ▲ Category ← 文本参数 (默认 墙)          ▲ ParameterKey                │
                             │            │                                        │ Operator = not-exists        └──► EasyBIM Batch Set Parameter ──SuccessCount──► Panel FilledCount
                             │            │                                        │                                     ▲ Keys ← ParameterKey
                             │            │                                        └── Panel MissingCount (Count)        │ Values ← DefaultValue
                             └────────────┴──────────────────────────────────────────────────────────────────────────────┘
```

- `Filter Elements` 的 `Operator` 用持久数据固定为 `not-exists`：只保留**缺少** `ParameterKey` 的构件。
- `Element Parameters` 输出这些构件已有的键，用来核对“缺参”的判断（`EasyBIM` 属性读取不可用时会给 `[待确认]` 警告）。
- `Batch Set Parameter` 用自动短事务补值；任一构件失败整批回滚，`FilledCount` 为 0。

## 生成 .ghx（Windows 上跑一次）

```powershell
powershell -ExecutionPolicy Bypass -File .\build-workflow.ps1
```

前置条件：`.gha` + 依赖 DLL 在 `%APPDATA%\Grasshopper\Libraries`；`.rhp` 已安装并提供 `EasyBimBuildGhWorkflowTemplate`；Rhino 8 以 `/netfx` 启动。

## 放进 EasyBIM

```text
%LOCALAPPDATA%\RhinoInsideEasyBIM\Workflows\missing-parameter-check\
```

Ribbon →「GH 工作流」→ 选择「缺参与补默认值检查 v1.0.0」→ 填 `Category` / `ParameterKey` / `DefaultValue` → 运行。

## 验证要点

- `MissingCount` = 缺参构件数；`FilledCount` = 成功补值构件数（全部成功时两者应相等）；
- 所有构件都不缺该参数时 `MissingCount=0`，`Batch Set Parameter` 会报“Elements 为空”的可操作错误——这是预期；
- 参数读取不可用（真实网关未接）时，`Filter Elements` 会给出可操作错误而不是把构件当成缺参。
