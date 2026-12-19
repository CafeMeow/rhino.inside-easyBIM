using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using EasyBim.RhinoInside.Core;
using Microsoft.Win32;
using WinForms = System.Windows.Forms;
using WinFormsIntegration = System.Windows.Forms.Integration;

namespace EasyBim.RhinoInside.GhEditor
{
    /// <summary>
    /// 「GH 编辑器」spike 窗口：工具栏 + Grasshopper 编辑器宿主 + 状态栏。
    ///
    /// 线程要求：窗口与 GH_DocumentEditor 都必须在 Rhino UI 线程（RhinoCore 所在 STA）创建，
    /// 因此本窗口由 GhEditorCommand 经 RhinoUiThread 打开，而不是 EasyBIM 主 WPF 线程。
    /// 纯代码 WPF（无 XAML），WinForms 互操作只用 WindowsFormsHost + Panel。
    /// </summary>
    public sealed class GhEditorWindow : Window
    {
        const string OpenFilter =
            "Grasshopper 定义 (*.ghx;*.gh)|*.ghx;*.gh|所有文件 (*.*)|*.*";

        readonly WinForms.Panel panel = new WinForms.Panel
        {
            Dock = WinForms.DockStyle.Fill,
            BackColor = System.Drawing.Color.White
        };

        readonly WinFormsIntegration.WindowsFormsHost host =
            new WinFormsIntegration.WindowsFormsHost();

        readonly TextBlock statusText = new TextBlock();
        readonly TextBlock messageText = new TextBlock();
        readonly TextBlock fallbackText = new TextBlock();
        readonly Border fallbackBorder = new Border();
        readonly Button openButton = new Button();
        readonly Button saveButton = new Button();
        readonly Button saveAsButton = new Button();
        readonly Button newButton = new Button();
        readonly Button solveButton = new Button();

        GhEditorSession session;
        bool closing;

        public GhEditorWindow(IntPtr ownerWindowHandle)
        {
            Title = "GH 编辑器 - easyBIM (spike)";
            Width = 1200;
            Height = 860;
            MinWidth = 720;
            MinHeight = 480;
            ShowInTaskbar = false;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;

            Content = BuildLayout();
            host.Child = panel;

            if (ownerWindowHandle != IntPtr.Zero)
            {
                try
                {
                    new WindowInteropHelper(this).Owner = ownerWindowHandle;
                }
                catch (Exception exception)
                {
                    EasyBimLog.WriteException("GhEditorWindow.Owner", exception);
                }
            }

            // Background 优先级让窗口先完成首帧绘制，再执行可能耗时数秒的 GH 程序集加载。
            Loaded += delegate
            {
                Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(InitializeEditor));
            };
            Closed += OnClosed;
            RhinoHost.Stopping += OnRhinoHostStopping;
        }

        UIElement BuildLayout()
        {
            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            root.Children.Add(BuildToolbar());

            var body = new Grid();
            body.Children.Add(host);

            fallbackText.TextWrapping = TextWrapping.Wrap;
            fallbackText.Foreground = Brushes.DimGray;
            fallbackText.Margin = new Thickness(24);
            fallbackText.Text = "Grasshopper 编辑器未嵌入。";
            fallbackBorder.Background = Brushes.WhiteSmoke;
            fallbackBorder.Child = fallbackText;
            fallbackBorder.Visibility = Visibility.Collapsed;
            body.Children.Add(fallbackBorder);

            Grid.SetRow(body, 1);
            root.Children.Add(body);

            messageText.TextWrapping = TextWrapping.Wrap;
            messageText.Margin = new Thickness(10, 6, 10, 0);
            messageText.Foreground = Brushes.DarkOrange;
            Grid.SetRow(messageText, 2);
            root.Children.Add(messageText);

            statusText.TextWrapping = TextWrapping.Wrap;
            statusText.Margin = new Thickness(10, 6, 10, 8);
            statusText.Foreground = Brushes.DimGray;
            statusText.Text = "正在准备 …";
            Grid.SetRow(statusText, 3);
            root.Children.Add(statusText);

            return root;
        }

        UIElement BuildToolbar()
        {
            var toolbar = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(8, 8, 8, 6)
            };

            openButton.Content = "打开 .ghx";
            openButton.Width = 96;
            openButton.IsEnabled = false;
            openButton.Click += delegate { OpenDefinition(); };
            toolbar.Children.Add(openButton);

            saveButton.Content = "保存";
            saveButton.Width = 76;
            saveButton.Margin = new Thickness(6, 0, 0, 0);
            saveButton.IsEnabled = false;
            saveButton.Click += delegate { SaveDefinition(false); };
            toolbar.Children.Add(saveButton);

            saveAsButton.Content = "另存为";
            saveAsButton.Width = 80;
            saveAsButton.Margin = new Thickness(6, 0, 0, 0);
            saveAsButton.IsEnabled = false;
            saveAsButton.Click += delegate { SaveDefinition(true); };
            toolbar.Children.Add(saveAsButton);

