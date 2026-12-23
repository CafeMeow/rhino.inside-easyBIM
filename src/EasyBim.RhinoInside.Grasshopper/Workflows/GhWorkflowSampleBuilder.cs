using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using Grasshopper;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Parameters;
using Grasshopper.Kernel.Special;
using Grasshopper.Kernel.Types;

namespace EasyBim.RhinoInside.Grasshopper
{
    /// <summary>
    /// 用 GH 自身 API 生成「墙面面积写参数」示例工作流。
    /// 需要 EasyBIM .gha 已安装到 Grasshopper Libraries（或已被 GH 加载），否则会给出可操作错误。
    /// 只能在 Windows + Rhino 内运行；Linux 只保证编译。
    /// </summary>
    public static class GhWorkflowSampleBuilder
    {
        public const string WorkflowFolderName = "wall-area-parameter";
        public const string WorkflowFileName = "wall-area-parameter.ghx";

        public const string SelectionBatchFolderName = "selection-batch-parameter";
        public const string SelectionBatchFileName = "selection-batch-parameter.ghx";
        public const string LayerQuantityFolderName = "layer-quantity";
        public const string LayerQuantityFileName = "layer-quantity.ghx";
        public const string MissingParameterFolderName = "missing-parameter-check";
        public const string MissingParameterFileName = "missing-parameter-check.ghx";

        /// <summary>内置模板名，可用于 EasyBimBuildGhWorkflowTemplate 命令。</summary>
        public static readonly string[] Templates =
        {
            WorkflowFolderName,
            SelectionBatchFolderName,
            LayerQuantityFolderName,
            MissingParameterFolderName
        };

        /// <summary>按模板名生成 .ghx。</summary>
        public static string BuildTemplate(string template, string ghxPath)
        {
            var name = (template ?? string.Empty).Trim();
            if (string.Equals(name, WorkflowFolderName, StringComparison.OrdinalIgnoreCase))
                return BuildWallAreaWorkflow(ghxPath);

            if (string.Equals(name, SelectionBatchFolderName, StringComparison.OrdinalIgnoreCase))
                return BuildSelectionBatchParameterWorkflow(ghxPath);

            if (string.Equals(name, LayerQuantityFolderName, StringComparison.OrdinalIgnoreCase))
                return BuildLayerQuantityWorkflow(ghxPath);

            if (string.Equals(name, MissingParameterFolderName, StringComparison.OrdinalIgnoreCase))
                return BuildMissingParameterCheckWorkflow(ghxPath);

            throw new ArgumentException(
                "未知工作流模板：" + template + "。可用模板：" + string.Join(" / ", Templates) + "。");
        }

        const string DocumentGuid = "f6385fd5-aed6-4bc3-a2b7-10fc86ca751d";
        const string QueryGuid = "1333d676-e2ea-4927-8a3d-0f1b49b0b052";
        const string GeometryGuid = "65b4b494-c391-4229-bc1f-bdc574004553";
        const string SetParameterGuid = "f18c2d3e-4a5b-4c6d-8e7f-9a0b1c2d3e4f";

        public static string BuildWallAreaWorkflow(string ghxPath)
        {
            if (string.IsNullOrEmpty(ghxPath))
                throw new ArgumentException("必须提供输出 .ghx 路径。", "ghxPath");

            var directory = Path.GetDirectoryName(ghxPath);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            var initResult = new GhRunResult();
            GhEngine.EnsureInitialized(new GhRunRequest { LoadExternalLibraries = true }, initResult);

            var document = new GH_Document { Enabled = false };

            var documentComponent = CreateEasyBimComponent(
                document, "EasyBIM Document", DocumentGuid, 40, 80);
            var query = CreateEasyBimComponent(
                document, "EasyBIM Query Elements", QueryGuid, 300, 80);
            var geometry = CreateEasyBimComponent(
                document, "EasyBIM Element Geometry", GeometryGuid, 560, 80);
            var setParameter = CreateEasyBimComponent(
                document, "EasyBIM Set Parameter", SetParameterGuid, 1120, 80);

            var area = CreateStandardComponent(document, "Area", 820, 80);
            var format = CreateStandardComponent(document, "Format", 980, 80);

            var category = CreateStringInput(document, "WallCategory", "墙", "墙体类别名", 40, 260);

            var countPanel = new GH_Panel { NickName = "Count" };
            countPanel.CreateAttributes();
            countPanel.Attributes.Pivot = new PointF(560, 300);
            document.AddObject(countPanel, false, document.Objects.Count);

            Connect(documentComponent, "Document", query, "Document");
            Connect(documentComponent, "Document", geometry, "Document");
            Connect(documentComponent, "Document", setParameter, "Document");

            Connect(category, query, "Category");
            Connect(query, "Elements", geometry, "Element");
            Connect(query, "Elements", setParameter, "Element");

            Connect(geometry, "Brep", area, "Geometry");
            Connect(area, "Area", format, "Values");
            Connect(format, "Result", setParameter, "Value");

            countPanel.AddSource(Output(query, "Count"));

            SetPersistentString(Input(setParameter, "Key"), "GH_Area");
            SetPersistentString(Input(format, "Format"), "{0:F2}");

            var io = new GH_DocumentIO(document);
            if (!io.SaveQuiet(ghxPath))
                throw new InvalidOperationException("保存工作流 .ghx 失败：" + ghxPath);

            return "已生成工作流：" + ghxPath + Environment.NewLine +
                   "组件 " + document.Objects.Count + " 个；" +
                   "请把同目录 workflow.json 与 .ghx 放入 EasyBIM 工作流目录。" + Environment.NewLine +
                   "GH 初始化步骤：" + string.Join(" / ", initResult.Steps.ToArray());
        }

