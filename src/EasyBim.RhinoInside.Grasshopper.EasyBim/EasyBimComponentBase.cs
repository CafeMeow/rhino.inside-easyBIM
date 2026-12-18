using System;
using EasyBim.RhinoInside.Contracts;
using Grasshopper.Kernel;

namespace EasyBim.RhinoInside.Grasshopper.EasyBim
{
    /// <summary>
    /// EasyBIM GH 组件基类：统一分类、异常展示与可操作错误。
    /// 子类只实现 SolveSafe；所有异常都会变成红色 RuntimeError，而不是静默输出空值。
    /// </summary>
    public abstract class EasyBimComponentBase : GH_Component
    {
        protected EasyBimComponentBase(string name, string nickname, string description)
            : base(name, nickname, description, "EasyBIM", "EasyBIM")
        {
        }

        protected sealed override void SolveInstance(IGH_DataAccess DA)
        {
            try
            {
                SolveSafe(DA);
            }
            catch (EasyBimGatewayException exception)
            {
                AddRuntimeMessage(GH_RuntimeMessageLevel.Error, exception.Message);
            }
            catch (Exception exception)
            {
                AddRuntimeMessage(
                    GH_RuntimeMessageLevel.Error,
                    "EasyBIM 组件执行失败：" + exception.Message);
            }
        }

        protected abstract void SolveSafe(IGH_DataAccess DA);

        /// <summary>把列表拼成报告文本；空列表返回“无”。</summary>
        protected static string JoinOrNone(System.Collections.Generic.IEnumerable<string> values)
        {
            if (values == null)
                return "无";

            var text = string.Join(", ", new System.Collections.Generic.List<string>(values).ToArray());
            return string.IsNullOrEmpty(text) ? "无" : text;
        }
    }
}
