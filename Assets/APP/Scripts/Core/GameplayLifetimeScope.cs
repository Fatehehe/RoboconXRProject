using Unity.XR.CoreUtils;
using UnityEngine;
using VContainer;
using VContainer.Unity;

public class GameplayLifetimeScope : LifetimeScope
{
    [SerializeField] private XROrigin _xrOrigin;

    protected override void Configure(IContainerBuilder builder)
    {
        if (_xrOrigin != null)
        {
            builder.RegisterComponent(_xrOrigin);
        }

        builder.RegisterEntryPoint<HandService>(Lifetime.Singleton).As<IHandService>();
    }
}
