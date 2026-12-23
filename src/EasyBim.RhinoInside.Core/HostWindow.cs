using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Interop;

namespace EasyBim.RhinoInside.Core
{
    /// <summary>
    /// 宿主窗口句柄探测：Rhino.Inside 需要把 Rhino 窗口挂到宿主主窗口下。
    /// </summary>
    public static class HostWindow
    {
        public static IntPtr GetHandle()
        {
            try
            {
                var mainWindow = Application.Current == null ? null : Application.Current.MainWindow;
                if (mainWindow != null)
                {
                    var helper = new WindowInteropHelper(mainWindow);
                    if (helper.Handle != IntPtr.Zero)
                        return helper.Handle;
                }

                return Process.GetCurrentProcess().MainWindowHandle;
            }
            catch (Exception exception)
            {
                EasyBimLog.WriteException("HostWindow.GetHandle", exception);
                return IntPtr.Zero;
            }
        }
    }
}
