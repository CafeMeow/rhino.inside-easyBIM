using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace EasyBim.RhinoInside.Contracts
{
    /// <summary>
    /// EasyBIM 视图（RIR 风格上下文）。
    /// 公开签名只确认 GetViews(ViewFilter)、GetViewByUniqueId/Name；View 自身字段需真机核对。
    /// </summary>
    public sealed class EasyBimView
    {
        public EasyBimView(string viewId, string name, string viewType, bool isActive)
        {
            ViewId = viewId ?? string.Empty;
            Name = name ?? string.Empty;
            ViewType = viewType ?? string.Empty;
            IsActive = isActive;
        }

        /// <summary>View.UniqueId（稳定键）。</summary>
        public string ViewId { get; }

        public string Name { get; }

        /// <summary>视图类型显示名。[待确认] View 类型枚举/属性名。</summary>
        public string ViewType { get; }

        public bool IsActive { get; }

        public override string ToString()
        {
            return Name + " [" + ViewId + "]" + (IsActive ? "（活动）" : string.Empty);
        }
    }

    /// <summary>
    /// 标高。公开能力清单没有独立的 Level 枚举条目，只有楼层视图的 TopLevel/BotLevel。
    /// [待确认] 是否应通过 GuiDB.Level/楼层视图反推。
    /// </summary>
    public sealed class EasyBimLevel
    {
        public EasyBimLevel(string levelId, string name, double elevation)
        {
            LevelId = levelId ?? string.Empty;
            Name = name ?? string.Empty;
            Elevation = elevation;
        }

        public string LevelId { get; }

        public string Name { get; }

        /// <summary>标高（mm）。</summary>
        public double Elevation { get; }
    }

    /// <summary>轴网。公开能力清单没有独立轴网枚举条目，[待确认] 数据来源。</summary>
    public sealed class EasyBimGrid
    {
        public EasyBimGrid(string name, EasyBimCurveData curve)
        {
            Name = name ?? string.Empty;
            Curve = curve;
        }

        public string Name { get; }

        public EasyBimCurveData Curve { get; }
    }

    /// <summary>
    /// 类别。公开资料没有“类别”独立实体，当前由图元类型/类名归并。
    /// [待确认] ClassName/ClassCName 与类别的稳定映射。
    /// </summary>
    public sealed class EasyBimCategory
    {
        public EasyBimCategory(string name, string discipline, int typeCount)
        {
            Name = name ?? string.Empty;
            Discipline = discipline ?? string.Empty;
            TypeCount = typeCount;
        }

        public string Name { get; }

        public string Discipline { get; }

        public int TypeCount { get; }
    }

    /// <summary>图元类型（DbElementType）及其默认参数。</summary>
    public sealed class EasyBimElementTypeInfo
    {
        public EasyBimElementTypeInfo(
            string typeId,
            string name,
            string category,
            IEnumerable<EasyBimParameter> parameters)
        {
            TypeId = typeId ?? string.Empty;
            Name = name ?? string.Empty;
            Category = category ?? string.Empty;

            var list = new List<EasyBimParameter>();
            if (parameters != null)
            {
                foreach (var parameter in parameters)
                {
                    if (parameter != null)
                        list.Add(parameter);
                }
            }

            Parameters = new ReadOnlyCollection<EasyBimParameter>(list);
        }

        public string TypeId { get; }

        public string Name { get; }

        public string Category { get; }

        public IReadOnlyList<EasyBimParameter> Parameters { get; }
    }

    /// <summary>选择集写入模式（EBC.UI.SELECTION 只公开 Clear/Add，Remove 需适配器模拟）。</summary>
    public enum EasyBimSelectionMode
    {
        Replace = 0,
        Add = 1,
        Remove = 2
    }

    /// <summary>选择集写入结果，带操作后的选择数量。</summary>
    public sealed class EasyBimSelectionEditResult : EasyBimWriteResult
    {
        EasyBimSelectionEditResult(
            bool success,
            EasyBimGatewayErrorCode code,
            string message,
            int count)
            : base(success, code, message)
        {
            Count = count;
        }

        public int Count { get; }

        public static EasyBimSelectionEditResult Ok(int count, string message)
        {
            return new EasyBimSelectionEditResult(
                true,
                EasyBimGatewayErrorCode.None,
                message,
                count);
        }

        public static new EasyBimSelectionEditResult Fail(
            EasyBimGatewayErrorCode code,
            string message)
        {
            return new EasyBimSelectionEditResult(false, code, message, 0);
        }
    }
}
