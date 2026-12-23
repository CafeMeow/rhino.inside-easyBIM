using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using EasyBim.RhinoInside.Grasshopper;

namespace EasyBim.RhinoInside.Commands
{
    /// <summary>
    /// EasyBIM「GH 工作流」窗口：工作流列表 → 描述/输入 → Run → 结果，可选 Bake。
    /// 纯代码 WPF（无 XAML），避免额外 XAML 编译链；必须在 Rhino UI 线程显示与运行。
    /// </summary>
    public sealed class GhWorkflowWindow : Window
    {
        readonly ListBox workflowList = new ListBox();
        readonly TextBox directoryBox = new TextBox();
        readonly TextBox descriptionBox = new TextBox();
        readonly StackPanel inputPanel = new StackPanel();
        readonly CheckBox bakeCheck = new CheckBox();
        readonly TextBox resultBox = new TextBox();
        readonly TextBlock statusText = new TextBlock();
        readonly Button runButton = new Button();
        readonly Dictionary<string, TextBox> inputBoxes =
            new Dictionary<string, TextBox>(StringComparer.OrdinalIgnoreCase);

        GhWorkflowScanResult scan;

        public GhWorkflowWindow()
        {
            Title = "Rhino.Inside easyBIM - GH 工作流";
            Width = 1000;
            Height = 720;
            MinWidth = 780;
            MinHeight = 540;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;

            Content = BuildLayout();
            Loaded += delegate { RefreshCatalog(); };
        }

        UIElement BuildLayout()
        {
            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            root.Children.Add(BuildHeader());

            var body = new Grid();
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(300) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(5) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Grid.SetRow(body, 1);

            workflowList.Margin = new Thickness(8);
            workflowList.DisplayMemberPath = "DisplayName";
            workflowList.SelectionChanged += delegate { ShowSelectedWorkflow(); };
            body.Children.Add(workflowList);

            var splitter = new GridSplitter
            {
                Width = 5,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                ResizeBehavior = GridResizeBehavior.PreviousAndNext
            };
            Grid.SetColumn(splitter, 1);
            body.Children.Add(splitter);

            var details = BuildDetails();
            Grid.SetColumn(details, 2);
            body.Children.Add(details);

            root.Children.Add(body);

            var buttons = BuildButtons();
            Grid.SetRow(buttons, 2);
            root.Children.Add(buttons);

            statusText.Margin = new Thickness(10, 4, 10, 6);
            statusText.TextWrapping = TextWrapping.Wrap;
            Grid.SetRow(statusText, 3);
            root.Children.Add(statusText);

            return root;
        }

        UIElement BuildHeader()
        {
            var panel = new DockPanel { LastChildFill = true, Margin = new Thickness(8, 8, 8, 0) };

            var label = new TextBlock
            {
                Text = "工作流目录：",
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0)
            };
            DockPanel.SetDock(label, Dock.Left);
            panel.Children.Add(label);

            var openButton = new Button
            {
                Content = "打开目录",
                Width = 80,
                Margin = new Thickness(6, 0, 0, 0)
            };
            openButton.Click += delegate { OpenDirectory(); };
            DockPanel.SetDock(openButton, Dock.Right);
            panel.Children.Add(openButton);

            var refreshButton = new Button
            {
                Content = "刷新",
                Width = 60,
                Margin = new Thickness(6, 0, 0, 0)
            };
            refreshButton.Click += delegate { RefreshCatalog(); };
            DockPanel.SetDock(refreshButton, Dock.Right);
            panel.Children.Add(refreshButton);

            directoryBox.IsReadOnly = true;
            directoryBox.Margin = new Thickness(0);
            panel.Children.Add(directoryBox);

            return panel;
        }

        UIElement BuildDetails()
        {
            var grid = new Grid { Margin = new Thickness(8) };
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(90) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            descriptionBox.IsReadOnly = true;
            descriptionBox.AcceptsReturn = true;
            descriptionBox.TextWrapping = TextWrapping.Wrap;
            descriptionBox.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            descriptionBox.Margin = new Thickness(0, 0, 0, 6);
            Grid.SetRow(descriptionBox, 0);
            grid.Children.Add(descriptionBox);

            var inputLabel = new TextBlock
            {
                Text = "输入（来自 workflow.json）",
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 4)
            };
            Grid.SetRow(inputLabel, 1);
            grid.Children.Add(inputLabel);

