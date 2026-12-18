using System;
using System.Collections.Generic;
using System.IO;
using Grasshopper;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Parameters;
using Grasshopper.Kernel.Special;
using Grasshopper.Kernel.Types;
using Rhino.Geometry;

namespace EasyBim.RhinoInside.Grasshopper
{
    /// <summary>
    /// 用 GH 自身 API 构建最小示例定义：Number Slider → Construct Box → Geometry 参数。
    /// 这样 samples/gh 下的 .ghx 由当前 GH 版本序列化，不需要手工编写 XML。
    /// </summary>
    internal static class GhSampleBuilder
    {
        const string ConstructBoxComponentName = "Construct Box";
        const string OutputParameterNickName = "OUT";
        const decimal DefaultSize = 20m;

        internal static void CreateMinimalBox(string path)
        {
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            var document = new GH_Document();
            document.Enabled = false;

            var slider = CreateSizeSlider(document);

            var proxy = Instances.ComponentServer.FindObjectByName(ConstructBoxComponentName, true, true);
            if (proxy == null)
            {
                throw new InvalidOperationException(
                    "未找到 \"" + ConstructBoxComponentName + "\" 组件。请确认 Rhino 安装完整，" +
                    "且 GH 组件库已加载（本工具会加载外部 .gha）。");
            }

            var component = proxy.CreateInstance() as IGH_Component;
            if (component == null)
            {
                throw new InvalidOperationException(
                    "\"" + ConstructBoxComponentName + "\" 代理无法创建组件实例（类型：" +
                    (proxy.Type == null ? "未知" : proxy.Type.FullName) + "）。");
            }

            component.CreateAttributes();
            document.AddObject(component, false, document.Objects.Count);

            var output = new Param_Geometry();
            output.CreateAttributes();
            output.NickName = OutputParameterNickName;
            document.AddObject(output, false, document.Objects.Count);

            // Construct Box 的 Plane 输入没有上游会报 “failed to collect data”，这里注入 World XY；
            // 其余数值输入（X/Y/Z）接到同一个尺寸滑杆。
            IGH_Param planeInput = null;
            var numericInputs = new List<IGH_Param>();
            for (var i = 0; i < component.Params.Input.Count; i++)
            {
                var input = component.Params.Input[i];
                if (input.Name != null && input.Name.IndexOf("Plane", StringComparison.OrdinalIgnoreCase) >= 0)
                    planeInput = input;
                else
                    numericInputs.Add(input);
            }

            if (planeInput != null)
                AttachWorldXyPlane(planeInput);

            for (var i = 0; i < numericInputs.Count; i++)
                numericInputs[i].AddSource(slider);

            output.AddSource(component.Params.Output[0]);

            var io = new GH_DocumentIO(document);
            if (!io.SaveQuiet(path))
                throw new InvalidOperationException("保存示例 .ghx 失败：" + path);
        }

        static void AttachWorldXyPlane(IGH_Param input)
        {
            var persistent = input as GH_PersistentParam<GH_Plane>;
            if (persistent == null)
            {
                throw new InvalidOperationException(
                    "Construct Box 的 Plane 输入不是可持久化参数（" + input.GetType().Name +
                    "），无法注入 World XY 平面。");
            }

            persistent.SetPersistentData(new GH_Plane(Plane.WorldXY));
        }

        static GH_NumberSlider CreateSizeSlider(GH_Document document)
        {
            var slider = new GH_NumberSlider();
            slider.CreateAttributes();
            slider.NickName = "Size";
            slider.Slider.Minimum = 1m;
            slider.Slider.Maximum = 100m;

            if (!slider.TrySetSliderValue(DefaultSize))
                slider.SetSliderValue(DefaultSize);

            slider.Slider.FixValue();
            document.AddObject(slider, false, document.Objects.Count);
            return slider;
        }
    }
}
