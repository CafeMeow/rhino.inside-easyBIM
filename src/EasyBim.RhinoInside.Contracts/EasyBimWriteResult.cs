using System;

namespace EasyBim.RhinoInside.Contracts
{
    /// <summary>
    /// 结构化写结果。所有写方法都必须返回该类型，不向 GH 抛裸异常。
    /// </summary>
    public class EasyBimWriteResult
    {
        protected EasyBimWriteResult(bool success, EasyBimGatewayErrorCode code, string message)
        {
            Success = success;
            Code = code;
            Message = message ?? string.Empty;
        }

        public bool Success { get; }

        public EasyBimGatewayErrorCode Code { get; }

        public string Message { get; }

        public static EasyBimWriteResult Ok(string message)
        {
            return new EasyBimWriteResult(true, EasyBimGatewayErrorCode.None, message);
        }

        public static EasyBimWriteResult Fail(EasyBimGatewayErrorCode code, string message)
        {
            return new EasyBimWriteResult(false, code, message);
        }

        public override string ToString()
        {
            return (Success ? "成功" : "失败[" + Code + "]") +
                   (string.IsNullOrEmpty(Message) ? string.Empty : "：" + Message);
        }
    }

    /// <summary>带构件返回值的结构化写结果（创建/变换/按 UniqueId 查找）。</summary>
    public sealed class EasyBimElementResult : EasyBimWriteResult
    {
        EasyBimElementResult(
            bool success,
            EasyBimGatewayErrorCode code,
            string message,
            EasyBimElementRef element)
            : base(success, code, message)
        {
            Element = element;
        }

        public EasyBimElementRef Element { get; }

        public static EasyBimElementResult Ok(EasyBimElementRef element, string message)
        {
            return new EasyBimElementResult(
                true,
                EasyBimGatewayErrorCode.None,
                message,
                element);
        }

        public static new EasyBimElementResult Fail(EasyBimGatewayErrorCode code, string message)
        {
            return new EasyBimElementResult(false, code, message, null);
        }
    }
}