            var inputScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = inputPanel,
                MaxHeight = 180
            };
            Grid.SetRow(inputScroll, 2);
            grid.Children.Add(inputScroll);

            bakeCheck.Content = "运行后 Bake 输出几何到当前 Rhino 文档";
            bakeCheck.Margin = new Thickness(0, 8, 0, 8);
            Grid.SetRow(bakeCheck, 3);
            grid.Children.Add(bakeCheck);

            var resultLabel = new TextBlock
            {
                Text = "运行结果",
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 4)
            };
            Grid.SetRow(resultLabel, 4);
            grid.Children.Add(resultLabel);

            resultBox.IsReadOnly = true;
            resultBox.AcceptsReturn = true;
            resultBox.TextWrapping = TextWrapping.NoWrap;
            resultBox.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            resultBox.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
            resultBox.FontFamily = new FontFamily("Consolas");
            resultBox.FontSize = 12;
            Grid.SetRow(resultBox, 5);
            grid.Children.Add(resultBox);

            return grid;
        }

        UIElement BuildButtons()
        {
            var panel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(8)
            };

            runButton.Content = "运行";
            runButton.Width = 90;
            runButton.IsDefault = true;
            runButton.Click += delegate { RunSelectedWorkflow(); };
            panel.Children.Add(runButton);

            var closeButton = new Button
            {
                Content = "关闭",
                Width = 90,
                Margin = new Thickness(8, 0, 0, 0)
            };
            closeButton.IsCancel = true;
            closeButton.Click += delegate { Close(); };
            panel.Children.Add(closeButton);

            return panel;
        }

        void RefreshCatalog()
        {
            try
            {
                scan = GhWorkflowCatalog.Scan();
                directoryBox.Text = scan.Directory;
                workflowList.ItemsSource = null;
                workflowList.ItemsSource = scan.Workflows;
                workflowList.SelectedIndex = scan.Workflows.Count > 0 ? 0 : -1;

                if (!scan.DirectoryExists)
                {
                    statusText.Text = "工作流目录不存在。点击“打开目录”创建并放入 .ghx。";
                    resultBox.Text = string.Join(Environment.NewLine, scan.Warnings.ToArray());
                    return;
                }

                statusText.Text = "找到 " + scan.Workflows.Count + " 个工作流。";
                if (scan.Warnings.Count > 0)
                {
                    resultBox.Text = string.Join(Environment.NewLine, scan.Warnings.ToArray());
                    statusText.Text += "  " + scan.Warnings[0];
                }
                else if (scan.Workflows.Count == 0)
                {
                    resultBox.Text = "目录中没有 .ghx。请把 Grasshopper 保存的工作流放入：" +
                                     Environment.NewLine + scan.Directory;
                }
            }
            catch (Exception exception)
            {
                statusText.Text = "扫描工作流失败：" + exception.Message;
                resultBox.Text = exception.ToString();
            }
        }

        void ShowSelectedWorkflow()
        {
            inputPanel.Children.Clear();
            inputBoxes.Clear();

            var workflow = workflowList.SelectedItem as GhWorkflowInfo;
            if (workflow == null)
            {
                descriptionBox.Text = "请选择左侧工作流。";
                return;
            }

            var text = workflow.Description;
            if (string.IsNullOrEmpty(text))
                text = "（workflow.json 未提供 description）";

            text += Environment.NewLine + Environment.NewLine +
                    "文件：" + workflow.GhxPath;
            if (!string.IsNullOrEmpty(workflow.Version))
                text += Environment.NewLine + "版本：" + workflow.Version;
            if (!string.IsNullOrEmpty(workflow.Author))
                text += Environment.NewLine + "作者：" + workflow.Author;
            if (workflow.HasMetadata)
                text += Environment.NewLine + "元数据：" + workflow.MetadataPath;
            else
                text += Environment.NewLine + "元数据：无（仅按 .ghx 文件名列出）";

            descriptionBox.Text = text;

            if (workflow.Inputs.Count == 0)
            {
                inputPanel.Children.Add(new TextBlock
                {
                    Text = "该工作流没有声明输入。可在同目录 workflow.json 的 inputs 中声明参数名。",
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = Brushes.DimGray
                });
                return;
            }

            for (var i = 0; i < workflow.Inputs.Count; i++)
            {
                var input = workflow.Inputs[i];
                var label = new TextBlock
                {
                    Text = input.Name +
                           (string.IsNullOrEmpty(input.Description) ? string.Empty : "  —  " + input.Description),
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, i == 0 ? 0 : 8, 0, 2)
                };
                inputPanel.Children.Add(label);

                var box = new TextBox { Text = input.DefaultValue };
                inputPanel.Children.Add(box);
                inputBoxes[input.Name] = box;
            }
        }

        void RunSelectedWorkflow()
        {
            var workflow = workflowList.SelectedItem as GhWorkflowInfo;
            if (workflow == null)
            {
                statusText.Text = "请先选择一个工作流。";
                return;
            }

            var inputs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var pair in inputBoxes)
                inputs[pair.Key] = pair.Value.Text ?? string.Empty;

            runButton.IsEnabled = false;
            Mouse.OverrideCursor = Cursors.Wait;
            statusText.Text = "正在运行：" + workflow.DisplayName + " ...";
            resultBox.Text = "运行中，请稍候...";
            UpdateLayout();

            try
            {
                var result = GhWorkflowRunner.Run(workflow, inputs, bakeCheck.IsChecked == true);
                resultBox.Text = result.ToReport();
                resultBox.ScrollToEnd();
                statusText.Text = result.Success
                    ? "运行成功：" + workflow.DisplayName
                    : "运行失败：" + (result.Message ?? "详见结果日志");
            }
            catch (Exception exception)
            {
                resultBox.Text = "工作流运行异常：" + Environment.NewLine + exception;
                statusText.Text = "运行异常：" + exception.Message;
            }
            finally
            {
                Mouse.OverrideCursor = null;
                runButton.IsEnabled = true;
            }
        }

        void OpenDirectory()
        {
            try
            {
                var directory = scan == null ? GhWorkflowCatalog.ResolveDirectory() : scan.Directory;
                Directory.CreateDirectory(directory);
                Process.Start(new ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = "\"" + directory + "\"",
                    UseShellExecute = true
                });
            }
            catch (Exception exception)
            {
                MessageBox.Show(
                    this,
                    "无法打开工作流目录：" + exception.Message,
                    "Rhino.Inside easyBIM",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }
    }
}
