using System;
using System.Collections.Generic;

namespace EasyBim.RhinoInside.Grasshopper
{
    /// <summary>
    /// 一次 GH 定义运行请求。
    /// </summary>
    public sealed class GhRunRequest
    {
        public GhRunRequest()
        {
            Inputs = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            OutputNickNames = new List<string>();
            LoadExternalLibraries = true;
            Bake = false;
        }

        /// <summary>.ghx 文件绝对路径。</summary>
        public string GhxPath { get; set; }

        /// <summary>
        /// 按输入端 NickName（或 Name）注入的数据。
        /// 数字滑杆走 GH_NumberSlider.TrySetSliderValue，其余输入走 Script_AddPersistentData。
        /// </summary>
        public Dictionary<string, object> Inputs { get; private set; }

        /// <summary>只读取这些输出参数 NickName；为空时读取所有顶层参数输出。</summary>
        public List<string> OutputNickNames { get; private set; }

        /// <summary>是否把输出几何 Bake 到当前 Rhino 文档。</summary>
        public bool Bake { get; set; }

        /// <summary>
        /// 是否加载 Rhino 安装目录与 AppData 下的 .gha 组件库。
        /// Rhino 8 的标准几何组件（Construct Box 等）位于外部 .gha，关闭后定义会出现 proxy。
        /// </summary>
        public bool LoadExternalLibraries { get; set; }
    }
}
