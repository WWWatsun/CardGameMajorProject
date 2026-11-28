using System;
using UnityEngine;

namespace Game.Shared
{
    /// <summary>
    /// Computes an FPS-style spring-damped Z-tilt angle from frame-to-frame drag movement.
    /// Tilts proportionally while moving between positions and smoothly springs back toward upright (0 deg) when stopped.
    /// </summary>
    [Serializable]
    public class CardDragSway
    {
        private const float MaxFrameDeltaTime = 0.05f;
        private const float MaxSubstepDeltaTime = 0.01f;
        private const float MaxTrackedVelocity = 3000f;
        private const float MaxSafetyAngle = 60f;

        [SerializeField] private float maxTiltAngle = 22f;
        [SerializeField] private float velocitySensitivity = 0.02f;
        [SerializeField] private float velocitySmoothing = 18f;
        [SerializeField] private float springStiffness = 220f;
        [SerializeField] private float springDamping = 16.5f;

        private Vector2 _previousPosition;
        private bool _hasPosition;
        private float _smoothedVelocityX;

        public float CurrentAngle { get; private set; }
        public float AngularVelocity { get; private set; }

        /// <summary>
        /// Initializes sway state at drag start, preserving the card's starting Z rotation.
        /// </summary>
        public void Begin(Vector2 initialPosition, float initialAngleDegrees)
        {
            CurrentAngle = NormalizeAngle(initialAngleDegrees);
            AngularVelocity = 0f;
            _smoothedVelocityX = 0f;
            _previousPosition = initialPosition;
            _hasPosition = true;
        }

        /// <summary>
        /// Resets angle and velocity without locking in a starting position yet.
        /// </summary>
        public void Reset(float initialAngleDegrees = 0f)
        {
            CurrentAngle = NormalizeAngle(initialAngleDegrees);
            AngularVelocity = 0f;
            _smoothedVelocityX = 0f;
            _hasPosition = false;
        }

        /// <summary>
        /// Updates the tracked position without producing a velocity impulse.
        /// </summary>
        public void SyncPosition(Vector2 position)
        {
            _previousPosition = position;
            _hasPosition = true;
        }

        /// <summary>
        /// Advances the spring simulation for the current frame and returns the new Z angle in degrees.
        /// </summary>
        public float Step(Vector2 currentPosition, float deltaTime)
        {
            if (deltaTime <= 0f)
            {
                return CurrentAngle;
            }

            float clampedDt = Mathf.Min(deltaTime, MaxFrameDeltaTime);

            if (!_hasPosition)
            {
                _previousPosition = currentPosition;
                _hasPosition = true;
            }

            Vector2 delta = currentPosition - _previousPosition;
            _previousPosition = currentPosition;

            float instantVelX = Mathf.Clamp(delta.x / clampedDt, -MaxTrackedVelocity, MaxTrackedVelocity);
            float velLerp = 1f - Mathf.Exp(-velocitySmoothing * clampedDt);
            _smoothedVelocityX = Mathf.Lerp(_smoothedVelocityX, instantVelX, velLerp);

            float targetAngle = Mathf.Clamp(-_smoothedVelocityX * velocitySensitivity, -maxTiltAngle, maxTiltAngle);

            float remaining = clampedDt;
            while (remaining > 0f)
            {
                float stepDt = Mathf.Min(remaining, MaxSubstepDeltaTime);
                float accel = (targetAngle - CurrentAngle) * springStiffness - AngularVelocity * springDamping;
                AngularVelocity += accel * stepDt;
                CurrentAngle += AngularVelocity * stepDt;
                remaining -= stepDt;
            }

            float angleLimit = Mathf.Max(MaxSafetyAngle, maxTiltAngle * 1.5f);
            CurrentAngle = Mathf.Clamp(CurrentAngle, -angleLimit, angleLimit);

            if (Mathf.Abs(targetAngle) < 0.01f && Mathf.Abs(CurrentAngle) < 0.04f && Mathf.Abs(AngularVelocity) < 0.25f)
            {
                CurrentAngle = 0f;
                AngularVelocity = 0f;
            }

            return CurrentAngle;
        }

        private static float NormalizeAngle(float angle)
        {
            return Mathf.Repeat(angle + 180f, 360f) - 180f;
        }
    }
}
