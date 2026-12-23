using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using EasyBim.RhinoInside.Core;

namespace EasyBim.RhinoInside.Viewport
{
    /// <summary>
    /// WPF 侧 Rhino 视口宿主：HwndHost 创建自己的容器窗口，再把 RhinoView.Handle
    /// 通过 SetParent 挂进容器。关闭时只做“摘挂 + 隐藏”，不销毁 Rhino 视口。
    /// </summary>
    public sealed class RhinoViewportHost : HwndHost
    {
        readonly object sync = new object();

        IntPtr containerHandle;
        IntPtr viewHandle;
        IntPtr originalParent;
        bool attached;

        /// <summary>挂载失败时触发，参数为异常；面板据此显示错误状态。</summary>
        public event EventHandler AttachFailed;

        /// <summary>最近一次挂载异常；成功时为 null。</summary>
        public Exception AttachError { get; private set; }

        /// <summary>视口是否已成功挂入本宿主。</summary>
        public bool IsAttached
        {
            get
            {
                lock (sync)
                    return attached;
            }
        }

        protected override HandleRef BuildWindowCore(HandleRef hwndParent)
        {
            containerHandle = NativeMethods.CreateWindowEx(
                0,
                "static",
                string.Empty,
                NativeMethods.WS_CHILD | NativeMethods.WS_VISIBLE
                    | NativeMethods.WS_CLIPCHILDREN | NativeMethods.WS_CLIPSIBLINGS,
                0,
                0,
                1,
                1,
                hwndParent.Handle,
                IntPtr.Zero,
                IntPtr.Zero,
                IntPtr.Zero);

            if (containerHandle == IntPtr.Zero)
                throw new Win32Exception();

            TryAttachView();
            return new HandleRef(this, containerHandle);
        }

        protected override void DestroyWindowCore(HandleRef hwnd)
        {
            DetachView();

            if (containerHandle != IntPtr.Zero)
            {
                NativeMethods.DestroyWindow(containerHandle);
                containerHandle = IntPtr.Zero;
            }
        }

        protected override void OnWindowPositionChanged(System.Windows.Rect rcBoundingBox)
        {
            base.OnWindowPositionChanged(rcBoundingBox);
            ResizeView();
        }

        protected override bool TabIntoCore(System.Windows.Input.TraversalRequest request)
        {
            FocusViewport();
            return true;
        }

        /// <summary>只做 Win32 摘挂，可在任意线程调用（供 RhinoCore 释放前紧急脱钩）。</summary>
        public void DetachNow()
        {
            DetachView();
        }

        /// <summary>把键盘焦点交给 Rhino 视口（跨线程时临时附加输入队列）。</summary>
        public void FocusViewport()
        {
            IntPtr target;
            lock (sync)
                target = attached ? viewHandle : IntPtr.Zero;

            if (target == IntPtr.Zero)
                return;

            var currentThread = NativeMethods.GetCurrentThreadId();
            var targetThread = NativeMethods.GetWindowThreadProcessId(target, IntPtr.Zero);
            var attachedInput = false;

            try
            {
                if (targetThread != 0 && targetThread != currentThread)
                    attachedInput = NativeMethods.AttachThreadInput(currentThread, targetThread, true);

                NativeMethods.SetFocus(target);
            }
            catch (Exception exception)
            {
                EasyBimLog.WriteException("ViewportHost.Focus", exception);
            }
            finally
            {
                if (attachedInput)
                    NativeMethods.AttachThreadInput(currentThread, targetThread, false);
            }
        }

        void TryAttachView()
        {
            try
            {
                var info = RhinoViewportSession.Prepare();

                lock (sync)
                {
                    viewHandle = info.Handle;
                    originalParent = info.OriginalParent;
                }

                // Rhino 视口可能带 POPUP/CAPTION/THICKFRAME，改成普通子窗口。
                var style = NativeMethods.GetWindowLong(viewHandle, NativeMethods.GWL_STYLE);
                style &= ~(NativeMethods.WS_POPUP | NativeMethods.WS_CAPTION | NativeMethods.WS_THICKFRAME);
                style |= NativeMethods.WS_CHILD | NativeMethods.WS_VISIBLE | NativeMethods.WS_CLIPSIBLINGS;
                NativeMethods.SetWindowLong(viewHandle, NativeMethods.GWL_STYLE, style);

                NativeMethods.SetParent(viewHandle, containerHandle);

                var width = 1;
                var height = 1;
                NativeMethods.RECT rect;
                if (NativeMethods.GetClientRect(containerHandle, out rect))
                {
                    width = Math.Max(1, rect.Width);
                    height = Math.Max(1, rect.Height);
                }

                NativeMethods.SetWindowPos(
                    viewHandle,
                    IntPtr.Zero,
                    0,
                    0,
                    width,
                    height,
                    NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE
                        | NativeMethods.SWP_FRAMECHANGED | NativeMethods.SWP_SHOWWINDOW);
                NativeMethods.ShowWindow(viewHandle, NativeMethods.SW_SHOW);

                lock (sync)
                    attached = true;

                AttachError = null;
                EasyBimLog.Write(
                    "ViewportHost",
                    "视口已挂入 HwndHost，ViewHandle=" + viewHandle + "，Container=" + containerHandle);
            }
            catch (Exception exception)
            {
                AttachError = exception;
                EasyBimLog.WriteException("ViewportHost.Attach", exception);
                RaiseAttachFailed();
            }
        }

        void ResizeView()
        {
            if (containerHandle == IntPtr.Zero)
                return;

            NativeMethods.RECT rect;
            if (!NativeMethods.GetClientRect(containerHandle, out rect) || rect.Width <= 0 || rect.Height <= 0)
                return;

            IntPtr target;
            lock (sync)
                target = attached ? viewHandle : IntPtr.Zero;

            if (target == IntPtr.Zero)
                return;

            NativeMethods.SetWindowPos(
                target,
                IntPtr.Zero,
                0,
                0,
                rect.Width,
                rect.Height,
                NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE);
        }

        void DetachView()
        {
            IntPtr target;
            IntPtr parent;

            lock (sync)
            {
                target = viewHandle;
                parent = originalParent;
                viewHandle = IntPtr.Zero;
                originalParent = IntPtr.Zero;
                attached = false;
            }

            if (target == IntPtr.Zero)
                return;

            try
            {
                // 先隐藏再摘挂，避免视口在 Rhino 隐藏窗口里闪一下。
                NativeMethods.ShowWindow(target, NativeMethods.SW_HIDE);

                if (parent != IntPtr.Zero)
                    NativeMethods.SetParent(target, parent);

                EasyBimLog.Write("ViewportHost", "视口已摘挂并隐藏，ViewHandle=" + target);
            }
            catch (Exception exception)
            {
                EasyBimLog.WriteException("ViewportHost.Detach", exception);
            }
        }

        void RaiseAttachFailed()
        {
            var handler = AttachFailed;
            if (handler == null)
                return;

            try
            {
                handler(this, EventArgs.Empty);
            }
            catch (Exception exception)
            {
                EasyBimLog.WriteException("ViewportHost.AttachFailed", exception);
            }
        }
    }
}
