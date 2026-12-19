using System;
using System.Collections.Generic;
using EasyBim.RhinoInside.Contracts;
using Grasshopper.Kernel;

namespace EasyBim.RhinoInside.Grasshopper.EasyBim.Components
{
    /// <summary>
    /// EasyBIM Export：把表头 + 行写成 CSV/JSON 文件。
    /// 序列化与错误处理在 EasyBimTableExport（无宿主依赖，harness 可验证）。
    /// </summary>
    public sealed class EasyBimExportComponent : EasyBimComponentBase
    {
        public EasyBimExportComponent()
            : base(
                "EasyBIM Export",
                "EB Export",
                "把 Headers + Rows 写成 CSV 或 JSON 文件，返回实际路径、行数与结果报告。")
        {
        }

        public override Guid ComponentGuid
        {
            get { return new Guid("4a9c3fa8-7ab4-4f0b-a93a-a88270ed76a1"); }
        }

        protected override void RegisterInputParams(GH_InputParamManager pManager)
        {
            pManager.AddTextParameter(
                "Path",
                "Path",
                "输出文件完整路径（含扩展名），例如 D:\\out\\walls.csv",
                GH_ParamAccess.item);

            pManager.AddTextParameter("Format", "Format", "导出格式：csv 或 json", GH_ParamAccess.item, "csv");

            pManager.AddTextParameter(
                "Headers",
                "Headers",
                "表头（列名）列表，至少一个",
                GH_ParamAccess.list);

            pManager.AddTextParameter(
                "Rows",
                "Rows",
                "行列表；每行用逗号或制表符分隔字段，字段数不足按空补齐、超出截断",
                GH_ParamAccess.list);
            pManager[3].Optional = true;
        }

        protected override void RegisterOutputParams(GH_OutputParamManager pManager)
        {
            pManager.AddTextParameter("Path", "Path", "实际写入的文件路径（失败时原样返回输入）", GH_ParamAccess.item);
            pManager.AddIntegerParameter("Count", "Count", "写入的数据行数（不含表头）", GH_ParamAccess.item);
            pManager.AddTextParameter("Report", "Report", "成功/失败摘要与可操作提示", GH_ParamAccess.item);
        }

        protected override void SolveSafe(IGH_DataAccess DA)
        {
            var path = string.Empty;
            var formatText = "csv";
            var headers = new List<string>();
            var rows = new List<string>();

            DA.GetData(0, ref path);
            DA.GetData(1, ref formatText);
            DA.GetDataList(2, headers);
            DA.GetDataList(3, rows);

            EasyBimExportFormat format;
            try
            {
                format = EasyBimTableExport.ParseFormat(formatText);
            }
            catch (ArgumentException exception)
            {
                DA.SetData(0, path);
                DA.SetData(1, 0);
                DA.SetData(2, exception.Message);
                AddRuntimeMessage(GH_RuntimeMessageLevel.Error, exception.Message);
                return;
            }

            // Path 为空视为“不导出”（可选支路），不当作失败；真正写失败仍然报错。
            if (string.IsNullOrEmpty((path ?? string.Empty).Trim()))
            {
                DA.SetData(0, string.Empty);
                DA.SetData(1, 0);
                DA.SetData(2, "Path 为空，已跳过导出（可选支路）。需要导出时请填写完整文件路径。");
                AddRuntimeMessage(
                    GH_RuntimeMessageLevel.Warning,
                    "Path 为空，未导出。需要导出 CSV/JSON 时请填写 Path（例如 D:\\out\\walls.csv）。");
                return;
            }

            var result = EasyBimTableExport.Write(path, format, headers, rows);

            DA.SetData(0, result.Path);
            DA.SetData(1, result.RowCount);
            DA.SetData(2, result.Message);

            if (!result.Success)
            {
                AddRuntimeMessage(GH_RuntimeMessageLevel.Error, result.Message);
                return;
            }

            if (rows.Count == 0)
            {
                AddRuntimeMessage(
                    GH_RuntimeMessageLevel.Warning,
                    "只写了表头，没有数据行。请把 Rows 连接到构件统计结果（例如 Format 后的面积列表）。");
            }
        }
    }
}
