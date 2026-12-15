using System;
using System.Collections.Generic;
using RoboconXR.Interfaces;
using UnityEngine;
using UnityEngine.Events;
using VContainer;

namespace RoboconXR.WristUI
{
    /// <summary>
    /// Optional Inspector bridge subscribing to <see cref="IWristMenuService"/> via VContainer
    /// and forwarding selection/confirmation events to designer-assigned UnityEvents.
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

        private IWristMenuService _menuService;
        private bool _subscribed;

        [Inject]
        public void Construct(IWristMenuService menuService)
        {
            Unsubscribe();
            _menuService = menuService;
            if (isActiveAndEnabled)
                Subscribe();
        }

        private void OnEnable()
        {
            Subscribe();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void OnDestroy()
        {
            Unsubscribe();
        }

        private void Subscribe()
        {
            if (_subscribed || _menuService == null)
                return;

            _menuService.StateChanged += HandleStateChanged;
            _menuService.MenuOpened += HandleMenuOpened;
            _menuService.MenuDismissed += HandleMenuDismissed;
            _menuService.OptionHighlighted += HandleOptionHighlighted;
            _menuService.OptionConfirmed += HandleOptionConfirmed;
            _subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!_subscribed || _menuService == null)
                return;

            _menuService.StateChanged -= HandleStateChanged;
            _menuService.MenuOpened -= HandleMenuOpened;
            _menuService.MenuDismissed -= HandleMenuDismissed;
            _menuService.OptionHighlighted -= HandleOptionHighlighted;
            _menuService.OptionConfirmed -= HandleOptionConfirmed;
            _subscribed = false;
        }

        private void HandleStateChanged(WristStateChangedEvent evt) => _onStateChanged?.Invoke(evt.CurrentState);
        private void HandleMenuOpened() => _onMenuOpened?.Invoke();
        private void HandleMenuDismissed() => _onMenuDismissed?.Invoke();

        private void HandleOptionHighlighted(WristOptionHighlightedEvent evt)
        {
            _onAnyOptionHighlighted?.Invoke(evt.OptionId);
            if (TryFindBinding(evt.OptionId, out OptionEventBinding binding))
                binding.OnHighlighted?.Invoke();
        }

        private void HandleOptionConfirmed(WristOptionConfirmedEvent evt)
        {
            _onAnyOptionConfirmed?.Invoke(evt.OptionId);
            if (TryFindBinding(evt.OptionId, out OptionEventBinding binding))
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