        /// <summary>
        /// selection-batch-parameter：Selection → Batch Set Parameter（Key/Value 输入）→ Panel。
        /// </summary>
        public static string BuildSelectionBatchParameterWorkflow(string ghxPath)
        {
            string initSteps;
            var document = CreateDocument(out initSteps);

            var documentComponent = CreateEasyBimComponent(document, "EasyBIM Document", DocumentGuid, 40, 80);
            var selection = CreateEasyBimComponent(document, "EasyBIM Selection", string.Empty, 320, 80);
            var batch = CreateEasyBimComponent(document, "EasyBIM Batch Set Parameter", string.Empty, 640, 80);

            var key = CreateStringInput(document, "Key", "GH_Area", "要写入的参数键", 40, 260);
            var value = CreateStringInput(document, "Value", "0", "统一写入的值", 40, 340);

            Connect(documentComponent, "Document", selection, "Document");
            Connect(documentComponent, "Document", batch, "Document");
            Connect(selection, "Elements", batch, "Elements");
            Connect(key, batch, "Keys");
            Connect(value, batch, "Values");

            AddPanel(document, "SuccessCount", 980, 80, Output(batch, "SuccessCount"));

            SaveWorkflow(document, ghxPath);

            return "已生成工作流：" + ghxPath + Environment.NewLine +
                   "组件 " + document.Objects.Count + " 个；模板 selection-batch-parameter。" + Environment.NewLine +
                   "GH 初始化步骤：" + initSteps;
        }

        /// <summary>
        /// layer-quantity：Layers → Query Elements(Layer) → Element Quantity → Mass Addition → Panel；
        /// 另带一条可选 Export 支路（Format → Export）。
        /// </summary>
        public static string BuildLayerQuantityWorkflow(string ghxPath)
        {
            string initSteps;
            var document = CreateDocument(out initSteps);

            var documentComponent = CreateEasyBimComponent(document, "EasyBIM Document", DocumentGuid, 40, 60);
            var layers = CreateEasyBimComponent(document, "EasyBIM Layers", string.Empty, 280, 60);
            var query = CreateEasyBimComponent(document, "EasyBIM Query Elements", QueryGuid, 520, 60);
            var quantity = CreateEasyBimComponent(document, "EasyBIM Element Quantity", string.Empty, 800, 60);
            var massAddition = CreateStandardComponent(document, "Mass Addition", 1100, 60);

            var units = CreateStringInput(document, "Units", "m", "面积/体积/长度输出单位：mm 或 m", 520, 260);

            Connect(documentComponent, "Document", layers, "Document");
            Connect(documentComponent, "Document", query, "Document");
            Connect(documentComponent, "Document", quantity, "Document");

            Connect(layers, "LayerNames", query, "Layer");
            Connect(query, "Elements", quantity, "Element");
            Connect(units, quantity, "Units");
            Connect(quantity, "Area", massAddition, "Values");

            AddPanel(document, "TotalArea", 1360, 60, Output(massAddition, "Result"));

            // 可选导出支路：Rows 来自逐构件面积，Headers 为固定表头，Path 由文本参数给出。
            var format = CreateStandardComponent(document, "Format", 1100, 260);
            SetPersistentString(Input(format, "Format"), "{0:F2}");
            Connect(quantity, "Area", format, "Values");

            var header = CreateStringInput(document, "AreaHeader", "Area", "导出表头", 800, 320);
            var exportPath = CreateStringInput(
                document,
                "ExportPath",
                Path.Combine(Path.GetTempPath(), LayerQuantityFileName.Replace(".ghx", ".csv")),
                "可选：导出 CSV 路径；清空或断开则不导出",
                800, 400);

            var export = CreateEasyBimComponent(document, "EasyBIM Export", string.Empty, 1360, 300);
            Connect(exportPath, export, "Path");
            Connect(header, export, "Headers");
            Connect(format, "Result", export, "Rows");

            SaveWorkflow(document, ghxPath);

            return "已生成工作流：" + ghxPath + Environment.NewLine +
                   "组件 " + document.Objects.Count + " 个；模板 layer-quantity。" + Environment.NewLine +
                   "GH 初始化步骤：" + initSteps;
        }

