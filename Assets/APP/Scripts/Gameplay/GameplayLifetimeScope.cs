using System.Collections.Generic;
using RoboconXR.Gameplay;
using RoboconXR.Interfaces;
using RoboconXR.RobotArm;
using RoboconXR.UI;
using Unity.PolySpatial;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Hands;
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
    [SerializeField] private CockpitAnchor _cockpitAnchor;

    [Header("Wrist UI - Right Hand")]
    [SerializeField] private WristMenuConfigData _wristMenuConfig;
    [SerializeField] private WristRadialUIView _wristMenuView;

    [Header("Wrist UI - Left Hand")]
    [SerializeField] private WristMenuConfigData _leftWristMenuConfig;
    [SerializeField] private WristRadialUIView _leftWristMenuView;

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

        CockpitAnchor cockpit = _cockpitAnchor != null
            ? _cockpitAnchor
            : FindFirstObjectByType<CockpitAnchor>(FindObjectsInactive.Include);
        if (cockpit != null)
            builder.RegisterComponent(cockpit);

        VolumeCamera volumeCamera = FindFirstObjectByType<VolumeCamera>(FindObjectsInactive.Include);
        if (volumeCamera != null)
            builder.RegisterComponent(volumeCamera);

        // Modular reusable hand gesture detectors (add new gestures here as one line each).
        builder.Register<OpenPalmGesture>(Lifetime.Scoped).As<IHandGesture>();
        builder.Register<CurlFistGesture>(Lifetime.Scoped).As<IHandGesture>();
        builder.Register<PinchGesture>(Lifetime.Scoped).As<IHandGesture>();
        builder.Register<OpenPalmForwardGesture>(Lifetime.Scoped).As<IHandGesture>();
        builder.Register<CurlFistForwardGesture>(Lifetime.Scoped).As<IHandGesture>();

        builder.RegisterEntryPoint<HandGestureService>(Lifetime.Scoped).AsSelf();

        List<WristMenuEntry> wristEntries = BuildWristMenuEntries();
        builder.RegisterInstance<IReadOnlyList<WristMenuEntry>>(wristEntries);
        builder.RegisterEntryPoint<WristMenuCoordinator>(Lifetime.Scoped).AsSelf();
        builder.RegisterEntryPoint<RobotLocomotionService>(Lifetime.Scoped).AsSelf();

        builder.RegisterBuildCallback(InjectSceneConsumers);
    }

    private List<WristMenuEntry> BuildWristMenuEntries()
    {
        var entries = new List<WristMenuEntry>(2);

        WristRadialUIView rightView = _wristMenuView != null ? _wristMenuView : FindMenuViewByHand(Handedness.Right);
        if (rightView != null)
        {
            WristMenuConfigData rightConfig = _wristMenuConfig != null
                ? _wristMenuConfig
                : WristMenuConfigData.CreateRuntimeDefault();
            entries.Add(new WristMenuEntry(rightConfig, rightView));
        }

        WristRadialUIView leftView = _leftWristMenuView != null ? _leftWristMenuView : FindMenuViewByHand(Handedness.Left);
        if (leftView != null && leftView != rightView && _leftWristMenuConfig != null)
            entries.Add(new WristMenuEntry(_leftWristMenuConfig, leftView));

        return entries;
    }

    private WristRadialUIView FindMenuViewByHand(Handedness handedness)
    {
        WristRadialUIView[] views = FindObjectsByType<WristRadialUIView>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < views.Length; i++)
        {
            WristRadialUIView view = views[i];
            if (view == null || view.gameObject.scene != gameObject.scene)
                continue;

            WristOptionEventBridge bridge = view.GetComponent<WristOptionEventBridge>();
            if (bridge != null && bridge.Handedness == handedness)
                return view;
        }

        return null;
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
