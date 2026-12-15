using System;
using System.Collections.Generic;
using RoboconXR.Enums;
using RoboconXR.Events;
using UnityEngine;
using UnityEngine.Events;

namespace RoboconXR.UI
{
    /// <summary>
    /// Scene bridge listening to static <see cref="WristMenuEvents"/> and forwarding them
    /// to Inspector-assigned UnityEvents without requiring VContainer injection.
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

        private void OnEnable()
        {
            WristMenuEvents.OnStateChanged += HandleStateChanged;
            WristMenuEvents.OnMenuOpened += HandleMenuOpened;
            WristMenuEvents.OnMenuDismissed += HandleMenuDismissed;
            WristMenuEvents.OnOptionHighlighted += HandleOptionHighlighted;
            WristMenuEvents.OnOptionConfirmed += HandleOptionConfirmed;
        }

        private void OnDisable()
        {
            WristMenuEvents.OnStateChanged -= HandleStateChanged;
            WristMenuEvents.OnMenuOpened -= HandleMenuOpened;
            WristMenuEvents.OnMenuDismissed -= HandleMenuDismissed;
            WristMenuEvents.OnOptionHighlighted -= HandleOptionHighlighted;
            WristMenuEvents.OnOptionConfirmed -= HandleOptionConfirmed;
        }

        private void HandleStateChanged(WristInteractionState state) => _onStateChanged?.Invoke(state);
        private void HandleMenuOpened() => _onMenuOpened?.Invoke();
        private void HandleMenuDismissed() => _onMenuDismissed?.Invoke();

        private void HandleOptionHighlighted(WristMenuOptionId optionId)
        {
            _onAnyOptionHighlighted?.Invoke(optionId);
            if (TryFindBinding(optionId, out OptionEventBinding binding))
                binding.OnHighlighted?.Invoke();
        }

        private void HandleOptionConfirmed(WristMenuOptionId optionId, WristConfirmTrigger trigger)
        {
            _onAnyOptionConfirmed?.Invoke(optionId);
            if (TryFindBinding(optionId, out OptionEventBinding binding))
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
