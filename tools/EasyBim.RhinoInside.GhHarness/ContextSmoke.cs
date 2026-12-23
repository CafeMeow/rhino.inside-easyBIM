using System;
using System.Collections.Generic;
using EasyBim.RhinoInside.Contracts;
using EasyBim.RhinoInside.Interop;

namespace EasyBim.RhinoInside.GhHarness
{
    /// <summary>
    /// 无 Rhino、无 EasyBIM 的 RIR 上下文 smoke：
    /// 视图 / 标高 / 轴网 / 类别 / 类型 / 选择集写入。
    /// 直接使用 StubEasyBimGateway，可在 Linux 上以 net8 驱动运行同一份源码。
    /// </summary>
    internal static class ContextSmoke
    {
        public static int Run()
        {
            Console.WriteLine("== EasyBIM RIR 上下文 Smoke（Stub 内存网关，无 Rhino） ==");

            var failures = 0;
            var checks = 0;
            var gateway = new StubEasyBimGateway();
            var document = gateway.GetCurrentDocument();

            // 视图
            var views = gateway.GetViews(document);
            Check(ref checks, ref failures, "视图数量", views.Count == 3);
            Check(ref checks, ref failures, "视图 Id 非空", AllViewsHaveIds(views));
            Check(ref checks, ref failures, "活动视图唯一", ActiveViewCount(views) == 1);
            Check(ref checks, ref failures, "活动视图名", ActiveViewName(views) == "1F 平面");
            Check(ref checks, ref failures, "视图类型非空", AllViewTypesHaveValues(views));

            // 标高
            var levels = gateway.GetLevels(document);
            Check(ref checks, ref failures, "标高数量", levels.Count == 3);
            Check(ref checks, ref failures, "标高值", ElevationsMatch(levels, 0, 3600, 7200));
            Check(ref checks, ref failures, "LevelId 非空", AllLevelsHaveIds(levels));

            // 轴网
            var grids = gateway.GetGrids(document);
            Check(ref checks, ref failures, "轴网数量", grids.Count == 4);
            Check(ref checks, ref failures, "轴网名", GridNamesMatch(grids, "1", "2", "A", "B"));
            Check(ref checks, ref failures, "轴线有效", AllGridsHaveCurves(grids));

            // 类别
            var categories = gateway.GetCategories(document);
            Check(ref checks, ref failures, "类别数量", categories.Count == 4);
            Check(ref checks, ref failures, "类别类型数合计", SumTypeCounts(categories) == 6);
            Check(ref checks, ref failures, "类别专业非空", AllCategoriesHaveDiscipline(categories));

            // 类型
            var allTypes = gateway.GetElementTypes(document, null);
            var wallTypes = gateway.GetElementTypes(document, "墙体");
            Check(ref checks, ref failures, "全部类型数量", allTypes.Count == 6);
            Check(ref checks, ref failures, "按类别筛选类型", wallTypes.Count == 2);
            Check(ref checks, ref failures, "类型 Id 非空", AllTypesHaveIds(allTypes));
            Check(ref checks, ref failures, "类型参数非空", AllTypesHaveParameters(allTypes));

            // 选择集：先创建 3 个构件
            var first = CreateElement(gateway, document, 1);
            var second = CreateElement(gateway, document, 2);
            var third = CreateElement(gateway, document, 3);
            Check(ref checks, ref failures, "创建测试构件", first != null && second != null && third != null);
            if (first == null || second == null || third == null)
            {
                PrintSummary(checks, failures);
                return 1;
            }

            var replace = gateway.SetSelection(
                document,
                new[] { first, second },
                EasyBimSelectionMode.Replace);
            Check(ref checks, ref failures, "Replace 成功", replace.Success && replace.Count == 2);
            Check(ref checks, ref failures, "Replace 读回", gateway.GetSelection(document).Count == 2);

            var add = gateway.SetSelection(
                document,
                new[] { third },
                EasyBimSelectionMode.Add);
            Check(ref checks, ref failures, "Add 成功", add.Success && add.Count == 3);
            Check(ref checks, ref failures, "Add 读回", gateway.GetSelection(document).Count == 3);

            var addDuplicate = gateway.SetSelection(
                document,
                new[] { third },
                EasyBimSelectionMode.Add);
            Check(ref checks, ref failures, "Add 去重", addDuplicate.Success && addDuplicate.Count == 3);

            var remove = gateway.SetSelection(
                document,
                new[] { third },
                EasyBimSelectionMode.Remove);
            Check(ref checks, ref failures, "Remove 成功", remove.Success && remove.Count == 2);
            Check(ref checks, ref failures, "Remove 读回", gateway.GetSelection(document).Count == 2);

            var removeAll = gateway.SetSelection(
                document,
                new[] { first, second },
                EasyBimSelectionMode.Remove);
            Check(ref checks, ref failures, "Remove 全部", removeAll.Success && removeAll.Count == 0);
            Check(ref checks, ref failures, "清空读回", gateway.GetSelection(document).Count == 0);

            var missing = new EasyBimElementRef("missing-id", document.DocumentId, "TestWall", "测试墙", 1, "建筑");
            var replaceWithMissing = gateway.SetSelection(
                document,
                new[] { first, missing },
                EasyBimSelectionMode.Replace);
            Check(
                ref checks,
                ref failures,
                "Replace 跳过不存在",
                replaceWithMissing.Success && replaceWithMissing.Count == 1);

            var clear = gateway.SetSelection(
                document,
                new EasyBimElementRef[0],
                EasyBimSelectionMode.Replace);
            Check(ref checks, ref failures, "Replace 空列表清空", clear.Success && clear.Count == 0);

            var invalidMode = gateway.SetSelection(
                document,
                new[] { first },
                (EasyBimSelectionMode)99);
            Check(
                ref checks,
                ref failures,
                "非法模式结构化失败",
                !invalidMode.Success && invalidMode.Code == EasyBimGatewayErrorCode.InvalidArgument);

            PrintSummary(checks, failures);
            return failures == 0 ? 0 : 1;
        }

