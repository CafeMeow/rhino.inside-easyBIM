using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
using EasyBim.RhinoInside.Core;
using EasyBim.RhinoInside.Grasshopper;
using Grasshopper;
using Grasshopper.GUI;
using Grasshopper.Kernel;
using Grasshopper.Plugin;

namespace EasyBim.RhinoInside.GhEditor
{
    /// <summary>
    /// GH 编辑器会话：加载 Grasshopper、创建/挂接 GH_DocumentEditor、打开与保存 .ghx、
    /// 触发 NewSolution，并输出状态快照。
    ///
    /// 线程要求：所有成员必须在 Rhino UI 线程（专用 STA，RhinoCore 所在线程）调用。
    /// JIT 边界：Grasshopper 类型的首次解析必须发生在 GrasshopperLoader.EnsureLoaded() 之后，
    /// 因此所有直接出现 Grasshopper 类型的方法都标记 NoInlining，只由 Create() 完成后调用。
    /// </summary>
    public sealed class GhEditorSession
    {
        const string EmbeddedMode = "嵌入 WindowsFormsHost（GH_DocumentEditor, TopLevel=false）";
        const string StandaloneMode = "独立窗口（fallback）";

        readonly GrasshopperLoadInfo load;
        readonly List<string> attempts = new List<string>();

        Form editor;
        Panel panel;
        bool embedded;
        string fallbackReason;
        string lastMessage;
        long lastSolutionMs;

        GhEditorSession(GrasshopperLoadInfo load)
        {
            this.load = load;
        }

        public bool Embedded
        {
            get { return embedded; }
        }

        public string FallbackReason
        {
            get { return fallbackReason; }
        }

        public string LastMessage
        {
            get { return lastMessage; }
        }

        public GrasshopperLoadInfo LoadInfo
        {
            get { return load; }
        }

        /// <summary>
        /// 加载 Grasshopper 程序集并准备会话。失败时抛出带可操作原因的异常。
        /// 必须在 Rhino UI 线程调用。
        /// </summary>
        public static GhEditorSession Create()
        {
            var load = GrasshopperLoader.EnsureLoaded();
            if (!load.Success)
                throw new InvalidOperationException(load.Message, load.Error);

            EasyBimLog.Write("GhEditor", "Grasshopper 程序集就绪：" + load.GrasshopperPath +
                                         "（" + load.GrasshopperVersion + "）");

            return new GhEditorSession(load);
        }