        /// <summary>
        /// missing-parameter-check：Query Elements → Filter Elements(not-exists) → 列出缺参 → Batch Set Parameter 补默认值 → Panel。
        /// </summary>
        public static string BuildMissingParameterCheckWorkflow(string ghxPath)
        {
            string initSteps;
            var document = CreateDocument(out initSteps);

            var documentComponent = CreateEasyBimComponent(document, "EasyBIM Document", DocumentGuid, 40, 60);
            var query = CreateEasyBimComponent(document, "EasyBIM Query Elements", QueryGuid, 300, 60);
            var filter = CreateEasyBimComponent(document, "EasyBIM Filter Elements", string.Empty, 600, 60);
            var elementParameters = CreateEasyBimComponent(document, "EasyBIM Element Parameters", string.Empty, 900, 60);
            var batch = CreateEasyBimComponent(document, "EasyBIM Batch Set Parameter", string.Empty, 900, 300);

            var category = CreateStringInput(document, "Category", "墙", "查询类别", 300, 240);
            var parameterKey = CreateStringInput(document, "ParameterKey", "GH_Area", "要检查/补齐的参数键", 600, 240);
            var defaultValue = CreateStringInput(document, "DefaultValue", "0", "缺失时补写的默认值", 900, 240);

            Connect(documentComponent, "Document", query, "Document");
            Connect(documentComponent, "Document", filter, "Document");
            Connect(documentComponent, "Document", elementParameters, "Document");
            Connect(documentComponent, "Document", batch, "Document");

            Connect(category, query, "Category");
            Connect(query, "Elements", filter, "Elements");
            Connect(parameterKey, filter, "ParameterKey");
            Connect(filter, "Elements", elementParameters, "Element");
            Connect(filter, "Elements", batch, "Elements");
            Connect(parameterKey, batch, "Keys");
            Connect(defaultValue, batch, "Values");

            SetPersistentString(Input(filter, "Operator"), "not-exists");

            AddPanel(document, "MissingCount", 1220, 60, Output(filter, "Count"));
            AddPanel(document, "ExistingKeys", 1220, 140, Output(elementParameters, "Keys"));
            AddPanel(document, "FilledCount", 1220, 300, Output(batch, "SuccessCount"));

            SaveWorkflow(document, ghxPath);

            return "已生成工作流：" + ghxPath + Environment.NewLine +
                   "组件 " + document.Objects.Count + " 个；模板 missing-parameter-check。" + Environment.NewLine +
                   "GH 初始化步骤：" + initSteps;
        }

        static GH_Document CreateDocument(out string initSteps)
        {
            var initResult = new GhRunResult();
            GhEngine.EnsureInitialized(new GhRunRequest { LoadExternalLibraries = true }, initResult);
            initSteps = string.Join(" / ", initResult.Steps.ToArray());

            return new GH_Document { Enabled = false };
        }

        static void SaveWorkflow(GH_Document document, string ghxPath)
        {
            if (string.IsNullOrEmpty(ghxPath))
                throw new ArgumentException("必须提供输出 .ghx 路径。", "ghxPath");

            var directory = Path.GetDirectoryName(ghxPath);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            var io = new GH_DocumentIO(document);
            if (!io.SaveQuiet(ghxPath))
                throw new InvalidOperationException("保存工作流 .ghx 失败：" + ghxPath);
        }

        static GH_Panel AddPanel(GH_Document document, string nickname, float x, float y, IGH_Param source)
        {
            var panel = new GH_Panel { NickName = nickname };
            panel.CreateAttributes();
            panel.Attributes.Pivot = new PointF(x, y);
            document.AddObject(panel, false, document.Objects.Count);

            if (source != null)
                panel.AddSource(source);

            return panel;
        }

