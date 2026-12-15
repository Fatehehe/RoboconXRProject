using RoboconXR.Enums;
using RoboconXR.Events;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Hands;

namespace RoboconXR.Gameplay
{
    /// <summary>
    /// Simple scene component reacting to <see cref="GestureEvents"/> without requiring manual DI setup.
    /// Drop onto any GameObject to trigger gameplay logic from any hand gesture.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HandGestureListener : MonoBehaviour
    {
        [Header("Target Gesture")]
        [SerializeField] private Handedness _handedness = Handedness.Right;
        [SerializeField] private HandGestureType _gestureType = HandGestureType.OpenPalm;

        [Header("Events")]
        [SerializeField] private UnityEvent _onGestureStarted = new UnityEvent();
        [SerializeField] private UnityEvent _onGestureEnded = new UnityEvent();

        private bool _isActive;

        public bool IsGestureActive => _isActive;

        private void OnEnable()
        {
            GestureEvents.OnGestureStarted += HandleGestureStarted;
            GestureEvents.OnGestureEnded += HandleGestureEnded;
        }

        private void OnDisable()
        {
            GestureEvents.OnGestureStarted -= HandleGestureStarted;
            GestureEvents.OnGestureEnded -= HandleGestureEnded;

            if (_isActive)
            {
                _isActive = false;
                _onGestureEnded?.Invoke();
            }
        }

        private void HandleGestureStarted(Handedness handedness, HandGestureType gesture)
        {
            if (handedness != _handedness || gesture != _gestureType || _isActive)
                return;

            _isActive = true;
            _onGestureStarted?.Invoke();
        }

        private void HandleGestureEnded(Handedness handedness, HandGestureType gesture)
        {
            if (handedness != _handedness || gesture != _gestureType || !_isActive)
                return;

            _isActive = false;
            _onGestureEnded?.Invoke();
        }
    }
}
