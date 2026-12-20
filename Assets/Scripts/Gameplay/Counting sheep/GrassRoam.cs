using System.Collections;
using UnityEngine;

public class SheepRoamOnGrass : MonoBehaviour
{
    [Header("Vùng di chuyển trên cỏ")]
    [Tooltip("Tâm vùng cỏ. Nếu để trống sẽ lấy vị trí ban đầu của cừu.")]
    [SerializeField] private Transform grassCenter;
    [SerializeField] private float roamRadius = 4.0f;

    [Header("Tốc độ & Thời gian nghỉ")]
    [SerializeField] private float walkSpeed = 1.6f;
    [SerializeField] private float turnSpeed = 6.0f;
    [SerializeField] private float minIdleTime = 0.8f;
    [SerializeField] private float maxIdleTime = 2.5f;
    [SerializeField] private float arriveThreshold = 0.25f;

    [Header("Bám theo mặt đất (tuỳ chọn)")]
    [SerializeField] private bool snapToGround = true;
    [SerializeField] private LayerMask groundLayer = ~0;
    [SerializeField] private float raycastHeight = 3.0f;

    private Vector3 centerPos;
    private Vector3 targetPos;
    private bool isWaiting;

    private void Awake()
    {
        centerPos = grassCenter != null ? grassCenter.position : transform.position;
        PickNextTarget();
    }

    private void Update()
    {
        if (isWaiting) return;

        Vector3 currentPos = transform.position;
        Vector3 flatTarget = new Vector3(targetPos.x, currentPos.y, targetPos.z);
        Vector3 direction = flatTarget - currentPos;
        float distance = direction.magnitude;

        if (distance <= arriveThreshold)
        {
            StartCoroutine(IdleThenPickNext());
            return;
        }

        Vector3 moveDir = direction.normalized;

        // Xoay mặt cừu mượt về hướng đang đi
        if (moveDir.sqrMagnitude > 0.0001f)
        {
            Quaternion targetRot = Quaternion.LookRotation(moveDir);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, turnSpeed * Time.deltaTime);
        }

        // Di chuyển tới điểm mục tiêu
        Vector3 nextPos = currentPos + moveDir * (walkSpeed * Time.deltaTime);

        if (snapToGround)
        {
            nextPos.y = GetGroundY(nextPos, currentPos.y);
        }

        transform.position = nextPos;
    }

    private IEnumerator IdleThenPickNext()
    {
        isWaiting = true;
        float waitTime = Random.Range(minIdleTime, maxIdleTime);
        yield return new WaitForSeconds(waitTime);

        PickNextTarget();
        isWaiting = false;
    }

    private void PickNextTarget()
    {
        Vector3 baseCenter = grassCenter != null ? grassCenter.position : centerPos;
        Vector2 randomCircle = Random.insideUnitCircle * roamRadius;

        targetPos = new Vector3(
            baseCenter.x + randomCircle.x,
            baseCenter.y,
            baseCenter.z + randomCircle.y
        );

        if (snapToGround)
        {
            targetPos.y = GetGroundY(targetPos, baseCenter.y);
        }
    }

    private float GetGroundY(Vector3 pos, float fallbackY)
    {
        Vector3 rayStart = new Vector3(pos.x, pos.y + raycastHeight, pos.z);
        if (Physics.Raycast(rayStart, Vector3.down, out RaycastHit hit, raycastHeight * 2f, groundLayer))
        {
            return hit.point.y;
        }
        return fallbackY;
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 baseCenter = grassCenter != null
            ? grassCenter.position
            : (Application.isPlaying ? centerPos : transform.position);

        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(baseCenter, roamRadius);

        if (Application.isPlaying)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawSphere(targetPos, 0.15f);
        }
    }
}