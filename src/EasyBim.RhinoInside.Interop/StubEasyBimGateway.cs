using System;
using System.Collections.Generic;
using EasyBim.RhinoInside.Contracts;

namespace EasyBim.RhinoInside.Interop
{
    /// <summary>
    /// 内存模拟网关：不连接 EasyBIM，所有数据只存在于当前进程。
    /// 用途：
    ///   1) Linux/CI 下的编译与逻辑验证；
    ///   2) harness --write-smoke 验证创建/改参数/删除/变换/回滚；
    ///   3) 无 EasyBIM 时的 GH 连线演练。
    ///
    /// 注意：数据不是 EasyBIM 项目数据，Document.Title 已显式标记为 Stub。
    /// </summary>
    public sealed class StubEasyBimGateway : IEasyBimGateway
    {
        public const string DefaultMessage =
            "Stub 内存网关已启用：数据仅存在于当前进程，不是 EasyBIM 项目数据。";

        public const string DisabledMessage =
            "EasyBIM API 不可用，且 Stub 内存网关未启用。" +
            "如需在无 EasyBIM 环境验证 GH 连线，请设置环境变量 EASYBIM_USE_STUB=1，" +
            "或通过 EasyBimGatewayProvider.Register(new StubEasyBimGateway()) 显式注入。";

        readonly bool available;
        readonly object gate = new object();
        readonly Dictionary<string, StubElement> elements =
            new Dictionary<string, StubElement>(StringComparer.Ordinal);
        readonly List<StubTransaction> transactions = new List<StubTransaction>();
        readonly HashSet<string> selection = new HashSet<string>(StringComparer.Ordinal);

        readonly EasyBimDocumentInfo document = new EasyBimDocumentInfo(
            "stub-document",
            "Stub 内存项目（非 EasyBIM 数据）",
            string.Empty,
            "stub");

        int nextElementId;
        int nextTransactionId;

        public StubEasyBimGateway()
            : this(true)
        {
        }

        public StubEasyBimGateway(bool available)
        {
            this.available = available;
        }

        public string Name
        {
            get { return available ? "Stub（内存）" : "Stub（未启用）"; }
        }

        public bool IsAvailable
        {
            get { return available; }
        }

        public string AvailabilityMessage
        {
            get { return available ? DefaultMessage : DisabledMessage; }
        }

        public EasyBimDocumentInfo GetCurrentDocument()
        {
            return document;
        }

        public IReadOnlyList<EasyBimLayer> GetLayers(EasyBimDocumentInfo documentInfo)
        {
            return new List<EasyBimLayer>
            {
                new EasyBimLayer(0, "0-未分类", "通用"),
                new EasyBimLayer(1, "建筑", "建筑"),
                new EasyBimLayer(2, "结构", "结构")
            };
        }

        public IReadOnlyList<EasyBimElementRef> QueryElements(
            EasyBimDocumentInfo documentInfo,
            EasyBimElementQuery query)
        {
            lock (gate)
            {
                var result = new List<EasyBimElementRef>();
                var ids = new List<string>(elements.Keys);
                ids.Sort(StringComparer.Ordinal);

                for (var i = 0; i < ids.Count; i++)
                {
                    var element = elements[ids[i]];
                    if (query != null && !Matches(element, query))
                        continue;

                    result.Add(element.Ref);
                    if (query != null && query.Limit > 0 && result.Count >= query.Limit)
                        break;
                }

                return result;
            }
        }

        public EasyBimElementRef GetElementIdentity(
            EasyBimDocumentInfo documentInfo,
            EasyBimElementRef element)
        {
            lock (gate)
            {
                var found = Find(element);
                if (found == null)
                {
                    throw new EasyBimGatewayException(
                        EasyBimGatewayErrorCode.NotFound,
                        "找不到构件 " + Describe(element) + "，可能已被删除或事务已回滚。");
                }

                return found.Ref;
            }
        }

        public IReadOnlyList<EasyBimParameter> GetParameters(
            EasyBimDocumentInfo documentInfo,
            EasyBimElementRef element)
        {
            lock (gate)
            {
                var found = Find(element);
                if (found == null)
                {
                    throw new EasyBimGatewayException(
                        EasyBimGatewayErrorCode.NotFound,
                        "找不到构件 " + Describe(element) + "，无法读取参数。");
                }

                return new List<EasyBimParameter>(found.Parameters);
            }
        }

