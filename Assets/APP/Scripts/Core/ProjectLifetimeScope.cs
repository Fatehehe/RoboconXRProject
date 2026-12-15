using RoboconXR.Core;
using UnityEngine;
using VContainer;
using VContainer.Unity;

/// <summary>
/// Persistent Root VContainer Scope (bootstrapped via VContainerSettings before any scene loads).
/// Holds cross-scene configuration, XR rig lookup helpers, and hardware hand tracking.
/// </summary>
public sealed class ProjectLifetimeScope : LifetimeScope
{
    [Header("Global Configuration")]
    [SerializeField] private GameConfigData _gameConfig;

    protected override void Configure(IContainerBuilder builder)
    {
        GameConfigData config = _gameConfig != null ? _gameConfig : GameConfigData.CreateRuntimeDefault();
        builder.RegisterInstance(config);

        builder.Register<XRRigService>(Lifetime.Singleton).AsSelf();
        builder.RegisterEntryPoint<HandTrackingService>(Lifetime.Singleton).AsSelf();
    }
}
