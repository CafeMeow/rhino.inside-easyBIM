using System;
using System.IO;
using System.Reflection;
using EBAPI.Core;
using EasyBim.RhinoInside.Core;
using Fluent;
using GuiDB;

namespace EasyBim.RhinoInside.Addin
{
    /// <summary>
    /// EasyBIM 插件入口。PluginsConfig 中 EntryClass = EasyBim.RhinoInside.Addin.EasyBimPlugin。
    /// 命名空间必须与程序集名一致。
    /// </summary>
    public sealed class EasyBimPlugin : IExternalApplication
    {
        const string TabName = "Rhino.Inside";
        const string CommandAssemblyFileName = "EasyBim.RhinoInside.Commands.dll";
        const string GhEditorAssemblyFileName = "EasyBim.RhinoInside.GhEditor.dll";
        const string M0CommandName = "EasyBim.RhinoInside.Commands.M0BrepToMeshCommand";
        const string GhCommandName = "EasyBim.RhinoInside.Commands.RunGhDefinitionCommand";
        const string WorkflowCommandName = "EasyBim.RhinoInside.Commands.GhWorkflowCommand";
        const string GhEditorCommandName = "EasyBim.RhinoInside.GhEditor.GhEditorCommand";
        const string ViewportCommandName = "EasyBim.RhinoInside.Commands.ShowRhinoViewportCommand";
        const string IconUri = "pack://application:,,,/GuiUI;component/images/A_01.png";

        public Result OnStartup(ExternalCommandData commandData)
        {
            try
            {
                var ribbon = commandData.UI.Ribbon;

                var tab = new RibbonTabItem { Header = TabName };
                ribbon.AddTab(tab);

                var group = new RibbonGroupBox { Header = "M0 验证" };
                ribbon.AddButton(
                    group,
                    "Brep 转 Mesh",
                    M0CommandName,
                    IconUri,
                    TextAlignType.Bottom,
                    "启动 Rhino.Inside 并执行一次 Brep→Mesh 验证");
                ribbon.AddButton(
                    group,
                    "运行 GH 定义",
                    GhCommandName,
                    IconUri,
                    TextAlignType.Bottom,
                    "选择 .ghx，在插件进程内 headless 运行 Grasshopper 并 Bake 输出几何");
                ribbon.AddButton(
                    group,
                    "GH 工作流",
                    WorkflowCommandName,
                    IconUri,
                    TextAlignType.Bottom,
                    "从工作流列表选择一个带 EasyBIM 电池的 .ghx，填写输入并运行，可选 Bake");
                ribbon.AddButton(
                    group,
                    "GH 编辑器",
                    GhEditorCommandName,
                    IconUri,
                    TextAlignType.Bottom,
                    "在 EasyBIM 内打开 Grasshopper 编辑器（spike），可加载/保存 .ghx 并触发 NewSolution");
                ribbon.AddGroup(tab.Header.ToString(), group, true);

                var viewportGroup = new RibbonGroupBox { Header = "视口" };
                ribbon.AddButton(
                    viewportGroup,
                    "Rhino 视口面板",
                    ViewportCommandName,
                    IconUri,
                    TextAlignType.Bottom,
                    "打开 Rhino 视口工具窗（spike，可后续改为停靠面板）");
                ribbon.AddGroup(tab.Header.ToString(), viewportGroup, true);

                EasyBimLog.Write("Addin", "OnStartup 完成：已注册 Ribbon 选项卡。");
                return Result.Succeeded;
            }
            catch (Exception exception)
            {
                EasyBimLog.WriteException("Addin.OnStartup", exception);
                return Result.Failed;
            }
        }

        public Result OnProLoad(ExternalCommandData commandData)
        {
            try
            {
                LoadCommandAssembly(commandData);
                return Result.Succeeded;
            }
            catch (Exception exception)
            {
                EasyBimLog.WriteException("Addin.OnProLoad", exception);
                return Result.Failed;
            }
        }

        public Result OnProClosed(ExternalCommandData commandData)
        {
            return Result.Succeeded;
        }

        public Result OnShutdown(ExternalCommandData commandData)
        {
            try
            {
                RhinoHost.Stop();
            }
            catch (Exception exception)
            {
                EasyBimLog.WriteException("Addin.OnShutdown", exception);
            }

            return Result.Succeeded;
        }

        static void LoadCommandAssembly(ExternalCommandData commandData)
        {
            var directory = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? string.Empty;
            var fallbackDirectory = directory;

            if (commandData != null && commandData.AppInfo != null)
                fallbackDirectory = Path.Combine(commandData.AppInfo.SoftPath, "Plugins", "RhinoInsideEasyBIM");

            LoadCommandAssemblyFile(Path.Combine(directory, CommandAssemblyFileName), fallbackDirectory);

            // GH 编辑器 spike：独立程序集，单独注册命令（缺失时只记录日志，不影响其他功能）。
            LoadCommandAssemblyFile(Path.Combine(directory, GhEditorAssemblyFileName), fallbackDirectory);
        }

        static void LoadCommandAssemblyFile(string path, string fallbackDirectory)
        {
            if (!File.Exists(path))
                path = Path.Combine(fallbackDirectory, Path.GetFileName(path));

            var loaded = APIAssemblyManager.LoadCommandAssembly(path);
            EasyBimLog.Write(
                "Addin",
                "LoadCommandAssembly(" + path + ") => " + loaded);
        }
    }
}