            newButton.Content = "新建定义";
            newButton.Width = 84;
            newButton.Margin = new Thickness(18, 0, 0, 0);
            newButton.IsEnabled = false;
            newButton.Click += delegate { NewDefinition(); };
            toolbar.Children.Add(newButton);

            solveButton.Content = "NewSolution";
            solveButton.Width = 104;
            solveButton.Margin = new Thickness(6, 0, 0, 0);
            solveButton.IsEnabled = false;
            solveButton.Click += delegate { Solve(); };
            toolbar.Children.Add(solveButton);

            return toolbar;
        }

        void InitializeEditor()
        {
            try
            {
                statusText.Text = "正在加载 Grasshopper 程序集并创建编辑器 …";

                session = GhEditorSession.Create();
                session.Attach(panel);

                if (session.Embedded)
                {
                    host.Visibility = Visibility.Visible;
                    fallbackBorder.Visibility = Visibility.Collapsed;
                }
                else
                {
                    host.Visibility = Visibility.Collapsed;
                    fallbackBorder.Visibility = Visibility.Visible;
                    fallbackText.Text =
                        "已退回 Grasshopper 独立窗口（编辑器已在桌面上单独显示）。" +
                        Environment.NewLine + Environment.NewLine +
                        "嵌入失败原因：" + Environment.NewLine +
                        (session.FallbackReason ?? "未记录");
                }

                SetActionsEnabled(true);
                UpdateStatus();
            }
            catch (Exception exception)
            {
                EasyBimLog.WriteException("GhEditorWindow.Initialize", exception);
                statusText.Text = "GH 编辑器初始化失败。";
                messageText.Text = exception.Message +
                                   Environment.NewLine + "日志：" + EasyBimLog.DirectoryPath;
            }
        }

        void OpenDefinition()
        {
            Guard(delegate
            {
                var dialog = new OpenFileDialog { Filter = OpenFilter, CheckFileExists = true };
                if (dialog.ShowDialog(this) != true)
                    return;

                var opened = session.Open(dialog.FileName);
                messageText.Text = opened ? string.Empty : "打开失败，详见日志。";
                UpdateStatus();
            });
        }

        void SaveDefinition(bool saveAs)
        {
            Guard(delegate
            {
                var status = session.Snapshot();
                var path = status.FilePath;

                if (saveAs || string.IsNullOrEmpty(path))
                {
                    var dialog = new SaveFileDialog
                    {
                        Filter = OpenFilter,
                        DefaultExt = ".ghx",
                        AddExtension = true,
                        FileName = string.IsNullOrEmpty(path) ? "definition.ghx" : System.IO.Path.GetFileName(path)
                    };

                    if (dialog.ShowDialog(this) != true)
                        return;

                    path = dialog.FileName;
                }

                var saved = session.SaveAs(path);
                messageText.Text = saved ? string.Empty : "保存失败，详见日志。";
                UpdateStatus();
            });
        }

        void NewDefinition()
        {
            Guard(delegate
            {
                session.NewDocument();
                messageText.Text = string.Empty;
                UpdateStatus();
            });
        }

        void Solve()
        {
            Guard(delegate
            {
                Mouse.OverrideCursor = Cursors.Wait;
                try
                {
                    var status = session.NewSolution();
                    messageText.Text = status.Message;
                    statusText.Text = status.ToLine();
                }
                finally
                {
                    Mouse.OverrideCursor = null;
                }
            });
        }

        void UpdateStatus()
        {
            if (session == null)
                return;

            statusText.Text = session.Snapshot().ToLine();
        }

        void Guard(Action action)
        {
            if (session == null)
            {
                messageText.Text = "GH 编辑器尚未初始化。";
                return;
            }

            try
            {
                action();
            }
            catch (Exception exception)
            {
                EasyBimLog.WriteException("GhEditorWindow.Action", exception);
                messageText.Text = "操作失败：" + exception.Message;
            }
        }

        void SetActionsEnabled(bool enabled)
        {
            openButton.IsEnabled = enabled;
            saveButton.IsEnabled = enabled;
            saveAsButton.IsEnabled = enabled;
            newButton.IsEnabled = enabled;
            solveButton.IsEnabled = enabled;
        }

        void OnClosed(object sender, EventArgs e)
        {
            RhinoHost.Stopping -= OnRhinoHostStopping;
            closing = true;

            try
            {
                if (session != null)
                    session.Detach();
            }
            catch (Exception exception)
            {
                EasyBimLog.WriteException("GhEditorWindow.Closed.Detach", exception);
            }

            try
            {
                // 解除引用，避免 WindowsFormsHost 销毁时连带释放宿主 Panel。
                host.Child = null;
            }
            catch (Exception exception)
            {
                EasyBimLog.WriteException("GhEditorWindow.Closed.Host", exception);
            }
        }

        void OnRhinoHostStopping(object sender, EventArgs e)
        {
            try
            {
                if (!closing)
                    Close();
            }
            catch (Exception exception)
            {
                EasyBimLog.WriteException("GhEditorWindow.RhinoHostStopping", exception);
            }
        }
    }
}
