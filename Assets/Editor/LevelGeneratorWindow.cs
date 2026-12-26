using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using RaoCuu.Core;
using RaoCuu.Data;

namespace RaoCuu.EditorTools
{
    /// <summary>
    /// Cửa sổ sinh level hàng loạt. Menu: Tools > Rao Cuu > Level Generator.
    /// Đặt file này trong một thư mục tên Editor (ví dụ Assets/Editor/).
    /// </summary>
    public sealed class LevelGeneratorWindow : EditorWindow
    {
        [Header("Kích thước (tăng dần từ nhỏ tới lớn qua các level)")]
        [SerializeField] int minWidth = 4;
        [SerializeField] int minHeight = 4;
        [SerializeField] int maxWidth = 7;
        [SerializeField] int maxHeight = 7;

        [Header("Cừu và vùng")]
        [SerializeField] float cellsPerSheep = 5f;
        [SerializeField] int minRegionSize = 2;
        [SerializeField] int maxRegionSize = 0;
        [SerializeField] float balance = 0.5f;

        [Header("Par và độ khó")]
        [SerializeField] int attemptsPerLevel = 40;
        [SerializeField] int solveNodes = 150000;
        [SerializeField] int minParFences = 0;
        [SerializeField] bool requireProvenPar = false;
        [Tooltip("-1 = không giới hạn số rào. 0 = đúng bằng par (khó). N = par + N.")]
        [SerializeField] int fenceLimitSlack = -1;

        [Header("Xuất file")]
        [SerializeField] string outputFolder = "Assets/ScriptableObjects/Levels";
        [SerializeField] string namePrefix = "Level_";
        [SerializeField] int levelCount = 30;
        [SerializeField] int startIndex = 1;
        [SerializeField] int seed = 0;
        [SerializeField] bool overwrite = false;

        Vector2 scroll;
        GeneratedLevel preview;
        string previewInfo;

        [MenuItem("Tools/Rao Cuu/Level Generator")]
        static void Open()
        {
            var window = GetWindow<LevelGeneratorWindow>("Level Generator");
            window.minSize = new Vector2(360, 520);
        }

        void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);

