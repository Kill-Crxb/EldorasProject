using UnityEngine;

// Keeps a held item floating at its socket without turning with it: it follows the socket's position plus an
// offset, and its only rotation is a slow spin about world up. Made for the Celestial Prayer Beads, a ring that
// circles the Developer's left hand. Presentation only, so it runs on Time like the camera.
public class SocketOrbit : MonoBehaviour
{
    [Tooltip("World-space offset from the socket (the hand) to the ring's centre, in metres.")]
    [SerializeField] private Vector3 offset = Vector3.zero;

    [Tooltip("Spin about world up, in degrees per second.")]
    [SerializeField] private float spinSpeed = 12f;

    private float angle;

    private void LateUpdate()
    {
        Transform socket = transform.parent;
        if (socket == null) return;

        angle = Mathf.Repeat(angle + spinSpeed * Time.deltaTime, 360f);
        transform.SetPositionAndRotation(socket.position + offset, Quaternion.Euler(0f, angle, 0f));
    }
}
