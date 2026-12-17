// 编译占位：签名与 gitee.com/eb-worker/easybim-api 示例保持一致，仅用于无 EasyBIM 环境的编译校验。
using System.Collections.Generic;
using EBAPI.Enums;
using Fluent;

namespace EBAPI.Core
{
    public interface IExternalApplication
    {
        Result OnStartup(ExternalCommandData commandData);

        Result OnProLoad(ExternalCommandData commandData);

        Result OnProClosed(ExternalCommandData commandData);

        Result OnShutdown(ExternalCommandData commandData);
    }

    public interface IExternalCommand
    {
        Result Execute(ExternalCommandData commandData);
    }

    public sealed class ExternalCommandData
    {
        public UserInterface UI;

        public Document Document;

        public ApplicationInfo AppInfo;
    }

    public sealed class UserInterface
    {
        public Ribbon Ribbon;
    }

    public sealed class ApplicationInfo
    {
        public string Version { get; set; }

        public string SoftPath { get; set; }
    }

    public sealed class Document
    {
    }

    public sealed class Ribbon
    {
        readonly List<object> tabs = new List<object>();

        public void AddTab(RibbonTabItem tab)
        {
            tabs.Add(tab);
        }

        public void AddButton(RibbonGroupBox groupBox, string text, string command, string icon, TextAlignType textAlign, string toolTip)
        {
        }

        public void AddGroup(string tabName, RibbonGroupBox groupBox, bool makeVisible)
        {
        }
    }

    public static class APIAssemblyManager
    {
        public static bool LoadCommandAssembly(string path)
        {
            return true;
        }

        public static bool LoadElementAssembly(string path)
        {
            return true;
        }
    }
}
