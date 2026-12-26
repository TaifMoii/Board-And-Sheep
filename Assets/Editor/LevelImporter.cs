using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using RaoCuu.Data;
using RaoCuu.Gameplay;

namespace RaoCuu.EditorTools
{
    /// <summary>
    /// Nhập bộ level từ file JSON (ví dụ levels_first30.json) thành các asset LevelData,
    /// rồi tuỳ chọn gán luôn vào GameController trong scene đang mở.
    /// Menu: Tools > Rao Cuu > Import Levels From JSON.
    /// Đặt file này trong một thư mục tên Editor (ví dụ Assets/Editor/).
    /// </summary>
    public static class LevelImporter
    {
        const string DefaultFolder = "Assets/ScriptableObjects/Levels";

        [Serializable]
        public sealed class Entry
        {
            public string id;
            public int width;
            public int height;
            public int parFences;
            public int maxFences;
            public bool parProven;
            public List<Vector2Int> sheepCells;
            public List<EdgeData> solutionFences;
        }

        [Serializable]
        public sealed class LevelSetFile
        {
            public List<Entry> levels;
        }

        [MenuItem("Tools/Rao Cuu/Import Levels From JSON...")]
        static void ImportFromMenu()
        {
            string file = EditorUtility.OpenFilePanel("Chọn file level JSON", Application.dataPath, "json");
            if (string.IsNullOrEmpty(file)) return;
            Import(file, DefaultFolder);
        }

        public static void Import(string jsonFile, string folder)
        {
            LevelSetFile set;
            try
            {
                set = JsonUtility.FromJson<LevelSetFile>(File.ReadAllText(jsonFile));
            }
            catch (Exception e)
            {
                EditorUtility.DisplayDialog("Không đọc được file", e.Message, "OK");
                return;
            }

            if (set == null || set.levels == null || set.levels.Count == 0)
            {
                EditorUtility.DisplayDialog("File rỗng", "Không tìm thấy level nào trong file JSON.", "OK");
                return;
            }

            EnsureFolder(folder);

            var assets = new List<LevelData>(set.levels.Count);
            int invalid = 0;

            try
            {
                for (int i = 0; i < set.levels.Count; i++)
                {
                    var entry = set.levels[i];
                    EditorUtility.DisplayProgressBar("Nhập level", entry.id, (float)i / set.levels.Count);

                    string path = $"{folder}/{entry.id}.asset";
                    var existing = AssetDatabase.LoadAssetAtPath<LevelData>(path);
                    var data = existing != null ? existing : ScriptableObject.CreateInstance<LevelData>();

                    // Ghi đè asset cũ thì giữ levelId cũ để không mất tiến độ đã lưu của người chơi.
                    if (string.IsNullOrEmpty(data.levelId)) data.levelId = entry.id;

                    data.width = entry.width;
                    data.height = entry.height;
                    data.sheepCells = new List<Vector2Int>(entry.sheepCells);
                    data.solutionFences = new List<EdgeData>(entry.solutionFences);
                    data.parFences = entry.parFences;
                    data.maxFences = entry.maxFences;

                    if (existing == null) AssetDatabase.CreateAsset(data, path);
                    else EditorUtility.SetDirty(data);

                    if (!data.Validate(out string error))
                    {
                        invalid++;
                        Debug.LogError($"{entry.id}: level không hợp lệ: {error}", data);
                    }

                    assets.Add(data);
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }

            Debug.Log($"Đã nhập {assets.Count} level vào {folder} ({invalid} level không hợp lệ).");
            if (assets.Count > 0) EditorGUIUtility.PingObject(assets[0]);

            OfferAssignToController(assets);
        }

        static void OfferAssignToController(List<LevelData> assets)
        {
            var controller = UnityEngine.Object.FindFirstObjectByType<GameController>();
            if (controller == null) return;

            bool assign = EditorUtility.DisplayDialog(
                "Gán level",
                $"Gán {assets.Count} level (theo thứ tự) vào GameController trong scene đang mở?",
                "Gán", "Bỏ qua");
            if (!assign) return;

            var so = new SerializedObject(controller);
            var levels = so.FindProperty("levels");
            levels.arraySize = assets.Count;
            for (int i = 0; i < assets.Count; i++)
                levels.GetArrayElementAtIndex(i).objectReferenceValue = assets[i];
            so.ApplyModifiedProperties();

            EditorSceneManager.MarkSceneDirty(controller.gameObject.scene);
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
