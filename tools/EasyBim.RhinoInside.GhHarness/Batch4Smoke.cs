using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EasyBim.RhinoInside.Contracts;
using EasyBim.RhinoInside.Grasshopper;
using EasyBim.RhinoInside.Interop;

namespace EasyBim.RhinoInside.GhHarness
{
    /// <summary>
    /// Batch 4 的 Stub smoke：不启动 Rhino / Grasshopper，验证
    ///   1) 新组件背后的无宿主逻辑（过滤、参数 Schema、包围盒/工程量、单位换算、CSV/JSON 导出）；
    ///   2) Stub 网关上的批量写参数、失败回滚、复制（Add + Transform）；
    ///   3) 工作流目录扫描与 4 个 workflow.json（含 3 个新模板）的 version/name/inputs/outputs。
    /// 用法：EasyBim.RhinoInside.GhHarness.exe --batch4-smoke [工作流模板目录]
    /// </summary>
    internal static class Batch4Smoke
    {
        static int checks;
        static int failures;

        public static int Run(string[] args)
        {
            checks = 0;
            failures = 0;

            Console.WriteLine("== EasyBIM Batch 4 Smoke（无 Rhino / 无 EasyBIM） ==");

            var samplesDirectory = ResolveSamplesDirectory(args);

            FilterSmoke();
            SchemaSmoke();
            MeasureSmoke();
            UnitsSmoke();
            ExportSmoke();
            GatewaySmoke();
            CatalogSmoke(samplesDirectory);

            Console.WriteLine();
            Console.WriteLine("== 结果: " + (checks - failures) + "/" + checks + " 通过，失败 " + failures + " ==");
            return failures == 0 ? 0 : 1;
        }

        static string ResolveSamplesDirectory(string[] args)
        {
            if (args != null && args.Length > 0)
            {
                for (var i = 1; i < args.Length; i++)
                {
                    if (!args[i].StartsWith("--", StringComparison.Ordinal))
                        return Path.GetFullPath(args[i]);
                }
            }

            return Path.GetFullPath(Path.Combine("samples", "gh", "workflows"));
        }

        // ---------- 过滤 ----------

        static void FilterSmoke()
        {
            Console.WriteLine();
            Console.WriteLine("-- Filter Elements 匹配逻辑 --");

            var element = new EasyBimElementRef("el-1", "doc", "墙体", "基本墙", 1, "建筑");
            var parameters = new List<EasyBimParameter>
            {
                new EasyBimParameter("编号", "A-01"),
                new EasyBimParameter("厚度", "200"),
                new EasyBimParameter("名称", "外墙A")
            };

            Check("equals 命中", Match(element, parameters, null, null, null, "编号", EasyBimFilterOperator.Equals, "a-01"));
            Check("equals 未命中", !Match(element, parameters, null, null, null, "编号", EasyBimFilterOperator.Equals, "B-02"));
            Check("contains 命中", Match(element, parameters, null, null, null, "名称", EasyBimFilterOperator.Contains, "外墙"));
            Check("exists 命中", Match(element, parameters, null, null, null, "厚度", EasyBimFilterOperator.Exists, string.Empty));
            Check("not-exists 命中", Match(element, parameters, null, null, null, "GH_Area", EasyBimFilterOperator.NotExists, string.Empty));
            Check("not-exists 未命中", !Match(element, parameters, null, null, null, "厚度", EasyBimFilterOperator.NotExists, string.Empty));
            Check("> 命中", Match(element, parameters, null, null, null, "厚度", EasyBimFilterOperator.GreaterThan, "150"));
            Check("> 未命中", !Match(element, parameters, null, null, null, "厚度", EasyBimFilterOperator.GreaterThan, "250"));
            Check("< 命中", Match(element, parameters, null, null, null, "厚度", EasyBimFilterOperator.LessThan, "250"));
            Check("参数缺失不命中", !Match(element, parameters, null, null, null, "GH_Area", EasyBimFilterOperator.Equals, "1"));
            Check("类别不匹配", !Match(element, parameters, "门窗", null, null, string.Empty, EasyBimFilterOperator.Exists, string.Empty));
            Check("图层匹配", Match(element, parameters, null, "建筑", null, string.Empty, EasyBimFilterOperator.Exists, string.Empty));
            Check("类型匹配", Match(element, parameters, null, null, "基本墙", string.Empty, EasyBimFilterOperator.Exists, string.Empty));

            Check("操作符 >", EasyBimFilter.ParseOperator(">") == EasyBimFilterOperator.GreaterThan);
            Check("操作符 =", EasyBimFilter.ParseOperator("=") == EasyBimFilterOperator.Equals);
            Check("操作符 not-exists", EasyBimFilter.ParseOperator("not-exists") == EasyBimFilterOperator.NotExists);

            var unknownRejected = false;
            try
            {
                EasyBimFilter.ParseOperator("like");
            }
            catch (ArgumentException)
            {
                unknownRejected = true;
            }

            Check("未知操作符报错", unknownRejected);
        }

