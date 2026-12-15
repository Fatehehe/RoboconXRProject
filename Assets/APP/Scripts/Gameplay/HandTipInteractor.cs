using UnityEngine;
using UnityEngine.XR.Hands;
using VContainer;

[RequireComponent(typeof(SphereCollider), typeof(Rigidbody))]
public sealed class HandTipInteractor : MonoBehaviour
{
    [SerializeField] private Handedness handedness = Handedness.Right;
    [SerializeField] private XRHandJointID targetJoint = XRHandJointID.IndexTip;
    [SerializeField] private float tipRadius = 0.012f;

    private IHandService _handService;
    private SphereCollider _collider;

    [Inject]
    public void Construct(IHandService handService)
    {
        _handService = handService;
    }

    private void Awake()
    {
        _collider = GetComponent<SphereCollider>();
        _collider.isTrigger = true;
        _collider.radius = tipRadius;

        var rb = GetComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;
    }

    private void Update()
    {
        if (_handService == null) return;

        bool isTracked = _handService.TryGetJointPose(handedness, targetJoint, out Pose pose);
        _collider.enabled = isTracked;

        if (isTracked)
        {
            transform.SetLocalPositionAndRotation(pose.position, pose.rotation);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.TryGetComponent<IHandInteractable>(out var interactable))
        {
            interactable.OnTipEnter(handedness, targetJoint);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.TryGetComponent<IHandInteractable>(out var interactable))
        {
            interactable.OnTipExit(handedness, targetJoint);
        }
    }
}