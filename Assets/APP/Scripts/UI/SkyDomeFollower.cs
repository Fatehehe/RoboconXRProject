using Unity.XR.CoreUtils;
using UnityEngine;

namespace RoboconXR.UI
{
    /// <summary>
    /// Keeps the VR SkyDome centered horizontally on the XR camera / origin so the
    /// pilot never walks closer to the sky sphere horizon while moving the robot.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(30500)]
    public sealed class SkyDomeFollower : MonoBehaviour
    {
        [SerializeField] private Transform _target;
        [SerializeField] private float _verticalOffset = 0f;

        private void Awake()
        {
            ResolveTargetIfMissing();
        }

        private void OnEnable()
        {
            ResolveTargetIfMissing();
            Application.onBeforeRender += HandleBeforeRender;
            SyncPosition();
        }

        private void OnDisable()
        {
            Application.onBeforeRender -= HandleBeforeRender;
        }

        private void LateUpdate()
        {
            SyncPosition();
        }

        [BeforeRenderOrder(600)]
        private void HandleBeforeRender()
        {
            if (isActiveAndEnabled)
                SyncPosition();
        }

        private void SyncPosition()
        {
            if (_target == null)
                ResolveTargetIfMissing();

            if (_target == null)
                return;

            Vector3 p = _target.position;
            transform.position = new Vector3(p.x, _verticalOffset, p.z);
        }

        private void ResolveTargetIfMissing()
        {
            if (_target != null)
                return;

            XROrigin origin = FindFirstObjectByType<XROrigin>();
            if (origin != null)
                _target = origin.transform;
            else if (Camera.main != null)
                _target = Camera.main.transform;
        }
    }
}