        public EasyBimGeometry GetGeometry(
            EasyBimDocumentInfo documentInfo,
            EasyBimElementRef element,
            EasyBimGeometryOptions options)
        {
            lock (gate)
            {
                var found = Find(element);
                if (found == null)
                {
                    throw new EasyBimGatewayException(
                        EasyBimGatewayErrorCode.NotFound,
                        "找不到构件 " + Describe(element) + "，无法读取几何。");
                }

                var includePoints = options == null || options.IncludePoints;
                var includeCurves = options == null || options.IncludeCurves;
                var includeMeshes = options == null || options.IncludeMeshes;

                return new EasyBimGeometry(
                    includePoints ? found.Points : null,
                    includeCurves ? found.Curves : null,
                    includeMeshes ? found.Meshes : null);
            }
        }

        public IReadOnlyList<EasyBimElementRef> GetSelection(EasyBimDocumentInfo documentInfo)
        {
            lock (gate)
            {
                var result = new List<EasyBimElementRef>();
                foreach (var id in selection)
                {
                    StubElement element;
                    if (elements.TryGetValue(id, out element))
                        result.Add(element.Ref);
                }

                return result;
            }
        }

        public IEasyBimTransaction BeginTransaction(EasyBimDocumentInfo documentInfo)
        {
            lock (gate)
            {
                nextTransactionId++;
                var transaction = new StubTransaction(
                    this,
                    "stub-tx-" + nextTransactionId.ToString("D3"),
                    SnapshotElements());

                transactions.Add(transaction);
                return transaction;
            }
        }

        public EasyBimElementResult FindElementByUniqueId(
            EasyBimDocumentInfo documentInfo,
            string uniqueId)
        {
            if (string.IsNullOrEmpty(uniqueId))
            {
                return EasyBimElementResult.Fail(
                    EasyBimGatewayErrorCode.InvalidArgument,
                    "UniqueId 不能为空。");
            }

            lock (gate)
            {
                StubElement element;
                if (!elements.TryGetValue(uniqueId, out element))
                {
                    return EasyBimElementResult.Fail(
                        EasyBimGatewayErrorCode.NotFound,
                        "找不到 UniqueId 为 " + uniqueId + " 的构件。" +
                        "请检查该构件是否已被删除，或先用 EasyBIM Query Elements 查询。");
                }

                return EasyBimElementResult.Ok(element.Ref, "找到构件 " + uniqueId + "。");
            }
        }

        public EasyBimElementResult CreateElement(
            EasyBimDocumentInfo documentInfo,
            IEasyBimTransaction transaction,
            EasyBimElementDraft draft)
        {
            if (documentInfo == null || !documentInfo.IsValid)
            {
                return EasyBimElementResult.Fail(
                    EasyBimGatewayErrorCode.NoDocument,
                    "没有有效的 EasyBIM 文档，无法创建构件。");
            }

            if (draft == null)
            {
                return EasyBimElementResult.Fail(
                    EasyBimGatewayErrorCode.InvalidArgument,
                    "构件草稿为空。");
            }

            if (string.IsNullOrEmpty(draft.Category) && string.IsNullOrEmpty(draft.TypeName))
            {
                return EasyBimElementResult.Fail(
                    EasyBimGatewayErrorCode.InvalidArgument,
                    "类别与类型至少填写一个，否则无法创建构件。");
            }

            if (draft.Geometry == null || draft.Geometry.IsEmpty)
            {
                return EasyBimElementResult.Fail(
                    EasyBimGatewayErrorCode.InvalidArgument,
                    "构件几何为空。请至少连接一个 Brep、Mesh、Curve 或 Point。");
            }

            StubTransaction stubTransaction;
            EasyBimWriteResult transactionError;
            if (!TryGetTransaction(transaction, out stubTransaction, out transactionError))
                return EasyBimElementResult.Fail(transactionError.Code, transactionError.Message);

            lock (gate)
            {
                nextElementId++;
                var uniqueId = "stub-el-" + nextElementId.ToString("D4");
                var layerId = draft.LayerId;
                var element = new StubElement
                {
                    Ref = new EasyBimElementRef(
                        uniqueId,
                        documentInfo.DocumentId,
                        draft.Category,
                        draft.TypeName,
                        layerId,
                        LayerName(layerId)),
                    Points = new List<EasyBimPoint3d>(draft.Geometry.Points),
                    Curves = new List<EasyBimCurveData>(draft.Geometry.Curves),
                    Meshes = new List<EasyBimMeshData>(draft.Geometry.Meshes),
                    Parameters = new List<EasyBimParameter>(draft.Parameters)
                };

                elements[uniqueId] = element;
                return EasyBimElementResult.Ok(element.Ref, "已创建构件 " + uniqueId + "。");
            }
        }

