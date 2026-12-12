using UnityEngine;

namespace Sightless.Core
{
    /// <summary>
    /// Walking or standing, from where a character is drawn, for its animation (ART-05 playtest fix). A step is a move of
    /// at least <c>minStep</c> from where the last one ended (float noise and sub-pixel drift never add up to one), and
    /// walking lasts <c>holdSeconds</c> after the last step: a character moved on a clock that advances in steps (the
    /// game clock follows the audio buffer, ~10.7 ms) stands still on some frames but is still walking. A jump longer than
    /// <c>maxStep</c> is a teleport (reset, respawn, push), not walking. Feed it times from the clock that moves it.
    /// </summary>
    public sealed class LocomotionTracker
    {
        private readonly double _holdSeconds;
        private readonly float _minStep;
        private readonly float _maxStep;
        private float _anchorX;
        private double _lastStepAt = double.NegativeInfinity;

        /// <summary>Walking for <paramref name="holdSeconds"/> after each step of <paramref name="minStep"/> … <paramref name="maxStep"/> u.</summary>
        public LocomotionTracker(double holdSeconds, float minStep, float maxStep)
        {
            _holdSeconds = holdSeconds;
            _minStep = minStep;
            _maxStep = maxStep;
        }

        /// <summary>True while walking.</summary>
        public bool IsMoving { get; private set; }

        /// <summary>Starts again at <paramref name="x"/>, standing.</summary>
        public void Reset(double now, float x)
        {
            _anchorX = x;
            _lastStepAt = double.NegativeInfinity;
            IsMoving = false;
        }

        /// <summary>One frame at <paramref name="now"/> with the character at <paramref name="x"/>; returns <see cref="IsMoving"/>.</summary>
        public bool Sample(double now, float x)
        {
            float step = Mathf.Abs(x - _anchorX);
            if (step > _maxStep)
            {
                _anchorX = x;
                _lastStepAt = double.NegativeInfinity; // teleported: standing where it landed
            }
            else if (step >= _minStep)
            {
                _anchorX = x;
                _lastStepAt = now;
            }
            IsMoving = now - _lastStepAt <= _holdSeconds;
            return IsMoving;
        }
    }
}
