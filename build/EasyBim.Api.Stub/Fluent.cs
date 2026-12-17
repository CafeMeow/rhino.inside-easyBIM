// 编译占位：EasyBIM 使用 Fluent Ribbon 控件，仅复刻 M0 需要的成员。
namespace Fluent
{
    public enum TextAlignType
    {
        Top,
        Bottom,
        Center
    }

    public class RibbonTabItem
    {
        public object Header { get; set; }
    }

    public class RibbonGroupBox
    {
        public object Header { get; set; }
    }
}
