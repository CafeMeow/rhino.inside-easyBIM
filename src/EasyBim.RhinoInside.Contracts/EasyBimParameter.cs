namespace EasyBim.RhinoInside.Contracts
{
    /// <summary>
    /// 构件参数键值对。
    /// [待确认] 公开资料只确认“属性读取统一走 GetElementProperties 字典”，
    /// 未给出返回类型与是否包含系统属性；适配器实现时需在 Windows 真机核对。
    /// </summary>
    public sealed class EasyBimParameter
    {
        public EasyBimParameter(string key, string value)
        {
            Key = key ?? string.Empty;
            Value = value ?? string.Empty;
        }

        public string Key { get; }

        public string Value { get; }

        public override string ToString()
        {
            return Key + "=" + Value;
        }
    }
}
