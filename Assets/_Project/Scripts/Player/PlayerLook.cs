using UnityEngine;

/// <summary>
/// Mouse / stick look. Yaw rotates the player body, pitch rotates the camera root.
/// The Cinemachine camera is parented under the camera root and simply inherits its rotation.
/// </summary>
public class PlayerLook : MonoBehaviour
{
    [SerializeField] private PlayerInputReader _input;
    [SerializeField] private Transform _cameraRoot;
    [SerializeField] private float _minPitch = -80f;
    [SerializeField] private float _maxPitch = 80f;

    private float _pitch;

    private void LateUpdate()
    {
        Vector2 look = _input.LookDelta;
        transform.Rotate(Vector3.up, look.x, Space.Self);
        _pitch = Mathf.Clamp(_pitch - look.y, _minPitch, _maxPitch);
        _cameraRoot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
    }
}
