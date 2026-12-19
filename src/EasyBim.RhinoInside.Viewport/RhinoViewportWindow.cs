using System;
using System.Windows;
using System.Windows.Interop;
using EasyBim.RhinoInside.Core;

namespace EasyBim.RhinoInside.Viewport
{
    /// <summary>
    /// spike 用的 Rhino 视口工具窗口。EasyBIM 目前公开 API 只有 Ribbon，没有停靠面板契约，
    /// 因此先用无任务栏、归属 EasyBIM 主窗口的 WPF 工具窗承载；面板本身可直接改为停靠内容。
    /// </summary>
    public sealed class RhinoViewportWindow : Window
    {
        readonly RhinoViewportPanel panel;

        public RhinoViewportWindow(IntPtr ownerWindowHandle)
        {
            Title = "Rhino 视口 - easyBIM (spike)";
            Width = 960;
            Height = 640;
            MinWidth = 480;
            MinHeight = 320;
            ShowInTaskbar = false;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;

            panel = new RhinoViewportPanel { OwnerWindowHandle = ownerWindowHandle };
            Content = panel;

            if (ownerWindowHandle != IntPtr.Zero)
            {
                try
                {
                    new WindowInteropHelper(this).Owner = ownerWindowHandle;
                }
                catch (Exception exception)
                {
                    EasyBimLog.WriteException("ViewportWindow.Owner", exception);
                }
            }

            Closed += OnClosed;
            RhinoHost.Stopping += OnRhinoHostStopping;
        }

        /// <summary>在调用方 UI 线程上显示工具窗口。</summary>
        public static RhinoViewportWindow ShowWindow(IntPtr ownerWindowHandle)
        {
            var window = new RhinoViewportWindow(ownerWindowHandle);
            window.Show();
            return window;
        }

        void OnClosed(object sender, EventArgs e)
        {
            RhinoHost.Stopping -= OnRhinoHostStopping;
            panel.Dispose();
        }

        void OnRhinoHostStopping(object sender, EventArgs e)
        {
            // RhinoCore 释放前关闭工具窗；BeginInvoke 避免在 Rhino UI 线程上直接操作 WPF 窗口。
            try
            {
                Dispatcher.BeginInvoke(new Action(Close));
            }
            catch (Exception exception)
            {
                EasyBimLog.WriteException("ViewportWindow.Stopping", exception);
            }
        }
    }
}