        public EasyBimWriteResult SetParameter(
            EasyBimDocumentInfo documentInfo,
            IEasyBimTransaction transaction,
            EasyBimElementRef element,
            string key,
            string value)
        {
            if (string.IsNullOrEmpty(key))
            {
                return EasyBimWriteResult.Fail(
                    EasyBimGatewayErrorCode.InvalidArgument,
                    "参数 Key 不能为空。");
            }

            StubTransaction stubTransaction;
            EasyBimWriteResult transactionError;
            if (!TryGetTransaction(transaction, out stubTransaction, out transactionError))
                return transactionError;

            lock (gate)
            {
                var found = Find(element);
                if (found == null)
                {
                    return EasyBimWriteResult.Fail(
                        EasyBimGatewayErrorCode.NotFound,
                        "找不到构件 " + Describe(element) + "，无法写参数。");
                }

                var index = FindParameterIndex(found, key);
                var parameter = new EasyBimParameter(key, value);
                if (index >= 0)
                    found.Parameters[index] = parameter;
                else
                    found.Parameters.Add(parameter);

                return EasyBimWriteResult.Ok(
                    "构件 " + found.Ref.UniqueId + " 的参数 " + key + " 已写入。");
            }
        }

        public EasyBimWriteResult DeleteElement(
            EasyBimDocumentInfo documentInfo,
            IEasyBimTransaction transaction,
            EasyBimElementRef element)
        {
            StubTransaction stubTransaction;
            EasyBimWriteResult transactionError;
            if (!TryGetTransaction(transaction, out stubTransaction, out transactionError))
                return transactionError;

            lock (gate)
            {
                var found = Find(element);
                if (found == null)
                {
                    return EasyBimWriteResult.Fail(
                        EasyBimGatewayErrorCode.NotFound,
                        "找不到构件 " + Describe(element) + "，无法删除。");
                }

                elements.Remove(found.Ref.UniqueId);
                selection.Remove(found.Ref.UniqueId);
                return EasyBimWriteResult.Ok("已删除构件 " + found.Ref.UniqueId + "。");
            }
        }

        public EasyBimElementResult TransformElement(
            EasyBimDocumentInfo documentInfo,
            IEasyBimTransaction transaction,
            EasyBimElementRef element,
            EasyBimTransform transform)
        {
            if (transform == null)
            {
                return EasyBimElementResult.Fail(
                    EasyBimGatewayErrorCode.InvalidArgument,
                    "Transform 为空。请连接 Rhino Transform。");
            }

            StubTransaction stubTransaction;
            EasyBimWriteResult transactionError;
            if (!TryGetTransaction(transaction, out stubTransaction, out transactionError))
                return EasyBimElementResult.Fail(transactionError.Code, transactionError.Message);

            lock (gate)
            {
                var found = Find(element);
                if (found == null)
                {
                    return EasyBimElementResult.Fail(
                        EasyBimGatewayErrorCode.NotFound,
                        "找不到构件 " + Describe(element) + "，无法变换。");
                }

                var points = new List<EasyBimPoint3d>();
                for (var i = 0; i < found.Points.Count; i++)
                    points.Add(transform.TransformPoint(found.Points[i]));

                var curves = new List<EasyBimCurveData>();
                for (var i = 0; i < found.Curves.Count; i++)
                {
                    var curve = found.Curves[i];
                    var transformed = new List<EasyBimPoint3d>();
                    for (var p = 0; p < curve.Points.Count; p++)
                        transformed.Add(transform.TransformPoint(curve.Points[p]));

                    curves.Add(new EasyBimCurveData(transformed, curve.Closed));
                }

                var meshes = new List<EasyBimMeshData>();
                for (var i = 0; i < found.Meshes.Count; i++)
                {
                    var mesh = found.Meshes[i];
                    var transformed = new List<EasyBimPoint3d>();
                    for (var v = 0; v < mesh.Vertices.Count; v++)
                        transformed.Add(transform.TransformPoint(mesh.Vertices[v]));

                    meshes.Add(new EasyBimMeshData(transformed, mesh.FaceIndices));
                }

                found.Points = points;
                found.Curves = curves;
                found.Meshes = meshes;

                return EasyBimElementResult.Ok(
                    found.Ref,
                    "构件 " + found.Ref.UniqueId + " 已完成变换。");
            }
        }

