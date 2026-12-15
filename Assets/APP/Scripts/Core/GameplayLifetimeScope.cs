using System.Collections.Generic;
using RoboconXR.Gestures;
using RoboconXR.Gestures.Rules;
using RoboconXR.Interfaces;
using RoboconXR.RobotArm;
using RoboconXR.Services;
using RoboconXR.WristUI;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.SceneManagement;
using VContainer;
using VContainer.Unity;

/// <summary>
/// Scene VContainer composition root registering core XR, hand-tracking, composable gesture,
/// and wrist radial UI services, and injecting all scene MonoBehaviour consumers.
/// </summary>
[DefaultExecutionOrder(-5000)]
public sealed class GameplayLifetimeScope : LifetimeScope
{
    [Header("XR & Hand Services")]
    [SerializeField] private XROrigin _xrOrigin;
    [SerializeField] private FallbackHandJointSource _fallbackHandSource;

    [Header("Reusable Gesture Registry")]
    [SerializeField]
    [Tooltip("Atomic and composite gesture rule assets evaluated every frame by GestureService.")]
    private List<HandGestureRuleSO> _registeredGestures = new List<HandGestureRuleSO>();

    [Header("Wrist Radial UI")]
    [SerializeField] private WristMenuConfigSO _wristMenuConfig;
    [SerializeField] private WristRadialUIView _wristMenuView;

    protected override void Configure(IContainerBuilder builder)
    {
        XROrigin origin = _xrOrigin != null ? _xrOrigin : FindFirstObjectByType<XROrigin>();
        if (origin != null)
            builder.RegisterInstance(origin);

        builder.Register<XRRigService>(Lifetime.Singleton).As<IXRRigService>();
        builder.RegisterEntryPoint<HandService>(Lifetime.Singleton).As<IHandService>();

        FallbackHandJointSource fallbackSource = _fallbackHandSource != null
            ? _fallbackHandSource
            : FindFirstObjectByType<FallbackHandJointSource>(FindObjectsInactive.Include);
        if (fallbackSource != null)
            builder.RegisterComponent(fallbackSource).As<IHandFallbackProvider>();

        builder.RegisterInstance<IEnumerable<HandGestureRuleSO>>(_registeredGestures);
        builder.RegisterEntryPoint<GestureService>(Lifetime.Singleton)
            .AsSelf()
            .As<IGestureService>();

        WristMenuConfigSO config = _wristMenuConfig != null ? _wristMenuConfig : WristMenuConfigSO.CreateRuntimeDefault();
        builder.RegisterInstance(config);

        builder.Register<WristGestureService>(Lifetime.Singleton).As<IWristGestureService>();

        WristRadialUIView wristView = _wristMenuView != null
            ? _wristMenuView
            : FindFirstObjectByType<WristRadialUIView>(FindObjectsInactive.Include);
        if (wristView != null)
        {
            builder.RegisterComponent(wristView).As<IWristMenuView>();
            builder.RegisterEntryPoint<WristRadialMenuManager>(Lifetime.Singleton).As<IWristMenuService>();
        }

        builder.RegisterBuildCallback(InjectSceneConsumers);
    }

    private void InjectSceneConsumers(IObjectResolver resolver)
    {
        Scene targetScene = gameObject.scene;
        InjectAllInScene<HandTipInteractor>(resolver, targetScene);
        InjectAllInScene<XRRobotArmController>(resolver, targetScene);
        InjectAllInScene<PlayerShoulderAnchor>(resolver, targetScene);
        InjectAllInScene<CockpitAnchor>(resolver, targetScene);
        InjectAllInScene<WristOptionEventBridge>(resolver, targetScene);
        InjectAllInScene<HandGestureListener>(resolver, targetScene);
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