        static IGH_Component CreateEasyBimComponent(
            GH_Document document,
            string name,
            string guid,
            float x,
            float y)
        {
            var proxy = Instances.ComponentServer.FindObjectByName(name, true, true);            if (proxy == null)
            {
                throw new InvalidOperationException(
                    "未找到 Grasshopper 组件“" + name + "”（GUID " + guid + "）。" +
                    "请先把 EasyBim.RhinoInside.Grasshopper.EasyBim.gha 及其依赖放入 " +
                    "Grasshopper Libraries 目录，重启 Rhino 后再运行本命令。");
            }

            if (proxy.Type != null &&
                proxy.Type.Name.IndexOf("Proxy", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                throw new InvalidOperationException(
                    "组件“" + name + "”当前是 proxy，说明 EasyBIM .gha 未正确加载。请检查 Libraries 目录与依赖 DLL。");
            }

            var component = proxy.CreateInstance() as IGH_Component;
            if (component == null)
                throw new InvalidOperationException("无法创建组件实例：" + name);

            component.CreateAttributes();
            component.Attributes.Pivot = new PointF(x, y);
            document.AddObject(component, false, document.Objects.Count);
            return component;
        }

        static IGH_Component CreateStandardComponent(
            GH_Document document,
            string name,
            float x,
            float y)
        {
            var proxy = Instances.ComponentServer.FindObjectByName(name, true, true);
            if (proxy == null)
            {
                throw new InvalidOperationException(
                    "未找到 Grasshopper 标准组件“" + name + "”。请确认 Rhino 自带 GH 组件库已加载。");
            }

            var component = proxy.CreateInstance() as IGH_Component;
            if (component == null)
                throw new InvalidOperationException("无法创建标准组件：" + name);

            component.CreateAttributes();
            component.Attributes.Pivot = new PointF(x, y);
            document.AddObject(component, false, document.Objects.Count);
            return component;
        }

        static Param_String CreateStringInput(
            GH_Document document,
            string name,
            string value,
            string description,
            float x,
            float y)
        {
            var parameter = new Param_String
            {
                Name = name,
                NickName = name,
                Description = description
            };

            parameter.CreateAttributes();
            parameter.SetPersistentData(new GH_String(value));
            parameter.Attributes.Pivot = new PointF(x, y);
            document.AddObject(parameter, false, document.Objects.Count);
            return parameter;
        }

        static void Connect(IGH_Component source, string outputName, IGH_Component target, string inputName)
        {
            Input(target, inputName).AddSource(Output(source, outputName));
        }

        static void Connect(IGH_Param source, IGH_Component target, string inputName)
        {
            Input(target, inputName).AddSource(source);
        }

        static IGH_Param Input(IGH_Component component, params string[] names)
        {
            return FindParam(component.Params.Input, component.Name, "输入", names);
        }

        static IGH_Param Output(IGH_Component component, params string[] names)
        {
            return FindParam(component.Params.Output, component.Name, "输出", names);
        }

        static IGH_Param FindParam(
            IList<IGH_Param> parameters,
            string componentName,
            string kind,
            string[] names)
        {
            for (var i = 0; i < parameters.Count; i++)
            {
                var parameter = parameters[i];
                for (var n = 0; n < names.Length; n++)
                {
                    if (NameEquals(parameter.Name, names[n]) ||
                        NameEquals(parameter.NickName, names[n]))
                    {
                        return parameter;
                    }
                }
            }

            var actual = new List<string>();
            for (var i = 0; i < parameters.Count; i++)
                actual.Add(parameters[i].NickName);

            throw new InvalidOperationException(
                "组件“" + componentName + "”缺少" + kind + " " + string.Join("/", names) +
                "；实际" + kind + "：" + string.Join(", ", actual.ToArray()));
        }

        static void SetPersistentString(IGH_Param parameter, string value)
        {
            var persistent = parameter as GH_PersistentParam<GH_String>;
            if (persistent == null)
            {
                throw new InvalidOperationException(
                    "参数“" + parameter.NickName + "”不是文本持久参数，无法写入 " + value + "。");
            }

            persistent.SetPersistentData(new GH_String(value));
        }

        static bool NameEquals(string value, string name)
        {
            return string.Equals(value, name, StringComparison.OrdinalIgnoreCase);
        }
    }
}
