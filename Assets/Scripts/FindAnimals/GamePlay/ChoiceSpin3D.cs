using UnityEngine;

public class ChoiceSpin3D : MonoBehaviour
{
    [SerializeField] private Vector3 rotationSpeed = new Vector3(0f, 65f, 0f); // Độ / giây
    [SerializeField] private bool useUnscaledTime = false;

    private void Update()
    {
        float dt = useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
        transform.Rotate(rotationSpeed * dt, Space.Self);
    }
}