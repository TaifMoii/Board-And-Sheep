using System;
using System.IO;
using UnityEngine;

namespace RaoCuu.Data
{
    /// <summary>
    /// Lưu và đọc tiến độ dưới dạng JSON trong persistentDataPath.
    /// Ghi qua file tạm để tránh hỏng file khi bị tắt giữa chừng, và sao lưu file hỏng thay vì xóa.
    /// </summary>
    public sealed class SaveService
    {
        readonly string path;
        bool dirty;

        public SaveData Data { get; private set; } = new SaveData();

        public static string DefaultPath => Path.Combine(Application.persistentDataPath, "rao_cuu_save.json");

        public SaveService(string path)
        {
            this.path = path ?? throw new ArgumentNullException(nameof(path));
        }

        public void Load()
        {
            dirty = false;

            try
            {
                if (!File.Exists(path))
                {
                    Data = new SaveData();
                    return;
                }

                string json = File.ReadAllText(path);
                var loaded = JsonUtility.FromJson<SaveData>(json);
                Data = loaded ?? new SaveData();
                if (Data.levels == null) Data.levels = new System.Collections.Generic.List<LevelRecord>();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Không đọc được file lưu, dùng dữ liệu mới. {e.Message}");
                BackupCorruptFile();
                Data = new SaveData();
            }
        }

        /// <summary>Ghi ra đĩa nếu có thay đổi. Trả về true nếu không có lỗi.</summary>
        public bool Save()
        {
            if (!dirty) return true;

            try
            {
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(Data, true));
                if (File.Exists(path)) File.Delete(path);
                File.Move(tmp, path);
                dirty = false;
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Không ghi được file lưu. {e.Message}");
                return false;
            }
        }

        public LevelRecord Find(string levelId)
        {
            if (string.IsNullOrEmpty(levelId)) return null;
            foreach (var record in Data.levels)
                if (record.levelId == levelId) return record;
            return null;
        }

        public int GetStars(string levelId) => Find(levelId)?.stars ?? 0;

        public bool IsCompleted(string levelId) => GetStars(levelId) > 0;

        public int TotalStars
        {
            get
            {
                int sum = 0;
                foreach (var record in Data.levels) sum += record.stars;
                return sum;
            }
        }

        /// <summary>Ghi kết quả một lần chơi. Trả về true nếu đây là kết quả tốt nhất (hoặc lần đầu qua màn).</summary>
        public bool RecordResult(string levelId, int stars, int fencesUsed)
        {
            if (string.IsNullOrEmpty(levelId)) return false;

            var record = Find(levelId);
            if (record == null)
            {
                Data.levels.Add(new LevelRecord { levelId = levelId, stars = stars, bestFences = fencesUsed });
                dirty = true;
                return true;
            }

            bool better = stars > record.stars || (stars == record.stars && fencesUsed < record.bestFences);
            if (better)
            {
                record.stars = stars;
                record.bestFences = fencesUsed;
                dirty = true;
            }
            return better;
        }

        public void SetSound(bool on)
        {
            if (Data.soundOn == on) return;
            Data.soundOn = on;
            dirty = true;
        }

        public void SetMusic(bool on)
        {
            if (Data.musicOn == on) return;
            Data.musicOn = on;
            dirty = true;
        }

        public void ResetAll()
        {
            Data = new SaveData();
            dirty = true;
            Save();
        }

        void BackupCorruptFile()
        {
            try
            {
                if (File.Exists(path))
                    File.Copy(path, path + ".corrupt", true);
            }
            catch
            {
                // Không sao, chỉ là sao lưu.
            }
        }
    }
}
