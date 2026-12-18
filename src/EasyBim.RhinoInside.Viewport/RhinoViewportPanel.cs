using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using EasyBim.RhinoInside.Core;

namespace EasyBim.RhinoInside.Viewport
{
    /// <summary>
    /// Rhino 视口面板：可放进任意 WPF 容器（EasyBIM 日后提供停靠 API 时直接复用），
    /// 当前 spike 由 <see cref="RhinoViewportWindow"/> 承载。
    /// 首次显示时异步启动 RhinoCore，避免冷启动 10s+ 阻塞宿主 UI。
    /// </summary>
    public sealed class RhinoViewportPanel : UserControl, IDisposable
    {
        readonly TextBlock statusText;
        readonly Button resetButton;
        readonly Border hostContainer;

        RhinoViewportHost host;
        bool loaded;
        bool disposed;
        int loadVersion;

        public RhinoViewportPanel()
        {
            statusText = new TextBlock
            {
                Text = "尚未启动 Rhino.Inside。",
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(8, 0, 8, 0)
            };

            resetButton = new Button
            {
                Content = "重置视图",
                Padding = new Thickness(12, 2, 12, 2),
                Margin = new Thickness(0, 2, 8, 2),
                IsEnabled = false
            };
            resetButton.Click += OnResetClick;

            var toolbar = new DockPanel { LastChildFill = true };
            DockPanel.SetDock(resetButton, Dock.Right);
            toolbar.Children.Add(resetButton);
            toolbar.Children.Add(statusText);

            hostContainer = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0x20, 0x20, 0x20)),
                MinHeight = 120
            };

            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            Grid.SetRow(toolbar, 0);
            Grid.SetRow(hostContainer, 1);
            root.Children.Add(toolbar);
            root.Children.Add(hostContainer);

            Content = root;

            Loaded += OnLoaded;
            Unloaded += OnUnloaded;
            RhinoHost.Stopping += OnRhinoHostStopping;
        }

        /// <summary>启动 RhinoCore 时使用的宿主窗口句柄；未设置时自动取所在窗口。</summary>
        public IntPtr OwnerWindowHandle { get; set; }

        async void OnLoaded(object sender, RoutedEventArgs e)
        {
            if (loaded || disposed)
                return;

            loaded = true;
            var version = ++loadVersion;
            SetStatus("正在启动 / 连接 Rhino.Inside…", Brushes.Goldenrod);

            var ownerHandle = OwnerWindowHandle != IntPtr.Zero
                ? OwnerWindowHandle
                : ResolveOwnerHandle();

            try
            {
                // 冷启动实测约 13.5s；放到线程池，RhinoHost 内部会编组到 Rhino UI 线程。
                var info = await Task.Run(() =>
                {
                    var start = RhinoHost.Start(ownerHandle);
                    if (!start.Success)
                        throw new InvalidOperationException(start.Message, start.Error);

                    return RhinoViewportSession.Prepare();
                }).ConfigureAwait(true);

                if (disposed || !loaded || version != loadVersion)
                    return;

                host = new RhinoViewportHost();
                host.AttachFailed += OnAttachFailed;
                hostContainer.Child = host;

                resetButton.IsEnabled = true;
                SetStatus(
                    "Rhino 视口已连接：" + info.Title + "（左键旋转 / 右键平移 / 滚轮缩放）",
                    Brushes.LightGreen);
                EasyBimLog.Write("ViewportPanel", "面板已连接 Rhino 视口。");
            }
            catch (Exception exception)
            {
                EasyBimLog.WriteException("ViewportPanel.Start", exception);
                SetStatus("Rhino 视口启动失败：" + exception.Message, Brushes.IndianRed);
            }
        }

        void OnUnloaded(object sender, RoutedEventArgs e)
        {
            // 面板被关闭/移出视觉树：摘挂视口，但保留 RhinoView 供下次复用。
            loaded = false;
            loadVersion++;
            DetachHost();
        }

        void OnResetClick(object sender, RoutedEventArgs e)
        {
            try
            {
                RhinoViewportSession.ZoomExtents();
            }
            catch (Exception exception)
            {
                EasyBimLog.WriteException("ViewportPanel.ZoomExtents", exception);
            }
        }

        void OnAttachFailed(object sender, EventArgs e)
        {
            var error = host == null ? null : host.AttachError;
            SetStatus(
                "Rhino 视口挂载失败：" + (error == null ? "未知错误" : error.Message),
                Brushes.IndianRed);
        }

        void OnRhinoHostStopping(object sender, EventArgs e)
        {
            // 在 Rhino UI 线程上同步摘挂，避免 RhinoCore 释放时销毁仍挂在面板里的视口 HWND。
            var current = host;
            if (current != null)
                current.DetachNow();
        }

        IntPtr ResolveOwnerHandle()
        {
            var window = Window.GetWindow(this);
            if (window != null)
                return new WindowInteropHelper(window).Handle;

            var main = Application.Current == null ? null : Application.Current.MainWindow;
            return main == null ? IntPtr.Zero : new WindowInteropHelper(main).Handle;
        }

        void SetStatus(string text, Brush brush)
        {
            statusText.Text = text;
            statusText.Foreground = brush;
        }

        void DetachHost()
        {
            resetButton.IsEnabled = false;

            var current = host;
            host = null;

            if (current == null)
                return;

            current.AttachFailed -= OnAttachFailed;
            hostContainer.Child = null;

            try
            {
                current.Dispose();
            }
            catch (Exception exception)
            {
                EasyBimLog.WriteException("ViewportPanel.DetachHost", exception);
            }
        }

        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;
            RhinoHost.Stopping -= OnRhinoHostStopping;
            DetachHost();
        }
    }
}