        static bool Match(
            EasyBimElementRef element,
            IReadOnlyList<EasyBimParameter> parameters,
            string category,
            string layer,
            string typeName,
            string key,
            EasyBimFilterOperator op,
            string value)
        {
            string reason;
            return EasyBimFilter.Match(element, parameters, category, layer, typeName, key, op, value, out reason);
        }

        // ---------- 参数 Schema ----------

        static void SchemaSmoke()
        {
            Console.WriteLine();
            Console.WriteLine("-- Parameter Schema 聚合 --");

            var first = new List<EasyBimParameter>
            {
                new EasyBimParameter("厚度", "200"),
                new EasyBimParameter("编号", "A-01"),
                new EasyBimParameter("防火", "true")
            };

            var second = new List<EasyBimParameter>
            {
                new EasyBimParameter("厚度", "300"),
                new EasyBimParameter("编号", "A-02")
            };

            int elementCount;
            var schema = EasyBimParameterSchema.Build(
                new List<IEnumerable<EasyBimParameter>> { first, second },
                out elementCount);

            Check("构件计数", elementCount == 2);
            Check("键数量", schema.Count == 3);
            Check("厚度类型 number", Find(schema, "厚度") != null && Find(schema, "厚度").ValueType == "number");
            Check("编号类型 text", Find(schema, "编号") != null && Find(schema, "编号").ValueType == "text");
            Check("防火类型 boolean", Find(schema, "防火") != null && Find(schema, "防火").ValueType == "boolean");
            Check("厚度出现 2 次", Find(schema, "厚度") != null && Find(schema, "厚度").Occurrence == 2);
            Check("防火出现 1 次", Find(schema, "防火") != null && Find(schema, "防火").Occurrence == 1);
            Check("厚度默认值取首次", Find(schema, "厚度") != null && Find(schema, "厚度").DefaultValue == "200");
            Check("ReadOnly 恒 false[待确认]", Find(schema, "厚度") != null && !Find(schema, "厚度").ReadOnly);
            Check("空值类型 empty", EasyBimParameterSchema.InferType("  ") == "empty");
        }

        static EasyBimParameterSchemaEntry Find(IReadOnlyList<EasyBimParameterSchemaEntry> schema, string key)
        {
            for (var i = 0; i < schema.Count; i++)
            {
                if (string.Equals(schema[i].Key, key, StringComparison.OrdinalIgnoreCase))
                    return schema[i];
            }

            return null;
        }

        // ---------- 包围盒 / 工程量 ----------

        static void MeasureSmoke()
        {
            Console.WriteLine();
            Console.WriteLine("-- BoundingBox / Quantity 计算 --");

            var cube = Cube(0, 0, 0, 1000);
            var bounds = EasyBimGeometryMeasure.ComputeBounds(cube);

            Check("包围盒有效", bounds.IsValid);
            Check("MinX", Near(bounds.MinX, 0));
            Check("MaxZ", Near(bounds.MaxZ, 1000));
            Check("中心 X", Near(bounds.Center.X, 500));
            Check("尺寸 1000", Near(bounds.Width, 1000) && Near(bounds.Height, 1000) && Near(bounds.Depth, 1000));

            var quantity = EasyBimGeometryMeasure.ComputeQuantity(cube);
            Check("三角形数 12", quantity.TriangleCount == 12);
            Check("面积 6e6 mm²", Near(quantity.Area, 6e6));
            Check("体积 1e9 mm³", Near(quantity.Volume, 1e9));

            var polyline = new EasyBimGeometry(
                null,
                new[]
                {
                    new EasyBimCurveData(
                        new[]
                        {
                            new EasyBimPoint3d(0, 0, 0),
                            new EasyBimPoint3d(3000, 0, 0),
                            new EasyBimPoint3d(3000, 4000, 0)
                        },
                        false)
                },
                null);

            var lineQuantity = EasyBimGeometryMeasure.ComputeQuantity(polyline);
            Check("折线长度 7000", Near(lineQuantity.Length, 7000));
            Check("空几何包围盒无效", !EasyBimGeometryMeasure.ComputeBounds(new EasyBimGeometry(null, null, null)).IsValid);
        }

