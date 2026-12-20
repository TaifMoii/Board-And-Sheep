using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;

[RequireComponent(typeof(AudioSource))]
public class DriveMusicStreamer : MonoBehaviour
{
    [Header("Dán danh sách link chia sẻ Google Drive vào đây")]
    public List<string> driveLinks = new List<string>();

    [Header("Cấu hình phát")]
    public AudioType audioFormat = AudioType.MPEG; // Chọn MPEG cho .mp3, OGGVORBIS cho .ogg
    public bool playOnStart = true;
    public bool loopPlaylist = true;

    private AudioSource audioSource;
    private int currentIndex = 0;
    private bool isLoading = false;

    void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        audioSource.loop = false;
    }

    void Start()
    {
        if (playOnStart && driveLinks.Count > 0)
        {
            StartCoroutine(StreamAndPlayTrack(currentIndex));
        }
    }

    void Update()
    {
        // Tự động chuyển bài khi bài hiện tại phát xong và không trong trạng thái đang tải
        if (!isLoading && driveLinks.Count > 0 && !audioSource.isPlaying && audioSource.time == 0f)
        {
            NextTrack();
        }
    }

    public void NextTrack()
    {
        currentIndex++;
        if (currentIndex >= driveLinks.Count)
        {
            if (loopPlaylist)
                currentIndex = 0;
            else
                return;
        }
        StartCoroutine(StreamAndPlayTrack(currentIndex));
    }

    private IEnumerator StreamAndPlayTrack(int index)
    {
        isLoading = true;
        string directUrl = ConvertToDirectDriveLink(driveLinks[index]);
        Debug.Log($"Đang tải nhạc từ Drive (Bài {index + 1})...");

        using (UnityWebRequest request = UnityWebRequestMultimedia.GetAudioClip(directUrl, audioFormat))
        {
            // Bật streamAudio để phát ngay khi có dữ liệu thay vì đợi tải xong 100%
            ((DownloadHandlerAudioClip)request.downloadHandler).streamAudio = true;

            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success)
            {
                // Giải phóng clip cũ khỏi bộ nhớ tránh tràn RAM
                if (audioSource.clip != null)
                {
                    Destroy(audioSource.clip);
                }

                AudioClip clip = DownloadHandlerAudioClip.GetContent(request);
                audioSource.clip = clip;
                audioSource.Play();
                Debug.Log($"Đang phát bài {index + 1}");
            }
            else
            {
                Debug.LogError($"Lỗi tải nhạc bài {index + 1}: {request.error}");
            }
        }

        isLoading = false;
    }

    // Tự động trích xuất ID từ link share Google Drive và đổi thành link direct download
    private string ConvertToDirectDriveLink(string rawLink)
{
    Match match = Regex.Match(rawLink, @"(?:/d/|id=)([a-zA-Z0-9_-]+)");
    if (match.Success)
    {
        return $"https://drive.google.com/uc?export=download&id={match.Groups[1].Value}";
    }
    return rawLink;
}
}