            EditorGUILayout.LabelField("Kích thước (nhỏ tới lớn qua các level)", EditorStyles.boldLabel);
            minWidth = EditorGUILayout.IntSlider("Rộng nhỏ nhất", minWidth, 3, 9);
            minHeight = EditorGUILayout.IntSlider("Cao nhỏ nhất", minHeight, 3, 9);
            maxWidth = EditorGUILayout.IntSlider("Rộng lớn nhất", maxWidth, 3, 9);
            maxHeight = EditorGUILayout.IntSlider("Cao lớn nhất", maxHeight, 3, 9);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Cừu và vùng", EditorStyles.boldLabel);
            cellsPerSheep = EditorGUILayout.Slider(
                new GUIContent("Ô cho mỗi cừu", "Càng nhỏ thì càng nhiều cừu, nhiều vùng nhỏ."), cellsPerSheep, 3f, 8f);
            minRegionSize = EditorGUILayout.IntSlider("Vùng nhỏ nhất (ô)", minRegionSize, 1, 4);
            maxRegionSize = EditorGUILayout.IntField(new GUIContent("Vùng lớn nhất (0 = không giới hạn)"), maxRegionSize);
            balance = EditorGUILayout.Slider(
                new GUIContent("Cân bằng vùng", "Cao thì các vùng đều nhau hơn."), balance, 0f, 1.5f);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Par và độ khó", EditorStyles.boldLabel);
            attemptsPerLevel = EditorGUILayout.IntSlider("Số lần thử mỗi level", attemptsPerLevel, 1, 200);
            solveNodes = EditorGUILayout.IntField(
                new GUIContent("Ngân sách tìm par (node)", "Càng cao càng chắc par tối ưu nhưng sinh chậm hơn."), solveNodes);
            minParFences = EditorGUILayout.IntField(
                new GUIContent("Par tối thiểu (0 = không lọc)", "Bỏ level quá dễ có par thấp hơn mức này."), minParFences);
            requireProvenPar = EditorGUILayout.Toggle(
                new GUIContent("Chỉ nhận par đã chứng minh tối ưu"), requireProvenPar);
            fenceLimitSlack = EditorGUILayout.IntField(
                new GUIContent("Giới hạn rào = par + N (-1: không giới hạn)"), fenceLimitSlack);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Xuất file", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                outputFolder = EditorGUILayout.TextField("Thư mục", outputFolder);
                if (GUILayout.Button("...", GUILayout.Width(30)))
                {
                    string picked = EditorUtility.OpenFolderPanel("Chọn thư mục trong Assets", "Assets", "");
                    if (!string.IsNullOrEmpty(picked))
                    {
                        string projectPath = System.IO.Path.GetDirectoryName(Application.dataPath)
                            .Replace('\\', '/') + "/";
                        picked = picked.Replace('\\', '/');
                        if (picked.StartsWith(projectPath)) outputFolder = picked.Substring(projectPath.Length);
                        else EditorUtility.DisplayDialog("Thư mục không hợp lệ", "Hãy chọn thư mục nằm trong Assets.", "OK");
                    }
                }
            }
            namePrefix = EditorGUILayout.TextField("Tiền tố tên", namePrefix);
            levelCount = EditorGUILayout.IntSlider("Số level", levelCount, 1, 200);
            startIndex = EditorGUILayout.IntField("Số thứ tự bắt đầu", startIndex);
            seed = EditorGUILayout.IntField(new GUIContent("Seed (0 = ngẫu nhiên)"), seed);
            overwrite = EditorGUILayout.Toggle(
                new GUIContent("Ghi đè level trùng tên", "Tắt: bỏ qua số đã có file, dùng số kế tiếp."), overwrite);

            EditorGUILayout.Space();
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Xem thử 1 level", GUILayout.Height(28))) GeneratePreview();
                if (GUILayout.Button("Sinh level", GUILayout.Height(28))) GenerateBatch();
            }

            if (preview != null)
            {
                EditorGUILayout.Space();
                EditorGUILayout.LabelField("Xem thử (nền màu = vùng đất, nét đen = rào, chấm trắng = cừu)", EditorStyles.miniBoldLabel);
                DrawPreview(preview);
                EditorGUILayout.HelpBox(previewInfo, MessageType.None);
            }

            EditorGUILayout.EndScrollView();
        }

        // ---------- Xem thử ----------

        void GeneratePreview()
        {
            int sheepCount = SheepCountFor(maxWidth, maxHeight);
            var settings = BuildSettings(maxWidth, maxHeight, sheepCount);
            int previewSeed = seed != 0 ? seed : Environment.TickCount;

            try
            {
                if (LevelGenerator.TryGenerate(settings, previewSeed, out var level))
                {
                    preview = level;
                    previewInfo = Describe(level);
                }
                else
                {
                    preview = null;
                    ShowNotification(new GUIContent("Không sinh được. Thử tăng số lần thử hoặc giảm bộ lọc."));
                }
            }
            catch (ArgumentException e)
            {
                preview = null;
                EditorUtility.DisplayDialog("Cài đặt không hợp lệ", e.Message, "OK");
            }
        }

        static string Describe(GeneratedLevel level)
        {
            string proven = level.ParProven ? "đã chứng minh tối ưu" : "chưa chắc tối ưu (hết ngân sách)";
            return $"{level.Width}x{level.Height}, {level.Sheep.Count} cừu\n" +
                   $"Par: {level.ParFences} rào ({proven})\n" +
                   $"Cách chia ban đầu dùng {level.InitialFences} rào, tiết kiệm được {level.InitialFences - level.ParFences}\n" +
                   $"Seed {level.Seed}, thử {level.Attempts} lần, {level.SearchNodes} node";
        }

        static void DrawPreview(GeneratedLevel g)
        {
            Rect area = GUILayoutUtility.GetRect(260f, 260f, GUILayout.ExpandWidth(false));
            float cell = Mathf.Min(area.width / g.Width, area.height / g.Height);
            float top = area.yMax;

            for (int y = 0; y < g.Height; y++)
            {
                for (int x = 0; x < g.Width; x++)
                {
                    int label = g.Labels[x + y * g.Width];
                    Color color = Color.HSVToRGB((label * 0.618f) % 1f, 0.35f, 0.95f);
                    EditorGUI.DrawRect(new Rect(area.x + x * cell, top - (y + 1) * cell, cell, cell), color);
                }
            }

            foreach (var e in g.SolutionFences)
            {
                Rect r = e.Kind == EdgeKind.Vertical
                    ? new Rect(area.x + e.X * cell - 1.5f, top - (e.Y + 1) * cell, 3f, cell)
                    : new Rect(area.x + e.X * cell, top - e.Y * cell - 1.5f, cell, 3f);
                EditorGUI.DrawRect(r, Color.black);
            }

            foreach (var (sx, sy) in g.Sheep)
            {
                float cx = area.x + (sx + 0.5f) * cell;
                float cy = top - (sy + 0.5f) * cell;
                EditorGUI.DrawRect(new Rect(cx - 7f, cy - 7f, 14f, 14f), Color.black);
                EditorGUI.DrawRect(new Rect(cx - 5f, cy - 5f, 10f, 10f), Color.white);
            }
        }

        // ---------- Sinh hàng loạt ----------

        int SheepCountFor(int w, int h)
        {
            int cells = w * h;
            int max = Mathf.Min(LevelSolver.MaxSheep, cells / Mathf.Max(1, minRegionSize));
            int wanted = Mathf.RoundToInt(cells / cellsPerSheep);
            return Mathf.Clamp(wanted, Mathf.Min(2, max), max);
        }

        GeneratorSettings BuildSettings(int w, int h, int sheepCount)
        {
            return new GeneratorSettings
            {
                Width = w,
                Height = h,
                SheepCount = sheepCount,
                MinRegionSize = minRegionSize,
                MaxRegionSize = maxRegionSize,
                Balance = balance,
                MaxAttempts = attemptsPerLevel,
                MaxSolveNodes = solveNodes,
                MinParFences = minParFences,
                RequireProvenPar = requireProvenPar
            };
        }

        void GenerateBatch()
        {
            if (!outputFolder.StartsWith("Assets"))
            {
                EditorUtility.DisplayDialog("Thư mục không hợp lệ", "Thư mục xuất phải nằm trong Assets.", "OK");
                return;
            }

            EnsureFolder(outputFolder);

            int baseSeed = seed != 0 ? seed : Environment.TickCount;
            int index = startIndex;
            int created = 0;
            int failed = 0;
            LevelData first = null;

            try
            {
                for (int i = 0; i < levelCount; i++)
                {
                    float t = levelCount == 1 ? 0f : (float)i / (levelCount - 1);
                    if (EditorUtility.DisplayCancelableProgressBar(
                            "Sinh level", $"Level {i + 1}/{levelCount}", (float)i / levelCount))
                        break;

                    int w = Mathf.RoundToInt(Mathf.Lerp(minWidth, maxWidth, t));
                    int h = Mathf.RoundToInt(Mathf.Lerp(minHeight, maxHeight, t));
                    int sheepCount = SheepCountFor(w, h);

                    GeneratedLevel level = null;
                    for (int extra = 0; extra < 3 && level == null; extra++)
                    {
                        // Nếu không sinh được thì thêm cừu (nhiều vùng nhỏ thì dễ ghép hơn) rồi thử lại.
                        int count = Mathf.Min(LevelSolver.MaxSheep, sheepCount + extra);
                        var settings = BuildSettings(w, h, count);
                        LevelGenerator.TryGenerate(settings, baseSeed + i * 7919 + extra * 104729, out level);
                    }

                    if (level == null)
                    {
                        failed++;
                        Debug.LogWarning($"Không sinh được level {w}x{h}. Thử nới bộ lọc par hoặc tăng số lần thử.");
                        continue;
                    }

                    string levelName;
                    string path;
                    do
                    {
                        levelName = $"{namePrefix}{index:D3}";
                        path = $"{outputFolder}/{levelName}.asset";
                        if (overwrite || string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(path))) break;
                        index++;
                    } while (true);
                    index++;

                    var data = WriteAsset(path, levelName, level);
                    if (first == null) first = data;
                    created++;
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }

            Debug.Log($"Sinh level xong: tạo/cập nhật {created}, thất bại {failed}, thư mục {outputFolder}.");
            if (first != null)
            {
                Selection.activeObject = first;
                EditorGUIUtility.PingObject(first);
            }
        }

        LevelData WriteAsset(string path, string levelName, GeneratedLevel level)
        {
            var existing = AssetDatabase.LoadAssetAtPath<LevelData>(path);
            var data = existing != null ? existing : ScriptableObject.CreateInstance<LevelData>();

            // Giữ levelId cũ khi ghi đè để không mất tiến độ đã lưu của người chơi.
            if (string.IsNullOrEmpty(data.levelId)) data.levelId = levelName;

            data.width = level.Width;
            data.height = level.Height;

            data.sheepCells = new List<Vector2Int>(level.Sheep.Count);
            foreach (var (x, y) in level.Sheep) data.sheepCells.Add(new Vector2Int(x, y));

            data.solutionFences = new List<EdgeData>(level.SolutionFences.Count);
            foreach (var edge in level.SolutionFences) data.solutionFences.Add(EdgeData.From(edge));

            data.parFences = level.ParFences;
            data.maxFences = fenceLimitSlack >= 0 ? level.ParFences + fenceLimitSlack : 0;

            if (existing == null) AssetDatabase.CreateAsset(data, path);
            else EditorUtility.SetDirty(data);

            if (!data.Validate(out string error))
                Debug.LogError($"{levelName}: level sinh ra không hợp lệ: {error}", data);

            return data;
        }

        static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;

            string[] parts = folder.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }
    }
}
