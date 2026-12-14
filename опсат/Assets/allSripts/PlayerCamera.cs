using UnityEngine;
using UnityEngine.InputSystem;

// Вешается на ОТДЕЛЬНЫЙ пустой объект CameraTarget (не внутри игрока).
// Cinemachine Camera следит за этим объектом.
public class PlayerCamera : MonoBehaviour
{
    [Header("Target")]
    public Transform player;
    public float targetHeight = 1.5f;

    [Header("Mouse")]
    public float sensitivity = 0.1f;
    public float minPitch = -70f;
    public float maxPitch = 75f;

    [Header("Free Look (Alt)")]
    public float freeLookMaxYaw = 150f;
    public float returnSpeed = 15f;

    // Направление, куда смотрит и идёт игрок. На Alt не меняется.
    public float Yaw { get; private set; }
    public bool IsFreeLooking { get; private set; }

    private float pitch;
    private float freeYaw;
    private float freePitch;

    void Start()
    {
        if (player != null)
            Yaw = player.eulerAngles.y;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void LateUpdate()
    {
        if (player == null)
            return;

        Vector2 look = Vector2.zero;

        // Когда курсор свободен (меню), камера не крутится.
        if (Mouse.current != null && Cursor.lockState == CursorLockMode.Locked)
            look = Mouse.current.delta.ReadValue() * sensitivity;

        IsFreeLooking =
            Keyboard.current != null &&
            Keyboard.current.leftAltKey.isPressed;

        if (IsFreeLooking)
        {
            freeYaw = Mathf.Clamp(
                freeYaw + look.x,
                -freeLookMaxYaw,
                freeLookMaxYaw
            );

            freePitch = Mathf.Clamp(
                freePitch - look.y,
                minPitch - pitch,
                maxPitch - pitch
            );
        }
        else
        {
            Yaw = Mathf.Repeat(Yaw + look.x, 360f);
            pitch = Mathf.Clamp(pitch - look.y, minPitch, maxPitch);

            // Плавный возврат после отпускания Alt.
            float t = 1f - Mathf.Exp(-returnSpeed * Time.deltaTime);
            freeYaw = Mathf.Lerp(freeYaw, 0f, t);
            freePitch = Mathf.Lerp(freePitch, 0f, t);
        }

        transform.SetPositionAndRotation(
            player.position + Vector3.up * targetHeight,
            Quaternion.Euler(pitch + freePitch, Yaw + freeYaw, 0f)
        );
    }
}
