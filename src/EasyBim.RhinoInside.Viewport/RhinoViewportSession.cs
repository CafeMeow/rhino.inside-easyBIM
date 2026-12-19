using System;
using System.Drawing;
using EasyBim.RhinoInside.Core;
using Rhino;
using Rhino.Display;

namespace EasyBim.RhinoInside.Viewport
{
    /// <summary>
    /// 视口会话：在 Rhino UI 线程上维护一个可重复挂载的 RhinoView。
    /// 面板关闭时只把视口窗口摘回 Rhino 隐藏窗口并隐藏，绝不 Close/Destroy RhinoView；
    /// 真正销毁交给 RhinoCore.Dispose（社区实测提前 Close 会破坏显示管线，见 docs）。
    /// </summary>
    public static class RhinoViewportSession
    {
        const string ViewName = "easyBIM 视口";

        static readonly object Gate = new object();
        static RhinoDoc document;
        static RhinoView view;
        static IntPtr originalParent;
        static RhinoViewportPreviewConduit previewConduit;

        static RhinoViewportSession()
        {
            RhinoHost.Stopped += OnRhinoHostStopped;
        }

        /// <summary>
        /// 在 Rhino UI 线程上创建/复用视口，返回挂载所需的窗口信息。
        /// 可从任意线程调用，内部会编组到 Rhino UI 线程。
        /// </summary>
        public static RhinoViewportViewInfo Prepare()
        {
            RhinoViewportViewInfo info = null;
            var completed = RhinoUiThread.TryInvoke(
                () => info = PrepareCore(),
                TimeSpan.FromSeconds(30));

            if (!completed || info == null)
                throw new TimeoutException("等待 Rhino UI 线程创建视口超时（30 s）。");

            return info;
        }

        /// <summary>把视口缩放到全部可见对象（在 Rhino UI 线程执行）。</summary>
        public static void ZoomExtents()
        {
            var completed = RhinoUiThread.TryInvoke(() =>
            {
                lock (Gate)
                {
                    if (view == null)
                        return;

                    view.ActiveViewport.ZoomExtents();
                    view.Redraw();
                }
            }, TimeSpan.FromSeconds(10));

            if (!completed)
                EasyBimLog.Write("Viewport", "ZoomExtents 等待 Rhino UI 线程超时。");
        }

        static RhinoViewportViewInfo PrepareCore()
        {
            lock (Gate)
            {
                if (!RhinoHost.IsStarted)
                    throw new InvalidOperationException("RhinoCore 尚未启动，无法创建 Rhino 视口。");

                EnsureDocument();
                EnsureView();

                return new RhinoViewportViewInfo
                {
                    Handle = view.Handle,
                    OriginalParent = originalParent,
                    Title = string.IsNullOrEmpty(view.ActiveViewport.Name) ? ViewName : view.ActiveViewport.Name
                };
            }
        }

        static void EnsureDocument()
        {
            if (document != null && RhinoDoc.ActiveDoc == document)
                return;

            document = RhinoDoc.ActiveDoc ?? RhinoDoc.Create(null);
            if (document == null)
                throw new InvalidOperationException("无法创建/获取 Rhino 文档。");

            EasyBimLog.Write("Viewport", "使用 Rhino 文档：" + document.Path);
        }

        static void EnsureView()
        {
            if (view != null && view.Handle != IntPtr.Zero && ReferenceEquals(view.Document, document))
                return;

            // floating: true 让视口拥有独立 frame，便于整窗摘挂；随后隐藏该 frame。
            var bounds = new Rectangle(0, 0, 640, 480);
            view = document.Views.Add(ViewName, DefinedViewportProjection.Perspective, bounds, true);
            if (view == null || view.Handle == IntPtr.Zero)
                throw new InvalidOperationException("Rhino Views.Add 未能创建视口。");

            originalParent = NativeMethods.GetParent(view.Handle);
            if (originalParent == IntPtr.Zero)
                originalParent = RhinoApp.MainWindowHandle();

            // 视口 frame 由 Rhino 显示，启动时会短暂出现；立即隐藏，避免抢焦点。
            if (originalParent != IntPtr.Zero)
                NativeMethods.ShowWindow(originalParent, NativeMethods.SW_HIDE);

            TryApplyShadedDisplay();
            EnsurePreviewConduit();

            view.ActiveViewport.ZoomExtents();
            view.Redraw();

            EasyBimLog.Write(
                "Viewport",
                "已创建 Rhino 视口，Handle=" + view.Handle
                + "，OriginalParent=" + originalParent);
        }

        static void TryApplyShadedDisplay()
        {
            try
            {
                var shaded = DisplayModeDescription.FindByName("Shaded");
                if (shaded != null)
                    view.ActiveViewport.DisplayMode = shaded;
            }
            catch (Exception exception)
            {
                EasyBimLog.WriteException("Viewport.DisplayMode", exception);
            }
        }

        static void EnsurePreviewConduit()
        {
            if (previewConduit != null)
                return;

            try
            {
                previewConduit = new RhinoViewportPreviewConduit { Enabled = true };
                EasyBimLog.Write("Viewport", "已启用示例 Box(100×60×40) 预览 Conduit（不写入文档）。");
            }
            catch (Exception exception)
            {
                EasyBimLog.WriteException("Viewport.PreviewConduit", exception);
            }
        }

        static void OnRhinoHostStopped(object sender, EventArgs e)
        {
            lock (Gate)
            {
                if (previewConduit != null)
                {
                    try
                    {
                        previewConduit.Enabled = false;
                    }
                    catch (Exception exception)
                    {
                        EasyBimLog.WriteException("Viewport.PreviewConduit.Dispose", exception);
                    }
                }

                previewConduit = null;
                view = null;
                document = null;
                originalParent = IntPtr.Zero;
            }
        }
    }

    /// <summary>视口挂载信息：内容窗口句柄、原始父窗口与视口标题。</summary>
    public sealed class RhinoViewportViewInfo
    {
        public IntPtr Handle { get; set; }

        public IntPtr OriginalParent { get; set; }

        public string Title { get; set; }
    }
}
