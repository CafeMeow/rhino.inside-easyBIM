using System;
using System.Collections.Generic;
using EasyBim.RhinoInside.Contracts;
using EasyBim.RhinoInside.Interop;

namespace EasyBim.RhinoInside.GhHarness
{
    /// <summary>
    /// 无 Rhino、无 EasyBIM 的写回逻辑 smoke：
    /// 查询 → 改参数 → 读回 → 变换 → 删除，并验证失败路径与事务回滚。
    /// 直接使用 StubEasyBimGateway，可在 Linux 上以 net8 驱动运行同一份源码。
    /// </summary>
    internal static class WriteSmoke
    {
        public static int Run()
        {
            Console.WriteLine("== EasyBIM 写回 Smoke（Stub 内存网关，无 Rhino） ==");

            var failures = 0;
            var checks = 0;
            var gateway = new StubEasyBimGateway();

            var document = gateway.GetCurrentDocument();
            Check(ref checks, ref failures, "文档可用", document != null && document.IsValid);
            Check(ref checks, ref failures, "Stub 文档已标记", document.Title.IndexOf("Stub", StringComparison.OrdinalIgnoreCase) >= 0);
            Check(ref checks, ref failures, "初始查询为空", gateway.QueryElements(document, new EasyBimElementQuery()).Count == 0);
            Check(ref checks, ref failures, "图层列表非空", gateway.GetLayers(document).Count > 0);

            var draft = new EasyBimElementDraft(
                "TestWall",
                "测试墙",
                1,
                new EasyBimGeometry(
                    new[]
                    {
                        new EasyBimPoint3d(0, 0, 0),
                        new EasyBimPoint3d(1000, 0, 0),
                        new EasyBimPoint3d(1000, 0, 3000),
                        new EasyBimPoint3d(0, 0, 3000)
                    },
                    new[]
                    {
                        new EasyBimCurveData(
                            new[]
                            {
                                new EasyBimPoint3d(0, 0, 0),
                                new EasyBimPoint3d(1000, 0, 0),
                                new EasyBimPoint3d(1000, 0, 3000),
                                new EasyBimPoint3d(0, 0, 3000)
                            },
                            true)
                    },
                    null),
                new[]
                {
                    new EasyBimParameter("编号", "A-01"),
                    new EasyBimParameter("高度", "3000")
                });

            // 1. 创建（短事务）
            var createTransaction = gateway.BeginTransaction(document);
            var created = gateway.CreateElement(document, createTransaction, draft);
            var createCommit = createTransaction.Commit();
            Check(ref checks, ref failures, "创建构件", created.Success && created.Element != null);
            Check(ref checks, ref failures, "创建事务提交", createCommit.Success && !createTransaction.IsActive);
            if (!created.Success || created.Element == null)
            {
                Console.WriteLine("创建失败，后续用例无法继续。");
                PrintSummary(checks, failures);
                return 1;
            }

            var element = created.Element;
            var uniqueId = element.UniqueId;

            // 2. 按 UniqueId 查找 + 查询筛选
            var found = gateway.FindElementByUniqueId(document, uniqueId);
            Check(ref checks, ref failures, "按 UniqueId 查找", found.Success && found.Element != null);

            var query = new EasyBimElementQuery(
                new[] { "TestWall" },
                new[] { "建筑" },
                new[] { "测试墙" },
                new Dictionary<string, string> { { "编号", "A-01" } },
                0);
            Check(ref checks, ref failures, "按类别/图层/类型/参数查询", gateway.QueryElements(document, query).Count == 1);

            // 3. 改参数 + 读回
            var parameterTransaction = gateway.BeginTransaction(document);
            var setParameter = gateway.SetParameter(document, parameterTransaction, element, "编号", "A-02");
            var parameterCommit = parameterTransaction.Commit();
            Check(ref checks, ref failures, "写参数", setParameter.Success);
            Check(ref checks, ref failures, "写参数事务提交", parameterCommit.Success);

            var parameters = gateway.GetParameters(document, element);
            Check(ref checks, ref failures, "读回参数值", FindValue(parameters, "编号") == "A-02");

            var oldQuery = new EasyBimElementQuery(
                null, null, null,
                new Dictionary<string, string> { { "编号", "A-01" } },
                0);
            Check(ref checks, ref failures, "旧参数值查询不再匹配", gateway.QueryElements(document, oldQuery).Count == 0);

            // 4. 变换 + 几何读回
            var transformTransaction = gateway.BeginTransaction(document);
            var transformed = gateway.TransformElement(
                document,
                transformTransaction,
                element,
                EasyBimTransform.Translation(1000, 0, 0));
            var transformCommit = transformTransaction.Commit();
            Check(ref checks, ref failures, "变换构件", transformed.Success && transformed.Element != null);
            Check(ref checks, ref failures, "变换事务提交", transformCommit.Success);

            var geometry = gateway.GetGeometry(document, element, new EasyBimGeometryOptions());
            Check(
                ref checks,
                ref failures,
                "变换后坐标",
                geometry.Points.Count > 0 && Math.Abs(geometry.Points[0].X - 1000) < 1e-9);

            // 5. 失败路径：写不存在的构件返回结构化 NotFound
            var missing = new EasyBimElementRef("missing-id", document.DocumentId, "TestWall", "测试墙", 1, "建筑");
            var failureTransaction = gateway.BeginTransaction(document);
            var failedSet = gateway.SetParameter(document, failureTransaction, missing, "编号", "X");
            Check(
                ref checks,
                ref failures,
                "失败返回结构化错误",
                !failedSet.Success && failedSet.Code == EasyBimGatewayErrorCode.NotFound);
            Check(ref checks, ref failures, "失败后事务仍活动（由组件回滚）", failureTransaction.IsActive);
            var failureRollback = failureTransaction.Rollback();
            Check(ref checks, ref failures, "失败事务可回滚", failureRollback.Success);

            // 6. 回滚：事务内创建后回滚，构件应消失
            var rollbackTransaction = gateway.BeginTransaction(document);
            var createdInRollback = gateway.CreateElement(document, rollbackTransaction, draft);
            Check(ref checks, ref failures, "回滚前创建成功", createdInRollback.Success);
            var rollback = rollbackTransaction.Rollback();
            Check(ref checks, ref failures, "回滚成功", rollback.Success && !rollbackTransaction.IsActive);
            Check(
                ref checks,
                ref failures,
                "回滚后构件不存在",
                createdInRollback.Element != null &&
                !gateway.FindElementByUniqueId(document, createdInRollback.Element.UniqueId).Success);

            // 7. 部分失败：同事务内先创建，再写失败，回滚后创建也不应保留
            var partialTransaction = gateway.BeginTransaction(document);
            var partialCreated = gateway.CreateElement(document, partialTransaction, draft);
            var partialFailed = gateway.SetParameter(document, partialTransaction, missing, "编号", "X");
            Check(
                ref checks,
                ref failures,
                "部分失败返回结构化错误",
                partialCreated.Success && !partialFailed.Success);
            var partialRollback = partialTransaction.Rollback();
            Check(ref checks, ref failures, "部分失败回滚成功", partialRollback.Success);
            Check(
                ref checks,
                ref failures,
                "部分失败无残留",
                partialCreated.Element != null &&
                !gateway.FindElementByUniqueId(document, partialCreated.Element.UniqueId).Success);

            // 8. 选择集
            gateway.SetSelectionForTesting(new[] { uniqueId });
            Check(ref checks, ref failures, "读取选择集", gateway.GetSelection(document).Count == 1);

            // 9. 删除 + 删除后查询
            var deleteTransaction = gateway.BeginTransaction(document);
            var deleted = gateway.DeleteElement(document, deleteTransaction, element);
            var deleteCommit = deleteTransaction.Commit();
            Check(ref checks, ref failures, "删除构件", deleted.Success);
            Check(ref checks, ref failures, "删除事务提交", deleteCommit.Success);
            Check(
                ref checks,
                ref failures,
                "删除后查找 NotFound",
                gateway.FindElementByUniqueId(document, uniqueId).Code == EasyBimGatewayErrorCode.NotFound);
            Check(ref checks, ref failures, "删除后查询为空", gateway.QueryElements(document, new EasyBimElementQuery()).Count == 0);
            Check(ref checks, ref failures, "删除后选择集为空", gateway.GetSelection(document).Count == 0);

            // 10. 重复提交/已结束事务写入必须失败
            var doubleCommit = deleteTransaction.Commit();
            Check(ref checks, ref failures, "重复提交失败", !doubleCommit.Success);

            var endedTransaction = gateway.BeginTransaction(document);
            endedTransaction.Commit();
            var writeWithEnded = gateway.SetParameter(document, endedTransaction, element, "编号", "X");
            Check(
                ref checks,
                ref failures,
                "已结束事务写入失败",
                !writeWithEnded.Success && writeWithEnded.Code == EasyBimGatewayErrorCode.InvalidArgument);

            PrintSummary(checks, failures);
            return failures == 0 ? 0 : 1;
        }

        static string FindValue(IReadOnlyList<EasyBimParameter> parameters, string key)
        {
            for (var i = 0; i < parameters.Count; i++)
            {
                if (string.Equals(parameters[i].Key, key, StringComparison.OrdinalIgnoreCase))
                    return parameters[i].Value;
            }

            return null;
        }

        static void Check(ref int checks, ref int failures, string name, bool condition)
        {
            checks++;
            if (condition)
            {
                Console.WriteLine("[PASS] " + name);
                return;
            }

            failures++;
            Console.WriteLine("[FAIL] " + name);
        }

        static void PrintSummary(int checks, int failures)
        {
            Console.WriteLine();
            Console.WriteLine("== 结果: " + (checks - failures) + "/" + checks + " 通过，失败 " + failures + " ==");
        }
    }
}