        // ---------- 单位 ----------

        static void UnitsSmoke()
        {
            Console.WriteLine();
            Console.WriteLine("-- 单位换算 --");

            Check("解析 mm", EasyBimUnits.Parse("mm") == EasyBimLengthUnit.Millimeter);
            Check("解析 m", EasyBimUnits.Parse("m") == EasyBimLengthUnit.Meter);
            Check("m 面积系数", Near(EasyBimUnits.AreaFactor(EasyBimLengthUnit.Meter), 1e-6));
            Check("m 体积系数", Near(EasyBimUnits.VolumeFactor(EasyBimLengthUnit.Meter), 1e-9));
            Check("m 长度系数", Near(EasyBimUnits.LengthFactor(EasyBimLengthUnit.Meter), 0.001));

            var rejected = false;
            try
            {
                EasyBimUnits.Parse("inch");
            }
            catch (ArgumentException)
            {
                rejected = true;
            }

            Check("未知单位报错", rejected);
        }

        // ---------- 导出 ----------

        static void ExportSmoke()
        {
            Console.WriteLine();
            Console.WriteLine("-- Export CSV / JSON --");

            var directory = Path.Combine(
                Path.GetTempPath(),
                "easybim-batch4-smoke-" + Guid.NewGuid().ToString("N"));

            try
            {
                var headers = new List<string> { "UniqueId", "Area" };
                var rows = new List<string> { "w1,12.5", "w2 , 7" };

                var csvPath = Path.Combine(directory, "areas.csv");
                var csv = EasyBimTableExport.Write(csvPath, EasyBimExportFormat.Csv, headers, rows);
                Check("CSV 成功", csv.Success && csv.RowCount == 2);
                var csvText = File.ReadAllText(csvPath);
                Check("CSV 表头", csvText.IndexOf("UniqueId,Area", StringComparison.Ordinal) >= 0);
                Check("CSV 行", csvText.IndexOf("w1,12.5", StringComparison.Ordinal) >= 0);
                Check("CSV 去空白", csvText.IndexOf("w2,7", StringComparison.Ordinal) >= 0);

                var jsonPath = Path.Combine(directory, "areas.json");
                var json = EasyBimTableExport.Write(jsonPath, EasyBimExportFormat.Json, headers, rows);
                Check("JSON 成功", json.Success && json.RowCount == 2);
                var jsonText = File.ReadAllText(jsonPath);
                Check("JSON 数组", jsonText.TrimStart().StartsWith("[", StringComparison.Ordinal));
                Check("JSON 键", jsonText.IndexOf("\"UniqueId\"", StringComparison.Ordinal) >= 0);

                var padded = EasyBimTableExport.Write(
                    Path.Combine(directory, "padded.csv"),
                    EasyBimExportFormat.Csv,
                    headers,
                    new List<string> { "only-one-column" });
                Check("缺列补齐", padded.Success && padded.RowCount == 1 &&
                                padded.Message.IndexOf("补齐", StringComparison.Ordinal) >= 0);

                var truncated = EasyBimTableExport.Write(
                    Path.Combine(directory, "truncated.csv"),
                    EasyBimExportFormat.Csv,
                    new List<string> { "A" },
                    new List<string> { "1,2,3" });
                Check("多列截断", truncated.Success && truncated.Message.IndexOf("截断", StringComparison.Ordinal) >= 0);

                var empty = EasyBimTableExport.Write(string.Empty, EasyBimExportFormat.Csv, headers, rows);
                Check("空 Path 失败", !empty.Success && empty.Message.Length > 0);

                var noHeaders = EasyBimTableExport.Write(
                    Path.Combine(directory, "x.csv"),
                    EasyBimExportFormat.Csv,
                    new List<string>(),
                    rows);
                Check("空 Headers 失败", !noHeaders.Success);

                Check("拆分制表符", EasyBimTableExport.SplitRow("a\tb\tc").Count == 3);
                Check("拆分引号", EasyBimTableExport.SplitRow("\"a,b\",c")[0] == "a,b");

                var badFormat = false;
                try
                {
                    EasyBimTableExport.ParseFormat("xml");
                }
                catch (ArgumentException)
                {
                    badFormat = true;
                }

                Check("未知格式报错", badFormat);
            }
            finally
            {
                try
                {
                    if (Directory.Exists(directory))
                        Directory.Delete(directory, true);
                }
                catch
                {
                    // 清理失败不影响结论。
                }
            }
        }