        /// <summary>测试辅助：清空内存表、选择集与事务。</summary>
        public void ResetForTesting()
        {
            lock (gate)
            {
                for (var i = 0; i < transactions.Count; i++)
                    transactions[i].Deactivate();

                transactions.Clear();
                elements.Clear();
                selection.Clear();
                nextElementId = 0;
                nextTransactionId = 0;
            }
        }

        /// <summary>测试辅助：设置当前选择集。</summary>
        public void SetSelectionForTesting(IEnumerable<string> uniqueIds)
        {
            lock (gate)
            {
                selection.Clear();
                if (uniqueIds == null)
                    return;

                foreach (var uniqueId in uniqueIds)
                {
                    if (!string.IsNullOrEmpty(uniqueId))
                        selection.Add(uniqueId);
                }
            }
        }

        private EasyBimWriteResult CommitTransaction(StubTransaction transaction)
        {
            lock (gate)
            {
                if (transaction == null || !transaction.IsActive)
                {
                    return EasyBimWriteResult.Fail(
                        EasyBimGatewayErrorCode.InvalidArgument,
                        "事务已结束，无法再次提交。");
                }

                if (!transactions.Remove(transaction))
                {
                    return EasyBimWriteResult.Fail(
                        EasyBimGatewayErrorCode.InvalidArgument,
                        "事务 " + transaction.Id + " 不属于当前网关或已结束。");
                }

                transaction.Deactivate();
                return EasyBimWriteResult.Ok("事务 " + transaction.Id + " 已提交。");
            }
        }

        private EasyBimWriteResult RollbackTransaction(StubTransaction transaction)
        {
            lock (gate)
            {
                if (transaction == null || !transaction.IsActive)
                {
                    return EasyBimWriteResult.Fail(
                        EasyBimGatewayErrorCode.InvalidArgument,
                        "事务已结束，无法回滚。");
                }

                var index = transactions.IndexOf(transaction);
                if (index < 0)
                {
                    return EasyBimWriteResult.Fail(
                        EasyBimGatewayErrorCode.InvalidArgument,
                        "事务 " + transaction.Id + " 不属于当前网关或已结束。");
                }

                RestoreElements(transaction.Snapshot);

                // 回滚会同时作废该事务之后开启的嵌套事务。
                for (var i = transactions.Count - 1; i >= index; i--)
                {
                    transactions[i].Deactivate();
                    transactions.RemoveAt(i);
                }

                return EasyBimWriteResult.Ok("事务 " + transaction.Id + " 已回滚。");
            }
        }

        bool TryGetTransaction(
            IEasyBimTransaction transaction,
            out StubTransaction stubTransaction,
            out EasyBimWriteResult error)
        {
            stubTransaction = transaction as StubTransaction;
            if (stubTransaction == null)
            {
                error = EasyBimWriteResult.Fail(
                    EasyBimGatewayErrorCode.InvalidArgument,
                    "写操作必须携带由当前 StubEasyBimGateway 开启的事务。");
                return false;
            }

            if (!ReferenceEquals(stubTransaction.Owner, this))
            {
                error = EasyBimWriteResult.Fail(
                    EasyBimGatewayErrorCode.InvalidArgument,
                    "事务 " + stubTransaction.Id + " 属于另一个网关实例。");
                return false;
            }

            if (!stubTransaction.IsActive)
            {
                error = EasyBimWriteResult.Fail(
                    EasyBimGatewayErrorCode.InvalidArgument,
                    "事务 " + stubTransaction.Id + " 已提交或回滚，请重新求解 EasyBIM Transaction 组件。");
                return false;
            }

            error = null;
            return true;
        }

