using UnityEngine;

public partial class KineticPlayerMotor
{
    private State _state = new State { GroundNormal = Vector3.up };
    private State _initial;

    private struct State
    {
        public KineticRush.Physics.PushPullGravity PowerGravity;
        public float CoyoteTimer;
        public float SlideBufferTimer;
        public float SlideReleaseTimer;
        public float SlideCooldownTimer;

        // internal camera height state
        public float StandingCamLocalY;
        public float CrouchedCamLocalY;
        public float SlideCamLocalY;
        public float TargetCamLocalY;

        // State
        public bool IsCrouching;
        public bool IsSliding;
        public float SlideAge;
        public float SlideImpact;
        public float SlideJump;
        public Collider Floor;
        public Vector3 SlideDirection;

        // input state
        public bool SlidePressed;
        public bool SlideHeld;
        public bool SlideReleased;

        // standing / crouched collider data
        public float StandingHeight;
        public Vector3 StandingCenter;
        public float CrouchedHeight;
        public Vector3 CrouchedCenter;

        public Vector2 MoveInput;
        public Vector2 LookInput;
        public bool JumpQueued;

        // Look state
        public float Yaw;
        public float Pitch;

        // Ground state
        public bool IsGrounded;
        public Vector3 GroundNormal;
    }

    public void CaptureInitialState()
    {
        // Copy the restart state together so capture and restore use the same fields.
        _initial = _state;
    }

    public void RestoreInitialState()
    {
        LockCursor();
        _externalMotion = default;
        _state = _initial;
        previousPortalCenter = null;
    }
}
