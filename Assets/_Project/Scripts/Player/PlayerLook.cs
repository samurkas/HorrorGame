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

    /// <summary>Additive Euler offset (degrees) driven by visceral reactions like coughing/vomiting blood.</summary>
    public Vector3 AdditiveRotation { get; set; }

    /// <summary>Sets the vertical look pitch (degrees) directly, e.g. after teleporting or exiting a hiding spot.</summary>
    public void SetPitch(float degrees)
    {
        _pitch = Mathf.Clamp(degrees, _minPitch, _maxPitch);
        if (_cameraRoot != null)
            _cameraRoot.localRotation = Quaternion.Euler(Mathf.Clamp(_pitch + AdditiveRotation.x, -85f, 85f), AdditiveRotation.y, AdditiveRotation.z);
    }

    public void ResetPitch() => SetPitch(0f);

    private void LateUpdate()
    {
        if (_input == null || _cameraRoot == null) return;
        Vector2 look = _input.LookDelta;
        transform.Rotate(Vector3.up, look.x, Space.Self);
        _pitch = Mathf.Clamp(_pitch - look.y, _minPitch, _maxPitch);
        _cameraRoot.localRotation = Quaternion.Euler(
            Mathf.Clamp(_pitch + AdditiveRotation.x, -85f, 85f),
            AdditiveRotation.y,
            AdditiveRotation.z);
    }
}
