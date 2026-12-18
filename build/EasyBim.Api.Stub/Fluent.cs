// 编译占位：EasyBIM 使用 Fluent Ribbon 控件，仅复刻 M0 需要的成员。
// 注意：TextAlignType 的真实定义在 GuiDB 命名空间，见 EBAPI.Enums.cs 占位。
namespace Fluent
{
    public class RibbonTabItem
    {
        public object Header { get; set; }
    }

    public class RibbonGroupBox
    {
        public object Header { get; set; }
    }
}
