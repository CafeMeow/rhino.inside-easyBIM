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

        static IGH_Component CreateEasyBimComponent(
            GH_Document document,
            string name,
            string guid,
            float x,
            float y)
        {
            var proxy = Instances.ComponentServer.FindObjectByName(name, true, true);
            if (proxy == null)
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
