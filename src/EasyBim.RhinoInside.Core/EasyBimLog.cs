using System;
using System.IO;
using System.Text;

namespace EasyBim.RhinoInside.Core
{
    /// <summary>
    /// M0 阶段的最小文件日志，避免宿主没有控制台时丢失启动/失败信息。
    /// </summary>
    public static class EasyBimLog
    {
        static readonly object Sync = new object();

        public static string DirectoryPath
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "RhinoInsideEasyBIM",
                    "logs");
            }
        }

        public static string Write(string category, string message)
        {
            try
            {
                lock (Sync)
                {
                    Directory.CreateDirectory(DirectoryPath);
                    var file = Path.Combine(DirectoryPath, "m0-" + DateTime.Now.ToString("yyyyMMdd") + ".log");
                    var line = string.Format(
                        "[{0:yyyy-MM-dd HH:mm:ss.fff}] [{1}] {2}{3}",
                        DateTime.Now,
                        category,
                        message,
                        Environment.NewLine);
                    File.AppendAllText(file, line, Encoding.UTF8);
                    return file;
                }
            }
            catch
            {
                // M0 日志失败不能影响主流程。
                return string.Empty;
            }
        }

        public static string WriteException(string category, Exception exception)
        {
            return Write(category, exception == null ? "null" : exception.ToString());
        }
    }
}
