using System;
using System.Collections.Generic;
using RoboconXR.Enums;
using RoboconXR.Events;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Hands;

namespace RoboconXR.UI
{
    /// <summary>
    /// Scene bridge listening to static <see cref="WristMenuEvents"/> for a specific hand
    /// and forwarding them to Inspector-assigned UnityEvents without requiring VContainer injection.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WristOptionEventBridge : MonoBehaviour
    {
        [Serializable]
        public sealed class OptionEventBinding
        {
            public WristMenuOptionId OptionId = WristMenuOptionId.Option1;
            public UnityEvent OnHighlighted = new UnityEvent();
            public UnityEvent OnConfirmed = new UnityEvent();
        }

        [Header("Hand Filter")]
        [SerializeField] private Handedness _handedness = Handedness.Right;

        [Header("Per-Option Inspector Bindings")]
        [SerializeField]
        private List<OptionEventBinding> _optionBindings = new List<OptionEventBinding>
        {
            new OptionEventBinding { OptionId = WristMenuOptionId.Option1 },
            new OptionEventBinding { OptionId = WristMenuOptionId.Option2 },
            new OptionEventBinding { OptionId = WristMenuOptionId.Option3 }
        };

        [Header("Lifecycle Events")]
        [SerializeField] private UnityEvent<WristInteractionState> _onStateChanged = new UnityEvent<WristInteractionState>();
        [SerializeField] private UnityEvent _onMenuOpened = new UnityEvent();
        [SerializeField] private UnityEvent _onMenuDismissed = new UnityEvent();
        [SerializeField] private UnityEvent<WristMenuOptionId> _onAnyOptionHighlighted = new UnityEvent<WristMenuOptionId>();
        [SerializeField] private UnityEvent<WristMenuOptionId> _onAnyOptionConfirmed = new UnityEvent<WristMenuOptionId>();

        public Handedness Handedness => _handedness;

        private void OnEnable()
        {
            WristMenuEvents.OnHandStateChanged += HandleStateChanged;
            WristMenuEvents.OnHandMenuOpened += HandleMenuOpened;
            WristMenuEvents.OnHandMenuDismissed += HandleMenuDismissed;
            WristMenuEvents.OnHandOptionHighlighted += HandleOptionHighlighted;
            WristMenuEvents.OnHandOptionConfirmed += HandleOptionConfirmed;
        }

        private void OnDisable()
        {
            WristMenuEvents.OnHandStateChanged -= HandleStateChanged;
            WristMenuEvents.OnHandMenuOpened -= HandleMenuOpened;
            WristMenuEvents.OnHandMenuDismissed -= HandleMenuDismissed;
            WristMenuEvents.OnHandOptionHighlighted -= HandleOptionHighlighted;
            WristMenuEvents.OnHandOptionConfirmed -= HandleOptionConfirmed;
        }

        private void HandleStateChanged(Handedness handedness, WristInteractionState state)
        {
            if (handedness == _handedness)
                _onStateChanged?.Invoke(state);
        }

        private void HandleMenuOpened(Handedness handedness)
        {
            if (handedness == _handedness)
                _onMenuOpened?.Invoke();
        }

        private void HandleMenuDismissed(Handedness handedness)
        {
            if (handedness == _handedness)
                _onMenuDismissed?.Invoke();
        }

        private void HandleOptionHighlighted(Handedness handedness, WristMenuOptionId optionId)
        {
            if (handedness != _handedness)
                return;

            _onAnyOptionHighlighted?.Invoke(optionId);
            if (TryFindBinding(optionId, out OptionEventBinding binding))
                binding.OnHighlighted?.Invoke();
        }

        private void HandleOptionConfirmed(Handedness handedness, WristOptionData option, WristConfirmTrigger trigger)
        {
            if (handedness != _handedness || option == null)
                return;

            _onAnyOptionConfirmed?.Invoke(option.OptionId);
            if (TryFindBinding(option.OptionId, out OptionEventBinding binding))
                binding.OnConfirmed?.Invoke();
        }

        private bool TryFindBinding(WristMenuOptionId optionId, out OptionEventBinding binding)
        {
            for (int i = 0; i < _optionBindings.Count; i++)
            {
                if (_optionBindings[i].OptionId == optionId)
                {
                    binding = _optionBindings[i];
                    return true;
                }
            }

            binding = null;
            return false;
        }
    }
}
