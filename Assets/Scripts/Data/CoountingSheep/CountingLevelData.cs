using UnityEngine;

[CreateAssetMenu(fileName = "CountingLevel_", menuName = "WolfAndSheep/Counting Level Data")]
public class CountingLevelData : ScriptableObject
{
    [Header("Thông tin màn học đếm")]
    public string levelTitle = "Màn 1: Đếm tới 3";
    [TextArea] public string instructionText = "Hãy đếm xem có bao nhiêu chú cừu nhảy qua hàng rào!";

    [Header("Mục tiêu & Nhịp độ")]
    [Min(1)] public int targetSheepCount = 3; // Số cừu cần đếm đúng ở màn này
    [Min(0.2f)] public float spawnInterval = 1.6f; // Khoảng cách thời gian giữa các lần cừu chạy tới
    [Min(0.5f)] public float sheepWalkSpeed = 2.2f; // Chạy vừa phải để trẻ kịp đếm
}