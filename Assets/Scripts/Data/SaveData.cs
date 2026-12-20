using System;
using System.Collections.Generic;

namespace RaoCuu.Data
{
    /// <summary>Kết quả tốt nhất của một level.</summary>
    [Serializable]
    public sealed class LevelRecord
    {
        public string levelId;
        public int stars;
        public int bestFences;
    }

    /// <summary>Toàn bộ dữ liệu lưu. Được ghi ra JSON bằng <see cref="SaveService"/>.</summary>
    [Serializable]
    public sealed class SaveData
    {
        /// <summary>Tăng số này khi đổi cấu trúc dữ liệu để sau này còn biết cách chuyển đổi.</summary>
        public int version = 1;

        public List<LevelRecord> levels = new List<LevelRecord>();

        public bool soundOn = true;
        public bool musicOn = true;
    }
}