        StubElement Find(EasyBimElementRef element)
        {
            if (element == null || string.IsNullOrEmpty(element.UniqueId))
                return null;

            StubElement found;
            return elements.TryGetValue(element.UniqueId, out found) ? found : null;
        }

        static int FindParameterIndex(StubElement element, string key)
        {
            for (var i = 0; i < element.Parameters.Count; i++)
            {
                if (string.Equals(element.Parameters[i].Key, key, StringComparison.OrdinalIgnoreCase))
                    return i;
            }

            return -1;
        }

        static bool Matches(StubElement element, EasyBimElementQuery query)
        {
            if (!MatchesAny(element.Ref.Category, query.Categories))
                return false;

            if (!MatchesAny(element.Ref.LayerName, query.Layers))
                return false;

            if (!MatchesAny(element.Ref.TypeName, query.Types))
                return false;

            foreach (var filter in query.Parameters)
            {
                var index = FindParameterIndex(element, filter.Key);
                if (index < 0)
                    return false;

                if (!string.Equals(element.Parameters[index].Value, filter.Value, StringComparison.Ordinal))
                    return false;
            }

            return true;
        }

        static bool MatchesAny(string value, IReadOnlyList<string> filters)
        {
            if (filters == null || filters.Count == 0)
                return true;

            for (var i = 0; i < filters.Count; i++)
            {
                if (string.Equals(value, filters[i], StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        static string LayerName(int layerId)
        {
            if (layerId == 1)
                return "建筑";
            if (layerId == 2)
                return "结构";
            return "0-未分类";
        }

        static string Describe(EasyBimElementRef element)
        {
            return element == null || string.IsNullOrEmpty(element.UniqueId)
                ? "（空引用）"
                : element.UniqueId;
        }

        Dictionary<string, StubElement> SnapshotElements()
        {
            var snapshot = new Dictionary<string, StubElement>(StringComparer.Ordinal);
            foreach (var pair in elements)
                snapshot[pair.Key] = pair.Value.Clone();

            return snapshot;
        }

        void RestoreElements(Dictionary<string, StubElement> snapshot)
        {
            elements.Clear();
            foreach (var pair in snapshot)
                elements[pair.Key] = pair.Value.Clone();
        }

        sealed class StubElement
        {
            public EasyBimElementRef Ref;
            public List<EasyBimPoint3d> Points;
            public List<EasyBimCurveData> Curves;
            public List<EasyBimMeshData> Meshes;
            public List<EasyBimParameter> Parameters;

            public StubElement Clone()
            {
                return new StubElement
                {
                    Ref = Ref,
                    Points = new List<EasyBimPoint3d>(Points),
                    Curves = new List<EasyBimCurveData>(Curves),
                    Meshes = new List<EasyBimMeshData>(Meshes),
                    Parameters = new List<EasyBimParameter>(Parameters)
                };
            }
        }

        sealed class StubTransaction : IEasyBimTransaction
        {
            bool active = true;

            public StubTransaction(
                StubEasyBimGateway owner,
                string id,
                Dictionary<string, StubElement> snapshot)
            {
                Owner = owner;
                Id = id;
                Snapshot = snapshot;
            }

            public StubEasyBimGateway Owner { get; }

            public Dictionary<string, StubElement> Snapshot { get; }

            public string Id { get; }

            public bool IsActive
            {
                get { return active; }
            }

            public EasyBimWriteResult Commit()
            {
                return Owner.CommitTransaction(this);
            }

            public EasyBimWriteResult Rollback()
            {
                return Owner.RollbackTransaction(this);
            }

            public void Deactivate()
            {
                active = false;
            }
        }
    }
}