        // ---------- Stub 网关：批量写参数 / 回滚 / 复制 ----------

        static void GatewaySmoke()
        {
            Console.WriteLine();
            Console.WriteLine("-- Stub 网关：批量写参数 / 回滚 / 复制 --");

            var gateway = new StubEasyBimGateway();
            var document = gateway.GetCurrentDocument();

            var draft = new EasyBimElementDraft(
                "墙体",
                "基本墙",
                1,
                Cube(0, 0, 0, 1000),
                new[] { new EasyBimParameter("编号", "A-01") });

            // 必须在事务内创建。
            var outside = gateway.CreateElement(document, null, draft);
            Check("无事务创建被拒绝", !outside.Success);

            IEasyBimTransaction transaction = gateway.BeginTransaction(document);
            var first = gateway.CreateElement(document, transaction, draft);
            var second = gateway.CreateElement(document, transaction, draft);
            Check("事务内创建 1", first.Success);
            Check("事务内创建 2", second.Success);
            Check("提交成功", transaction.Commit().Success);

            var all = gateway.QueryElements(document, new EasyBimElementQuery());
            Check("查询到 2 个构件", all.Count == 2);

            // 批量写参数：一个事务内写所有构件。
            var batch = gateway.BeginTransaction(document);
            for (var i = 0; i < all.Count; i++)
            {
                var write = gateway.SetParameter(document, batch, all[i], "GH_Area", "1");
                Check("批量写参数 " + (i + 1), write.Success);
            }

            Check("批量事务提交", batch.Commit().Success);

            var afterBatch = gateway.GetParameters(document, all[0]);
            Check("读回 GH_Area", HasParameter(afterBatch, "GH_Area", "1"));

            // 失败回滚：第二个构件不存在 → 回滚后第一个构件的修改也应消失。
            var failing = gateway.BeginTransaction(document);
            gateway.SetParameter(document, failing, all[0], "GH_Area", "2");
            var notFound = gateway.SetParameter(
                document,
                failing,
                new EasyBimElementRef("missing", "doc", "墙体", "基本墙", 1, "建筑"),
                "GH_Area",
                "3");
            Check("不存在构件写失败", !notFound.Success);
            Check("失败事务回滚", failing.Rollback().Success);

            var afterRollback = gateway.GetParameters(document, all[0]);
            Check("回滚后读回旧值", HasParameter(afterRollback, "GH_Area", "1"));

            // 复制：Add（平移几何）+ Transform（绕副本中心旋转 90°）。
            var sourceGeometry = gateway.GetGeometry(document, all[0], new EasyBimGeometryOptions());
            var copyTransform = gateway.BeginTransaction(document);
            var moved = Translate(sourceGeometry, 2000, 0, 0);
            var copy = gateway.CreateElement(
                document,
                copyTransform,
                new EasyBimElementDraft("墙体", "基本墙", 1, moved, new[] { new EasyBimParameter("编号", "A-01") }));
            Check("复制创建成功", copy.Success);

            var copyBounds = EasyBimGeometryMeasure.ComputeBounds(moved);
            var rotate = gateway.TransformElement(
                document,
                copyTransform,
                copy.Element,
                RotationAboutZ(copyBounds.Center.X, copyBounds.Center.Y, Math.PI / 2));
            Check("副本变换成功", rotate.Success);
            Check("复制事务提交", copyTransform.Commit().Success);

            var afterCopy = gateway.QueryElements(document, new EasyBimElementQuery());
            Check("构件数 3", afterCopy.Count == 3);

            var copiedGeometry = gateway.GetGeometry(document, copy.Element, new EasyBimGeometryOptions());
            var copiedBounds = EasyBimGeometryMeasure.ComputeBounds(copiedGeometry);
            Check("副本中心 X=2500", Near(copiedBounds.Center.X, 2500));
            Check("副本旋转后尺寸不变", Near(copiedBounds.Width, 1000) && Near(copiedBounds.Depth, 1000));

            var copiedParameters = gateway.GetParameters(document, copy.Element);
            Check("副本带参数", HasParameter(copiedParameters, "编号", "A-01"));
        }

