using System.IO;
using UnityEditor;
using UnityEngine;
using RaoCuu.Data;

namespace RaoCuu.EditorTools
{
    /// <summary>
    /// Công cụ trong Editor để xem và xóa dữ liệu lưu của game.
    /// Đặt file này trong một thư mục tên Editor (ví dụ Assets/Editor/).
    /// </summary>
    public static class SaveTools
    {
        [MenuItem("Tools/Rao Cuu/Open Save Folder")]
        static void OpenSaveFolder()
        {
            EditorUtility.RevealInFinder(Application.persistentDataPath);
        }

        [MenuItem("Tools/Rao Cuu/Delete Save Data")]
        static void DeleteSaveData()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("Xóa dữ liệu",
                    "Hãy bấm Stop để dừng game trước. Đang chạy thì game giữ dữ liệu trong bộ nhớ và sẽ ghi lại file khi thoát.",
                    "OK");
                return;
            }

            string path = SaveService.DefaultPath;
            if (!File.Exists(path))
            {
                EditorUtility.DisplayDialog("Xóa dữ liệu", "Chưa có file lưu nào để xóa.", "OK");
                return;
            }

            bool confirmed = EditorUtility.DisplayDialog("Xóa dữ liệu",
                "Xóa toàn bộ tiến độ đã lưu (level đã qua, số sao, cài đặt âm thanh)? Không thể hoàn tác.",
                "Xóa", "Hủy");
            if (!confirmed) return;

            // File.Delete không báo lỗi nếu file không tồn tại, nên xóa luôn các file phụ.
            File.Delete(path);
            File.Delete(path + ".tmp");
            File.Delete(path + ".corrupt");

            Debug.Log($"Đã xóa dữ liệu lưu: {path}");
        }
    }
}
