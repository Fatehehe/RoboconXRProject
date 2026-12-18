using System;
using System.Collections.Generic;
using RoboconXR.Core;
using RoboconXR.Enums;
using RoboconXR.UI;
using UnityEngine.XR.Hands;
using VContainer.Unity;

namespace RoboconXR.Gameplay
{
    /// <summary>
    /// Configuration binding pairing one hand's <see cref="WristMenuConfigData"/> with its scene <see cref="WristRadialUIView"/>.
    /// </summary>
    public sealed class WristMenuEntry
    {
        public WristMenuConfigData Config { get; }
        public WristRadialUIView View { get; }

        public WristMenuEntry(WristMenuConfigData config, WristRadialUIView view)
        {
            Config = config;
            View = view;
        }
    }

    /// <summary>
    /// Scene EntryPoint owning isolated per-hand <see cref="WristMenuManager"/> instances
    /// so Left and Right wrist radial UIs operate independently without sharing gate state.
    /// </summary>
    public sealed class WristMenuCoordinator : IInitializable, ITickable, IDisposable
    {
        private readonly List<WristMenuManager> _menus = new List<WristMenuManager>(2);
        private readonly Dictionary<Handedness, WristMenuManager> _byHand = new Dictionary<Handedness, WristMenuManager>(2);

        public IReadOnlyList<WristMenuManager> Menus => _menus;

        public WristMenuCoordinator(
            HandGestureService gestureService,
            GameConfigData gameConfig,
            IReadOnlyList<WristMenuEntry> entries)
        {
            if (entries == null)
                return;

            for (int i = 0; i < entries.Count; i++)
            {
                WristMenuEntry entry = entries[i];
                if (entry == null || entry.View == null)
                    continue;

                WristMenuConfigData config = entry.Config != null ? entry.Config : WristMenuConfigData.CreateRuntimeDefault();
                Handedness hand = config.Gesture.Handedness;
                if (_byHand.ContainsKey(hand))
                    continue;

                var isolatedGate = new WristSequenceGate(gameConfig);
                var manager = new WristMenuManager(gestureService, isolatedGate, gameConfig, config, entry.View);
                _menus.Add(manager);
                _byHand[hand] = manager;
            }
        }

        public void Initialize()
        {
            for (int i = 0; i < _menus.Count; i++)
                _menus[i].Initialize();
        }

        public void Tick()
        {
            for (int i = 0; i < _menus.Count; i++)
                _menus[i].Tick();
        }

        public void Dispose()
        {
            for (int i = 0; i < _menus.Count; i++)
                _menus[i].Dispose();

            _menus.Clear();
            _byHand.Clear();
        }

        public bool TryGetMenu(Handedness hand, out WristMenuManager manager)
        {
            return _byHand.TryGetValue(hand, out manager);
        }

        public void SetPreferredInitialOption(Handedness hand, WristMenuOptionId optionId)
        {
            if (_byHand.TryGetValue(hand, out WristMenuManager manager))
                manager.PreferredInitialOptionOverride = optionId;
        }
    }
}
