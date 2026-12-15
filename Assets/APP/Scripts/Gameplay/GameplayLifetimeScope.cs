using RoboconXR.Gameplay;
using RoboconXR.Interfaces;
using RoboconXR.RobotArm;
using RoboconXR.UI;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.SceneManagement;
using VContainer;
using VContainer.Unity;

/// <summary>
/// Scene VContainer Scope (child of ProjectLifetimeScope).
/// Registers modular hand gesture detectors, scene gameplay services/managers, and injects scene robot-arm consumers.
/// </summary>
[DefaultExecutionOrder(-5000)]
public sealed class GameplayLifetimeScope : LifetimeScope
{
    [Header("Scene References")]
    [SerializeField] private XROrigin _xrOrigin;
    [SerializeField] private FallbackHandJointSource _fallbackHandSource;

    [Header("Wrist UI")]
    [SerializeField] private WristMenuConfigData _wristMenuConfig;
    [SerializeField] private WristRadialUIView _wristMenuView;

    protected override void Configure(IContainerBuilder builder)
    {
        XROrigin origin = _xrOrigin != null ? _xrOrigin : FindFirstObjectByType<XROrigin>();
        if (origin != null)
            builder.RegisterInstance(origin);

        FallbackHandJointSource fallback = _fallbackHandSource != null
            ? _fallbackHandSource
            : FindFirstObjectByType<FallbackHandJointSource>(FindObjectsInactive.Include);
        if (fallback != null)
            builder.RegisterComponent(fallback);

        // Modular reusable hand gesture detectors (add new gestures here as one line each).
        builder.Register<OpenPalmGesture>(Lifetime.Scoped).As<IHandGesture>();
        builder.Register<CurlFistGesture>(Lifetime.Scoped).As<IHandGesture>();
        builder.Register<PinchGesture>(Lifetime.Scoped).As<IHandGesture>();
        builder.Register<OpenPalmForwardGesture>(Lifetime.Scoped).As<IHandGesture>();
        builder.Register<CurlFistForwardGesture>(Lifetime.Scoped).As<IHandGesture>();

        builder.Register<WristSequenceGate>(Lifetime.Scoped).AsSelf();
        builder.RegisterEntryPoint<HandGestureService>(Lifetime.Scoped).AsSelf();

        WristMenuConfigData wristConfig = _wristMenuConfig != null ? _wristMenuConfig : WristMenuConfigData.CreateRuntimeDefault();
        builder.RegisterInstance(wristConfig);

        WristRadialUIView wristView = _wristMenuView != null
            ? _wristMenuView
            : FindFirstObjectByType<WristRadialUIView>(FindObjectsInactive.Include);
        if (wristView != null)
        {
            builder.RegisterComponent(wristView);
            builder.RegisterEntryPoint<WristMenuManager>(Lifetime.Scoped).AsSelf();
        }

        builder.RegisterBuildCallback(InjectSceneConsumers);
    }

    private void InjectSceneConsumers(IObjectResolver resolver)
    {
        Scene targetScene = gameObject.scene;
        InjectAllInScene<XRRobotArmController>(resolver, targetScene);
        InjectAllInScene<PlayerShoulderAnchor>(resolver, targetScene);
        InjectAllInScene<CockpitAnchor>(resolver, targetScene);
    }

    private static void InjectAllInScene<T>(IObjectResolver resolver, Scene targetScene) where T : MonoBehaviour
    {
        T[] components = FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < components.Length; i++)
        {
            T component = components[i];
            if (component != null && component.gameObject.scene == targetScene)
                resolver.Inject(component);
        }
    }
}