        static bool HasParameter(IReadOnlyList<EasyBimParameter> parameters, string key, string value)
        {
            for (var i = 0; i < parameters.Count; i++)
            {
                if (string.Equals(parameters[i].Key, key, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(parameters[i].Value, value, StringComparison.Ordinal))
                    return true;
            }

            return false;
        }

        // ---------- 工作流目录 / 清单 ----------

        static void CatalogSmoke(string samplesDirectory)
        {
            Console.WriteLine();
            Console.WriteLine("-- 工作流目录与 workflow.json（" + samplesDirectory + "） --");

            var expected = new Dictionary<string, string>
            {
                { "wall-area-parameter", "1.0.0" },
                { "selection-batch-parameter", "1.0.0" },
                { "layer-quantity", "1.0.0" },
                { "missing-parameter-check", "1.0.0" }
            };

            foreach (var pair in expected)
            {
                var manifest = Path.Combine(samplesDirectory, pair.Key, GhWorkflowCatalog.ManifestFileName);
                Check("清单存在：" + pair.Key, File.Exists(manifest));

                var buildScript = Path.Combine(samplesDirectory, pair.Key, "build-workflow.ps1");
                Check("生成脚本存在：" + pair.Key, File.Exists(buildScript));
            }

            var directory = Path.Combine(
                Path.GetTempPath(),
                "easybim-workflow-smoke-" + Guid.NewGuid().ToString("N"));

            try
            {
                foreach (var pair in expected)
                {
                    var target = Path.Combine(directory, pair.Key);
                    Directory.CreateDirectory(target);

                    var manifest = Path.Combine(samplesDirectory, pair.Key, GhWorkflowCatalog.ManifestFileName);
                    if (File.Exists(manifest))
                        File.Copy(manifest, Path.Combine(target, GhWorkflowCatalog.ManifestFileName));

                    File.WriteAllText(Path.Combine(target, pair.Key + ".ghx"), "<ghx/>");
                }

                var plain = Path.Combine(directory, "plain");
                Directory.CreateDirectory(plain);
                File.WriteAllText(Path.Combine(plain, "plain-workflow.ghx"), "<ghx/>");

                var broken = Path.Combine(directory, "broken");
                Directory.CreateDirectory(broken);
                File.WriteAllText(Path.Combine(broken, "broken.ghx"), "<ghx/>");
                File.WriteAllText(Path.Combine(broken, GhWorkflowCatalog.ManifestFileName), "{ \"name\": ");

                var scan = GhWorkflowCatalog.Scan(directory);
                Check("目录存在", scan.DirectoryExists);
                Check("扫描到 6 个 .ghx", scan.Workflows.Count == 6);
                Check("bad JSON 有警告", scan.Warnings.Count > 0);

                foreach (var pair in expected)
                {
                    var workflow = FindWorkflow(scan, pair.Key);
                    Check("清单可解析：" + pair.Key, workflow != null);
                    if (workflow == null)
                        continue;

                    Check("版本 " + pair.Key, workflow.Version == pair.Value);
                    Check("显示名含版本 " + pair.Key, workflow.DisplayName.IndexOf(pair.Value, StringComparison.Ordinal) >= 0);
                    Check("有元数据 " + pair.Key, workflow.HasMetadata);
                    Check("有输入 " + pair.Key, workflow.Inputs.Count > 0);
                    Check("有输出 " + pair.Key, workflow.Outputs.Count > 0);
                }

                var selection = FindWorkflow(scan, "selection-batch-parameter");
                Check("选择集模板输入 Key", selection != null && FindInput(selection, "Key") != null);
                Check("选择集模板输出 SuccessCount",
                    selection != null && selection.Outputs.Contains("SuccessCount"));

                var layer = FindWorkflow(scan, "layer-quantity");
                Check("图层模板输入 Units", layer != null && FindInput(layer, "Units") != null);

                var missing = FindWorkflow(scan, "missing-parameter-check");
                Check("缺参模板输入 ParameterKey", missing != null && FindInput(missing, "ParameterKey") != null);
                Check("缺参模板输出 MissingCount", missing != null && missing.Outputs.Contains("MissingCount"));

                var plainWorkflow = FindWorkflow(scan, "plain-workflow");
                Check("无元数据也列出", plainWorkflow != null);
                Check("无元数据无版本", plainWorkflow != null && plainWorkflow.Version.Length == 0);
                Check("无元数据用文件名", plainWorkflow != null && plainWorkflow.DisplayName == "plain-workflow");

                var brokenWorkflow = FindWorkflow(scan, "broken");
                Check("坏 JSON 仍列出", brokenWorkflow != null);
                Check("坏 JSON 按文件名", brokenWorkflow != null && brokenWorkflow.Name == "broken");
            }
            finally
            {
                try
                {
                    if (Directory.Exists(directory))
                        Directory.Delete(directory, true);
                }
                catch
                {
                    // 清理失败不影响结论。
                }
            }
        }

        static GhWorkflowInfo FindWorkflow(GhWorkflowScanResult scan, string folderOrBaseName)
        {
            for (var i = 0; i < scan.Workflows.Count; i++)
            {
                var workflow = scan.Workflows[i];
                var fileName = Path.GetFileNameWithoutExtension(workflow.GhxPath);
                if (string.Equals(fileName, folderOrBaseName, StringComparison.OrdinalIgnoreCase))
                    return workflow;
            }

            return null;
        }

        static GhWorkflowInput FindInput(GhWorkflowInfo workflow, string name)
        {
            for (var i = 0; i < workflow.Inputs.Count; i++)
            {
                if (string.Equals(workflow.Inputs[i].Name, name, StringComparison.OrdinalIgnoreCase))
                    return workflow.Inputs[i];
            }

            return null;
        }

        // ---------- 几何辅助 ----------

        static EasyBimGeometry Cube(double x, double y, double z, double size)
        {
            var vertices = new[]
            {
                new EasyBimPoint3d(x, y, z),
                new EasyBimPoint3d(x + size, y, z),
                new EasyBimPoint3d(x + size, y + size, z),
                new EasyBimPoint3d(x, y + size, z),
                new EasyBimPoint3d(x, y, z + size),
                new EasyBimPoint3d(x + size, y, z + size),
                new EasyBimPoint3d(x + size, y + size, z + size),
                new EasyBimPoint3d(x, y + size, z + size)
            };

            var indices = new[]
            {
                0, 3, 2, 0, 2, 1,
                4, 5, 6, 4, 6, 7,
                0, 1, 5, 0, 5, 4,
                1, 2, 6, 1, 6, 5,
                2, 3, 7, 2, 7, 6,
                3, 0, 4, 3, 4, 7
            };

            return new EasyBimGeometry(
                null,
                null,
                new[] { new EasyBimMeshData(vertices, indices) });
        }

        static EasyBimGeometry Translate(EasyBimGeometry geometry, double dx, double dy, double dz)
        {
            var points = new List<EasyBimPoint3d>();
            for (var i = 0; i < geometry.Points.Count; i++)
                points.Add(Move(geometry.Points[i], dx, dy, dz));

            var curves = new List<EasyBimCurveData>();
            for (var i = 0; i < geometry.Curves.Count; i++)
            {
                var moved = new List<EasyBimPoint3d>();
                for (var p = 0; p < geometry.Curves[i].Points.Count; p++)
                    moved.Add(Move(geometry.Curves[i].Points[p], dx, dy, dz));

                curves.Add(new EasyBimCurveData(moved, geometry.Curves[i].Closed));
            }

            var meshes = new List<EasyBimMeshData>();
            for (var i = 0; i < geometry.Meshes.Count; i++)
            {
                var mesh = geometry.Meshes[i];
                var moved = new List<EasyBimPoint3d>();
                for (var v = 0; v < mesh.Vertices.Count; v++)
                    moved.Add(Move(mesh.Vertices[v], dx, dy, dz));

                meshes.Add(new EasyBimMeshData(moved, mesh.FaceIndices));
            }

            return new EasyBimGeometry(points, curves, meshes);
        }

        static EasyBimPoint3d Move(EasyBimPoint3d point, double dx, double dy, double dz)
        {
            return point == null ? null : new EasyBimPoint3d(point.X + dx, point.Y + dy, point.Z + dz);
        }

        static EasyBimTransform RotationAboutZ(double centerX, double centerY, double radians)
        {
            var cos = Math.Cos(radians);
            var sin = Math.Sin(radians);

            return new EasyBimTransform(
                cos, -sin, 0, centerX - cos * centerX + sin * centerY,
                sin, cos, 0, centerY - sin * centerX - cos * centerY,
                0, 0, 1, 0,
                0, 0, 0, 1);
        }

        // ---------- 断言 ----------

        static void Check(string name, bool success)
        {
            checks++;
            if (!success)
                failures++;

            Console.WriteLine((success ? "[PASS] " : "[FAIL] ") + name);
        }

        static bool Near(double actual, double expected)
        {
            return Math.Abs(actual - expected) <= 1e-6 * Math.Max(1.0, Math.Abs(expected));
        }
    }
}
