using System;
using System.Collections;
using UnityEngine;

public class SingleSheepLoopCounter : MonoBehaviour
{
    [Header("Di chuyển & Nhảy qua rào")]
    [SerializeField] private float walkSpeed = 2.6f;
    [SerializeField] private float jumpDistance = 2.5f;
    [SerializeField] private float jumpHeight = 1.4f;
    [SerializeField] private float jumpDuration = 0.65f;
    [SerializeField] private string fenceTag = "Fence";
    [SerializeField] private float detectDistance = 1.5f;
    [SerializeField] private float initialStartDelay = 2f;

    [Header("Tường vô hình & Điểm quay lại")]
    [SerializeField] private string wallTag = "Wall";
    [SerializeField] private Vector3 resetPosition = new Vector3(-6f, 0f, 0f);
    [SerializeField] private bool resetRotationOnWall = false;
    [SerializeField] private Vector3 resetEulerAngles;

    public event Action OnJumpedOneFence;

    private bool isJumping;
    private bool countedThisFencePass;
    private float jumpCooldown;
    private bool canMove = true;
    private bool waitingForInitialStart = true;
    private bool externallyAllowedToMove = true;
    private Coroutine jumpCoroutine;

    private void Start()
    {
        canMove = false;
        StartCoroutine(WaitForInitialStartRoutine());
    }

    private IEnumerator WaitForInitialStartRoutine()
    {
        yield return new WaitForSeconds(initialStartDelay);
        waitingForInitialStart = false;
        canMove = externallyAllowedToMove;
    }

    public void SetCanMove(bool active)
    {
        externallyAllowedToMove = active;
        canMove = active && !waitingForInitialStart;
        if (!active)
        {
            StopJumpCoroutine();
            isJumping = false;
        }
    }

    public void ResetForNewRound(bool teleportToStart = true)
    {
        StopJumpCoroutine();
        isJumping = false;
        countedThisFencePass = false;
        jumpCooldown = 0f;
        canMove = externallyAllowedToMove && !waitingForInitialStart;

        if (teleportToStart)
        {
            transform.position = resetPosition;
            if (resetRotationOnWall)
            {
                transform.eulerAngles = resetEulerAngles;
            }
        }
    }

    private void Update()
    {
        if (!canMove) return;

        if (jumpCooldown > 0f)
        {
            jumpCooldown -= Time.deltaTime;
        }

        if (isJumping) return;

        transform.position += transform.forward * (walkSpeed * Time.deltaTime);

        if (!countedThisFencePass && jumpCooldown <= 0f &&
            Physics.Raycast(transform.position + Vector3.up * 0.4f, transform.forward, out RaycastHit hit, detectDistance))
        {
            if (hit.collider.CompareTag(fenceTag))
            {
                jumpCoroutine = StartCoroutine(JumpOverFenceRoutine(transform.position, transform.position + transform.forward * jumpDistance));
            }
        }
    }

    private IEnumerator JumpOverFenceRoutine(Vector3 start, Vector3 end)
    {
        isJumping = true;
        countedThisFencePass = true;
        float elapsed = 0f;

        while (elapsed < jumpDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / jumpDuration);

            Vector3 flatPos = Vector3.Lerp(start, end, t);
            float arc = 4f * jumpHeight * t * (1f - t);
            transform.position = new Vector3(flatPos.x, flatPos.y + arc, flatPos.z);
            yield return null;
        }

        transform.position = end;
        isJumping = false;
        jumpCooldown = 0.5f;
        jumpCoroutine = null;

        OnJumpedOneFence?.Invoke();
    }

    private void StopJumpCoroutine()
    {
        if (jumpCoroutine != null)
        {
            StopCoroutine(jumpCoroutine);
            jumpCoroutine = null;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag(wallTag))
        {
            StopJumpCoroutine();
            isJumping = false;
            countedThisFencePass = false; // Cho phép nhảy và đếm lại ở vòng chạy tiếp theo
            jumpCooldown = 0.2f;

            transform.position = resetPosition;
            if (resetRotationOnWall)
            {
                transform.eulerAngles = resetEulerAngles;
            }
        }
    }
}