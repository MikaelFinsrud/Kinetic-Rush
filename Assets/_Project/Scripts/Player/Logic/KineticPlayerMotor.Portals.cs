using Unity.Cinemachine;
using UnityEngine;

public partial class KineticPlayerMotor
{
    private Vector3? previousPortalCenter;
    private Vector3 CapsuleOffset => _rb.rotation * Vector3.Scale(_capsule.center, transform.lossyScale);

    private void CheckPortal()
    {
        var center = _rb.position + CapsuleOffset;
        if (previousPortalCenter.HasValue && !_rb.isKinematic)
        {
            var entry = Portal.FirstCrossing(previousPortalCenter.Value, center);
            if (entry) entry.Traverse(this, center);
        }
        previousPortalCenter = _rb.position + CapsuleOffset;
    }

    internal void ExitPortal(Vector3 center, Quaternion rotation)
    {
        var look = rotation * Quaternion.Euler(_state.Pitch, _state.Yaw, 0) * Vector3.forward;
        _state.Yaw = Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg;
        _state.Pitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(look.y, -1, 1)) * Mathf.Rad2Deg, -maxPitch, maxPitch);
        var facing = Quaternion.Euler(0, _state.Yaw, 0);
        var position = center - facing * Vector3.Scale(_capsule.center, transform.lossyScale);
        _rb.rotation = facing;
        _rb.position = position;
        // Cinemachine reads the child transform before the next physics sync.
        transform.SetPositionAndRotation(position, facing);
        _rb.linearVelocity = rotation * _rb.linearVelocity;
        if (cameraRoot)
        {
            cameraRoot.localRotation = Quaternion.Euler(_state.Pitch, 0, 0);
            // Smart Update may already have sampled this frame. Evaluate the exit
            // pose immediately with a cut, leaving normal follow damping unchanged.
            for (int i = 0; i < CinemachineCore.VirtualCameraCount; i++)
            {
                var vcam = CinemachineCore.GetVirtualCamera(i);
                if (vcam.Follow == cameraRoot)
                    vcam.InternalUpdateCameraState(Vector3.up, -1f);
            }
        }
        _state.SlideDirection = rotation * _state.SlideDirection;
        _state.IsGrounded = false;
        _state.Floor = null;
        _state.GroundNormal = Vector3.up;
        _state.CoyoteTimer = 0;
    }
}
