using RoboconXR.Gestures.Rules;
using RoboconXR.Interfaces;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Hands;
using VContainer;

namespace RoboconXR.Gestures
{
    /// <summary>
    /// Reusable scene component that listens to any registered <see cref="HandGestureId"/>
    /// or custom <see cref="HandGestureRuleSO"/> via injected <see cref="IGestureService"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HandGestureListener : MonoBehaviour
    {
        [Header("Gesture Target")]
        [SerializeField] private Handedness _handedness = Handedness.Right;

        [SerializeField]
        [Tooltip("Built-in gesture ID to monitor when CustomRule is not assigned.")]
        private HandGestureId _gestureId = HandGestureId.OpenPalm;

        [SerializeField]
        [Tooltip("Optional custom ScriptableObject gesture rule (overrides GestureId when assigned).")]
        private HandGestureRuleSO _customRule;

        [Header("Events")]
        [SerializeField] private UnityEvent _onGestureStarted = new UnityEvent();
        [SerializeField] private UnityEvent _onGestureEnded = new UnityEvent();

        private IGestureService _gestureService;
        private bool _registeredRule;
        private bool _wasActive;

        public bool IsGestureActive => _wasActive;

        [Inject]
        public void Construct(IGestureService gestureService)
        {
            _gestureService = gestureService;
            RegisterCustomRuleIfNeeded();
        }

        private void OnEnable()
        {
            RegisterCustomRuleIfNeeded();
        }

        private void OnDisable()
        {
            if (_registeredRule && _gestureService != null && _customRule != null)
            {
                _gestureService.UnregisterRule(_customRule);
                _registeredRule = false;
            }

            if (_wasActive)
            {
                _wasActive = false;
                _onGestureEnded?.Invoke();
            }
        }

        private void Update()
        {
            if (_gestureService == null)
                return;

            bool isActive = _customRule != null
                ? _gestureService.IsGestureActive(_handedness, _customRule)
                : _gestureService.IsGestureActive(_handedness, _gestureId);

            if (isActive == _wasActive)
                return;

            _wasActive = isActive;
            if (isActive)
                _onGestureStarted?.Invoke();
            else
                _onGestureEnded?.Invoke();
        }

        private void RegisterCustomRuleIfNeeded()
        {
            if (!_registeredRule && isActiveAndEnabled && _gestureService != null && _customRule != null)
            {
                _gestureService.RegisterRule(_customRule);
                _registeredRule = true;
            }
        }
    }
}