        /// <summary>
        /// 把 GH 编辑器挂到宿主面板：优先嵌入 GH_DocumentEditor，失败后退回独立窗口。
        /// 重复打开窗口时复用已创建的编辑器，避免 GH 单例被销毁。
        /// </summary>
        public void Attach(Panel host)
        {
            if (host == null) throw new ArgumentNullException("host");
            AttachCore(host);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        void AttachCore(Panel host)
        {
            panel = host;

            if (editor != null)
            {
                if (embedded)
                {
                    host.Controls.Add(editor);
                    editor.Show();
                    lastMessage = "复用已创建的 GH 编辑器（重新挂入宿主面板）。";
                }
                else
                {
                    new GH_RhinoScriptInterface().ShowEditor();
                    lastMessage = "复用已创建的 GH 编辑器（独立窗口）。";
                }

                return;
            }

            var script = new GH_RhinoScriptInterface();
            if (Instances.RunningHeadless)
            {
                attempts.Add("警告：Grasshopper 已按 headless 模式初始化（本进程先运行过 GH 定义/工作流），" +
                             "编辑器可能不完整；建议重启 EasyBIM 后先打开 GH 编辑器。");
                EasyBimLog.Write("GhEditor", attempts[attempts.Count - 1]);
            }

            string failure;

            // 策略 1（优先）：直接构造 GH_DocumentEditor，在句柄创建前设置 TopLevel=false。
            if (TryEmbedNewEditor(host, out failure))
                return;
            attempts.Add("策略 1（直接构造并嵌入）：" + failure);
            EasyBimLog.Write("GhEditor", attempts[attempts.Count - 1]);

            // 策略 2：走官方 LoadEditor 初始化路径，再尝试把单例编辑器重挂为子控件。
            if (TryEmbedLoadedEditor(script, host, out failure))
                return;
            attempts.Add("策略 2（LoadEditor 后嵌入）：" + failure);
            EasyBimLog.Write("GhEditor", attempts[attempts.Count - 1]);

            // 策略 3（兜底）：保留 Grasshopper 自己的顶层窗口。
            if (TryStandalone(script, out failure))
                return;
            attempts.Add("策略 3（独立窗口）：" + failure);
            EasyBimLog.Write("GhEditor", attempts[attempts.Count - 1]);

            throw new InvalidOperationException(
                "无法创建 Grasshopper 编辑器。" + Environment.NewLine +
                string.Join(Environment.NewLine, attempts.ToArray()));
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        bool TryEmbedNewEditor(Panel host, out string failure)
        {
            failure = null;
            GH_DocumentEditor candidate = null;

            try
            {
                // 触发 GH 内核初始化（组件服务器为懒加载），但不调用 RunHeadless()：
                // headless 会关闭 UI 相关初始化，编辑器需要完整界面。
                var server = Instances.ComponentServer;
                if (server == null)
                    throw new InvalidOperationException("Instances.ComponentServer 为空，Grasshopper 内核未初始化。");

                // Rhino 8 的标准几何组件位于外部 .gha；编辑器路线不像 headless 那样启动，
                // 这里补一次外部组件库加载，避免打开的定义全部变成 proxy。
                try
                {
                    server.LoadExternalFiles(false);
                }
                catch (Exception loadException)
                {
                    EasyBimLog.WriteException("GhEditor.LoadExternalFiles", loadException);
                }

                candidate = new GH_DocumentEditor();
                candidate.TopLevel = false;
                candidate.FormBorderStyle = FormBorderStyle.None;
                candidate.Dock = DockStyle.Fill;
                host.Controls.Add(candidate);
                candidate.Show();

                if (!candidate.IsHandleCreated)
                    throw new InvalidOperationException("GH_DocumentEditor 未创建窗口句柄。");

                EnsureDocument(candidate);
                editor = candidate;
                embedded = true;
                fallbackReason = null;
                lastMessage = "GH 编辑器已嵌入 WindowsFormsHost（TopLevel=false）。";
                EasyBimLog.Write("GhEditor", lastMessage);
                return true;
            }
            catch (Exception exception)
            {
                EasyBimLog.WriteException("GhEditor.EmbedNew", exception);
                failure = exception.GetType().Name + ": " + exception.Message;
                SafeRemove(host, candidate);
                return false;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        bool TryEmbedLoadedEditor(GH_RhinoScriptInterface script, Panel host, out string failure)
        {
            failure = null;
            GH_DocumentEditor candidate = null;

            try
            {
                if (!script.IsEditorLoaded())
                    script.LoadEditor();

                candidate = Instances.DocumentEditor;
                if (candidate == null)
                    throw new InvalidOperationException("LoadEditor 之后 Instances.DocumentEditor 仍为空。");

                if (candidate.Visible)
                    script.HideEditor();

                candidate.TopLevel = false;
                candidate.FormBorderStyle = FormBorderStyle.None;
                candidate.Dock = DockStyle.Fill;
                host.Controls.Add(candidate);
                candidate.Show();

                EnsureDocument(candidate);
                editor = candidate;
                embedded = true;
                fallbackReason = string.Join("; ", attempts.ToArray());
                lastMessage = "GH 编辑器已嵌入（复用 LoadEditor 创建的单例）。";
                EasyBimLog.Write("GhEditor", lastMessage);
                return true;
            }
            catch (Exception exception)
            {
                EasyBimLog.WriteException("GhEditor.EmbedLoaded", exception);
                failure = exception.GetType().Name + ": " + exception.Message;
                SafeRemove(host, candidate);
                SafeRestoreTopLevel(candidate);
                return false;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        bool TryStandalone(GH_RhinoScriptInterface script, out string failure)
        {
            failure = null;

            try
            {
                if (!script.IsEditorLoaded())
                    script.LoadEditor();

                script.ShowEditor();

                var candidate = Instances.DocumentEditor;
                if (candidate == null)
                    throw new InvalidOperationException("ShowEditor 之后 Instances.DocumentEditor 为空。");

                editor = candidate;
                embedded = false;
                fallbackReason = string.Join(Environment.NewLine, attempts.ToArray());
                lastMessage = "已退回 Grasshopper 独立窗口；嵌入失败原因见状态栏。";
                EasyBimLog.Write("GhEditor", lastMessage);
                return true;
            }
            catch (Exception exception)
            {
                EasyBimLog.WriteException("GhEditor.Standalone", exception);
                failure = exception.GetType().Name + ": " + exception.Message;
                return false;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        void EnsureDocument(GH_DocumentEditor target)
        {
            // 新建的编辑器实例没有绑定文档；ScriptAccess_NewDocument() 会创建文档并装入 Canvas。
            if (!target.ScriptAccess_IsDocument())
            {
                target.ScriptAccess_NewDocument();
                EasyBimLog.Write("GhEditor", "已为编辑器创建空 GH_Document。");
            }
        }

        /// <summary>把编辑器从宿主面板摘下（不销毁 GH 单例），窗口关闭时调用。</summary>
        public void Detach()
        {
            try
            {
                DetachCore();
            }
            catch (Exception exception)
            {
                EasyBimLog.WriteException("GhEditor.Detach", exception);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        void DetachCore()
        {
            if (editor == null)
                return;

            if (embedded)
            {
                if (panel != null)
                    panel.Controls.Remove(editor);

                editor.Hide();
                EasyBimLog.Write("GhEditor", "GH 编辑器已从宿主面板摘下（保留实例）。");
            }
            else
            {
                new GH_RhinoScriptInterface().HideEditor();
                EasyBimLog.Write("GhEditor", "GH 独立窗口已隐藏（保留实例）。");
            }
        }

        /// <summary>打开 .ghx / .gh；返回是否成功。</summary>
        public bool Open(string path)
        {
            if (string.IsNullOrEmpty(path))
                throw new ArgumentException("必须提供 .ghx 路径。", "path");

            var opened = OpenCore(path);
            lastMessage = opened
                ? "已打开：" + path
                : "打开失败：" + path;
            EasyBimLog.Write("GhEditor", lastMessage);
            return opened;
        }

        /// <summary>另存为 .ghx；返回是否成功。</summary>
        public bool SaveAs(string path)
        {
            if (string.IsNullOrEmpty(path))
                throw new ArgumentException("必须提供 .ghx 保存路径。", "path");

            var saved = SaveAsCore(path);
            lastMessage = saved
                ? "已保存：" + path
                : "保存失败：" + path;
            EasyBimLog.Write("GhEditor", lastMessage);
            return saved;
        }

        /// <summary>新建空 GH 定义。</summary>
        public bool NewDocument()
        {
            var created = NewDocumentCore();
            lastMessage = created ? "已新建 GH 定义。" : "新建 GH 定义失败。";
            EasyBimLog.Write("GhEditor", lastMessage);
            return created;
        }

        /// <summary>对当前文档触发 NewSolution，并返回求解后的状态快照。</summary>
        public GhEditorStatus NewSolution()
        {
            var status = NewSolutionCore();
            lastMessage = status.Message;
            return status;
        }

        /// <summary>读取当前状态（文件、对象数、求解状态等）。</summary>
        public GhEditorStatus Snapshot()
        {
            return SnapshotCore();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        bool OpenCore(string path)
        {
            var target = RequireEditor();
            return target.ScriptAccess_OpenDocument(path);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        bool SaveAsCore(string path)
        {
            var target = RequireEditor();
            return target.ScriptAccess_SaveDocumentAs(path);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        bool NewDocumentCore()
        {
            var target = RequireEditor();
            var created = target.ScriptAccess_NewDocument();
            if (created)
                lastSolutionMs = 0;
            return created;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        GhEditorStatus NewSolutionCore()
        {
            var document = ActiveDocument();
            if (document == null)
                throw new InvalidOperationException("当前没有 GH 文档，请先新建或打开一个 .ghx。");

            var watch = Stopwatch.StartNew();
            document.NewSolution(true);
            watch.Stop();
            lastSolutionMs = watch.ElapsedMilliseconds;

            var status = SnapshotCore();
            status.Message = "NewSolution 完成：状态 " + status.SolutionState +
                             "，耗时 " + lastSolutionMs + " ms。";
            EasyBimLog.Write("GhEditor", status.Message);
            return status;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        GH_DocumentEditor RequireEditor()
        {
            if (editor == null)
                throw new InvalidOperationException("GH 编辑器尚未创建。");

            return (GH_DocumentEditor)editor;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        GH_Document ActiveDocument()
        {
            // Instances.ActiveDocument 只在 Rhino 8 的 Grasshopper 中存在，这里用 7/8 都有的
            // ActiveCanvas + DocumentServer 组合，保证四腿编译与运行一致。
            var canvas = Instances.ActiveCanvas;
            if (canvas != null && canvas.Document != null)
                return canvas.Document;

            var server = Instances.DocumentServer;
            if (server == null)
                return null;

            foreach (GH_Document document in server)
            {
                if (document != null)
                    return document;
            }

            return null;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        GhEditorStatus SnapshotCore()
        {
            var status = new GhEditorStatus
            {
                Embedded = embedded,
                Mode = embedded ? EmbeddedMode : (editor == null ? "未连接" : StandaloneMode),
                FallbackReason = fallbackReason,
                GrasshopperVersion = load == null ? null : load.GrasshopperVersion,
                RhinoSystemDirectory = load == null ? null : load.RhinoSystemDirectory,
                LastSolutionMs = lastSolutionMs,
                Message = lastMessage
            };

            var document = ActiveDocument();
            if (document == null)
                return status;

            status.FilePath = document.FilePath;
            status.SolutionState = document.SolutionState.ToString();
            status.IsModified = IsModified();

            var objects = document.Objects;
            if (objects == null)
                return status;

            status.ObjectCount = objects.Count;
            for (var i = 0; i < objects.Count; i++)
            {
                var obj = objects[i];
                if (obj is IGH_Component)
                    status.ComponentCount++;
                else if (obj is IGH_Param)
                    status.ParamCount++;
            }

            return status;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        bool IsModified()
        {
            if (editor == null)
                return false;

            try
            {
                return ((GH_DocumentEditor)editor).ScriptAccess_IsDocumentModified();
            }
            catch (Exception exception)
            {
                EasyBimLog.WriteException("GhEditor.IsModified", exception);
                return false;
            }
        }

        static void SafeRemove(Panel host, Form candidate)
        {
            if (host == null || candidate == null)
                return;

            try
            {
                host.Controls.Remove(candidate);
                candidate.Hide();
            }
            catch (Exception exception)
            {
                EasyBimLog.WriteException("GhEditor.SafeRemove", exception);
            }
        }

        static void SafeRestoreTopLevel(Form candidate)
        {
            if (candidate == null)
                return;

            try
            {
                candidate.TopLevel = true;
            }
            catch (Exception exception)
            {
                EasyBimLog.WriteException("GhEditor.SafeRestoreTopLevel", exception);
            }
        }
    }
}