        static EasyBimElementRef CreateElement(
            StubEasyBimGateway gateway,
            EasyBimDocumentInfo document,
            int index)
        {
            var draft = new EasyBimElementDraft(
                "TestWall",
                "测试墙",
                1,
                new EasyBimGeometry(
                    new[]
                    {
                        new EasyBimPoint3d(index * 1000, 0, 0),
                        new EasyBimPoint3d(index * 1000, 0, 3000)
                    },
                    null,
                    null),
                new[] { new EasyBimParameter("编号", "T-" + index) });

            var transaction = gateway.BeginTransaction(document);
            var result = gateway.CreateElement(document, transaction, draft);
            var commit = transaction.Commit();
            return result.Success && commit.Success ? result.Element : null;
        }

        static bool AllViewsHaveIds(IReadOnlyList<EasyBimView> views)
        {
            for (var i = 0; i < views.Count; i++)
            {
                if (string.IsNullOrEmpty(views[i].ViewId))
                    return false;
            }

            return true;
        }

        static int ActiveViewCount(IReadOnlyList<EasyBimView> views)
        {
            var count = 0;
            for (var i = 0; i < views.Count; i++)
            {
                if (views[i].IsActive)
                    count++;
            }

            return count;
        }

        static string ActiveViewName(IReadOnlyList<EasyBimView> views)
        {
            for (var i = 0; i < views.Count; i++)
            {
                if (views[i].IsActive)
                    return views[i].Name;
            }

            return string.Empty;
        }

        static bool AllViewTypesHaveValues(IReadOnlyList<EasyBimView> views)
        {
            for (var i = 0; i < views.Count; i++)
            {
                if (string.IsNullOrEmpty(views[i].ViewType))
                    return false;
            }

            return true;
        }

        static bool ElevationsMatch(IReadOnlyList<EasyBimLevel> levels, params double[] expected)
        {
            if (levels.Count != expected.Length)
                return false;

            for (var i = 0; i < levels.Count; i++)
            {
                if (Math.Abs(levels[i].Elevation - expected[i]) > 1e-9)
                    return false;
            }

            return true;
        }

        static bool AllLevelsHaveIds(IReadOnlyList<EasyBimLevel> levels)
        {
            for (var i = 0; i < levels.Count; i++)
            {
                if (string.IsNullOrEmpty(levels[i].LevelId))
                    return false;
            }

            return true;
        }

        static bool GridNamesMatch(IReadOnlyList<EasyBimGrid> grids, params string[] expected)
        {
            if (grids.Count != expected.Length)
                return false;

            for (var i = 0; i < grids.Count; i++)
            {
                if (!string.Equals(grids[i].Name, expected[i], StringComparison.Ordinal))
                    return false;
            }

            return true;
        }

        static bool AllGridsHaveCurves(IReadOnlyList<EasyBimGrid> grids)
        {
            for (var i = 0; i < grids.Count; i++)
            {
                if (grids[i].Curve == null || grids[i].Curve.Points.Count < 2)
                    return false;
            }

            return true;
        }

        static int SumTypeCounts(IReadOnlyList<EasyBimCategory> categories)
        {
            var sum = 0;
            for (var i = 0; i < categories.Count; i++)
                sum += categories[i].TypeCount;

            return sum;
        }

        static bool AllCategoriesHaveDiscipline(IReadOnlyList<EasyBimCategory> categories)
        {
            for (var i = 0; i < categories.Count; i++)
            {
                if (string.IsNullOrEmpty(categories[i].Discipline))
                    return false;
            }

            return true;
        }

        static bool AllTypesHaveIds(IReadOnlyList<EasyBimElementTypeInfo> types)
        {
            for (var i = 0; i < types.Count; i++)
            {
                if (string.IsNullOrEmpty(types[i].TypeId))
                    return false;
            }

            return true;
        }

        static bool AllTypesHaveParameters(IReadOnlyList<EasyBimElementTypeInfo> types)
        {
            for (var i = 0; i < types.Count; i++)
            {
                if (types[i].Parameters == null || types[i].Parameters.Count == 0)
                    return false;
            }

            return true;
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
