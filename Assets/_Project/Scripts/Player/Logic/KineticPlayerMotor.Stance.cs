using UnityEngine;

public partial class KineticPlayerMotor
{
    private void TryStandUp()
    {
        // Check if there is room to stand
        float radius = _capsule.radius;
        float height = _state.StandingHeight;

        Vector3 center = transform.TransformPoint(_state.StandingCenter);
        Vector3 up = transform.up;

        float halfHeight = height * 0.5f;
        Vector3 top = center + up * (halfHeight - radius);
        Vector3 bottom = center - up * (halfHeight - radius);

        bool blocked = Physics.CheckCapsule(
            top,
            bottom,
            radius * 0.95f,
            groundLayers,
            QueryTriggerInteraction.Ignore
        );

        if (!blocked)
        {
            _state.IsCrouching = false;
            _capsule.height = _state.StandingHeight;
            _capsule.center = _state.StandingCenter;

            SetCrouchedCamera(false, false);
        }
        else
        {
            _state.IsCrouching = true; // stay crouched
            _capsule.height = _state.CrouchedHeight;
            _capsule.center = _state.CrouchedCenter;

            SetCrouchedCamera(true, false);
        }
    }

    private bool IsInfiniteDownhillSlide(Vector3 velocity)
    {
        if (!_state.IsGrounded || !_state.IsSliding) return false;

        // slope angle in degrees
        float upDot = Mathf.Clamp(Vector3.Dot(_state.GroundNormal, Vector3.up), -1f, 1f);
        float slopeAngle = Mathf.Acos(upDot) * Mathf.Rad2Deg;
        if (slopeAngle < infiniteDownhillMinAngle) return false;

        // downhill direction along the surface (gravity projected onto the surface)
        Vector3 downhill = Vector3.ProjectOnPlane(Vector3.down, _state.GroundNormal);
        float downhillMag = downhill.magnitude;
        if (downhillMag < 0.0001f) return false;
        downhill /= downhillMag;

        // are we actually moving downhill along the surface?
        Vector3 alongSurfaceVel = Vector3.ProjectOnPlane(velocity, _state.GroundNormal);
        float speed = alongSurfaceVel.magnitude;
        if (speed < 0.1f) return false;

        Vector3 dir = alongSurfaceVel / speed;
        return Vector3.Dot(dir, downhill) > downhillAlignmentDot;
    }

    private float SlideSpeedAfterFriction(float speed)
    {
        return Mathf.Max(speed - slideFriction * Time.fixedDeltaTime, 0f);
    }

    private void SlideMove(ref Vector3 velocity)
    {
        // Only affect horizontal
        Vector3 tangent = Vector3.ProjectOnPlane(velocity, _state.GroundNormal);
        float speed = tangent.magnitude;
        Vector3 g = Physics.gravity * gravityMultiplier;
        Vector3 gParallel = Vector3.ProjectOnPlane(g, _state.GroundNormal); // lies along the surface

        if (speed > 0.0001f)
        {
            // Keep sliding mostly along stored slide direction
            Vector3 dir = _state.SlideDirection.sqrMagnitude > 0.0001f
                ? _state.SlideDirection
                : tangent.normalized;

            dir = Vector3.ProjectOnPlane(dir, _state.GroundNormal);
            if (dir.sqrMagnitude < 0.000001f) dir = tangent / speed;
            dir.Normalize();

            tangent = dir * SlideSpeedAfterFriction(speed);
        }

        // Combine surface motion + a bit of into-ground “stick”
        velocity = tangent + _state.GroundNormal;

        // Add downhill acceleration (adds speed downhill naturally)
        velocity += gParallel * downhillSlideGravityMultiplier * Time.fixedDeltaTime;
    }

    private void HandleSlideCrouch(ref Vector3 velocity)
    {
        if (_state.SlideBufferTimer > 0f)
        {
            _state.SlideBufferTimer -= Time.fixedDeltaTime;
            if (_state.SlideBufferTimer < 0f)
                _state.SlideBufferTimer = 0f;
        }

        bool hasBufferedSlide = _state.SlideBufferTimer > 0f;
        bool slideOnCooldown = _state.SlideCooldownTimer > 0f;

        // Start slide / crouch on key press
        if (_state.SlidePressed)
        {
            if (_state.IsGrounded)
            {
                Vector3 horizontal = Vector3.ProjectOnPlane(velocity, Vector3.up);
                float speed = horizontal.magnitude;

                if (!slideOnCooldown && speed >= minSlideSpeed)
                {
                    StartSlide(ref velocity, horizontal, speed);
                    _state.SlideBufferTimer = 0f; // consume buffer
                }
                else
                {
                    StartCrouch(false);
                    _state.SlideBufferTimer = 0f;
                }
            }
        }
        else if (hasBufferedSlide && _state.IsGrounded && !_state.IsSliding && !slideOnCooldown)
        {
            Vector3 horizontal = Vector3.ProjectOnPlane(velocity, Vector3.up);
            float speed = horizontal.magnitude;

            if (speed >= minSlideSpeed)
            {
                StartSlide(ref velocity, horizontal, speed);
                _state.SlideBufferTimer = 0f; // consume buffer
            }
        }

        // Try to stand when releasing key (if not sliding)
        if (_state.SlideReleased && !_state.IsSliding)
        {
            TryStandUp();
            _state.SlideBufferTimer = 0f;
        }
    }

    private void StartCrouch(bool slide)
    {
        if (_state.IsCrouching) return;

        _state.IsCrouching = true;
        _capsule.height = _state.CrouchedHeight;
        _capsule.center = _state.CrouchedCenter;

        SetCrouchedCamera(!slide, slide);
    }

    private void StartSlide(ref Vector3 velocity, Vector3 horizontalVelocity, float speed)
    {
        if (_state.IsSliding) return;

        _state.IsSliding = true;
        _state.SlideAge = 0f;
        _state.SlideJump = 0f;
        _state.SlideImpact = Mathf.InverseLerp(4f, 18f, -velocity.y);
        _state.SlideReleaseTimer = 0f;
        _state.SlideTimer = maxSlideTime;

        //Adjust capsule height
        if (!_state.IsCrouching)
        {
            StartCrouch(true);
        }
        else
        {
            SetCrouchedCamera(false, true);
        }

        // Slide direction from current movement, fallback to input
        if (horizontalVelocity.sqrMagnitude > 0.0001f)
        {
            _state.SlideDirection = horizontalVelocity.normalized;
        }
        else
        {
            Vector3 wishDir = GetWishDirectionOnPlane(_state.GroundNormal);
            _state.SlideDirection = wishDir.sqrMagnitude > 0.0001f
                ? wishDir
                : transform.forward;
        }

        // Decide target speed
        float targetSpeed = speed;

        // Only give a boost if we are below the threshold
        if (speed < slideBoostSpeedThreshold)
        {
            targetSpeed = Mathf.Max(speed + slideBoost, minSlideSpeed);
            targetSpeed = Mathf.Min(targetSpeed, slideBoostSpeedThreshold);
        }
        // else: already fast enough, keep current speed (no extra boost)

        Vector3 newHorizontal = _state.SlideDirection * targetSpeed;
        velocity = new Vector3(newHorizontal.x, velocity.y, newHorizontal.z);
    }

    private void StopSlide()
    {
        _state.IsSliding = false;
        _state.SlideCooldownTimer = slideCooldownTime;
        _state.SlideTimer = 0f;

        TryStandUp();
    }
}
