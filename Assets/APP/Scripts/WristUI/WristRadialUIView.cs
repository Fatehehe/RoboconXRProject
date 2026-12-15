using System;
using System.Collections.Generic;
using DG.Tweening;
using RoboconXR.Gestures;
using RoboconXR.Interfaces;
using TMPro;
using UnityEngine;

namespace RoboconXR.WristUI
{
    /// <summary>
    /// Passive 3D spatial view rendering the wrist-mounted sequence primer ring, charge ring,
    /// and 3-option circular selector. Implements <see cref="IWristMenuView"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WristRadialUIView : MonoBehaviour, IWristMenuView
    {
        private static readonly int s_BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int s_ColorId = Shader.PropertyToID("_Color");

        /// <summary>
        /// Serialized references for a single radial option wedge and its upright 3D label.
        /// </summary>
        [Serializable]
        public struct OptionSlotRefs
        {
            public Transform Root;
            public MeshRenderer WedgeRenderer;
            public TextMeshPro LabelText;
        }

        [Header("Placement")]
        [SerializeField]
        [Tooltip("Offset toward the player's eyes from the wrist center so the dial floats cleanly above the wrist.")]
        private float _towardViewerOffset = 0.075f;

        [SerializeField]
        [Tooltip("Additional world-up offset above the wrist center.")]
        private float _verticalOffset = 0.030f;

        [SerializeField, Min(0f)]
        [Tooltip("Position smoothing speed when following the wrist (0 = instant 1:1 tracking).")]
        private float _followPositionSpeed = 28f;

        [SerializeField, Min(0f)]
        [Tooltip("Orientation smoothing speed toward the user's gaze (0 = instant).")]
        private float _followRotationSpeed = 24f;

        [Header("Charge Ring Refs")]
        [SerializeField]
        private Transform _chargeRoot;

        [SerializeField]
        private MeshRenderer[] _chargeTickRenderers = Array.Empty<MeshRenderer>();

        [SerializeField]
        private TextMeshPro _chargeLabel;

        [Header("Radial Dial Refs")]
        [SerializeField]
        private Transform _dialRoot;

        [SerializeField]
        private Transform _needlePivot;

        [SerializeField]
        private MeshRenderer _needleRenderer;

        [SerializeField]
        private TextMeshPro _hubTitleText;

        [SerializeField]
        private TextMeshPro _hubHintText;

        [SerializeField]
        private OptionSlotRefs[] _optionSlots = Array.Empty<OptionSlotRefs>();

        [Header("Colors & Animation")]
        [SerializeField]
        private Color _primedHintColor = new Color(0.16f, 0.48f, 0.62f, 0.85f);

        [SerializeField]
        private Color _chargeInactiveColor = new Color(0.14f, 0.20f, 0.28f, 0.55f);

        [SerializeField]
        private Color _chargeActiveColor = new Color(0.18f, 0.88f, 1.0f, 1.0f);

        [SerializeField]
        private Color _wedgeIdleColor = new Color(0.11f, 0.16f, 0.24f, 0.92f);

        [SerializeField]
        private Color _confirmFlashColor = new Color(0.28f, 1.0f, 0.62f, 1.0f);

        [SerializeField]
        private Color _labelIdleColor = new Color(0.75f, 0.83f, 0.92f, 1f);

        [SerializeField]
        private Color _labelActiveColor = Color.white;

        [SerializeField, Min(0f)]
        private float _selectedForwardLift = 0.004f;

        [SerializeField, Min(1f)]
        private float _selectedScale = 1.08f;

        [SerializeField, Min(0.05f)]
        private float _transitionDuration = 0.22f;

        private readonly Dictionary<MeshRenderer, Material> _runtimeMaterials = new Dictionary<MeshRenderer, Material>();
        private bool _hasPlacedOnce;
        private int _lastHighlightedIndex = -1;
        private float _smoothedNeedleDeg;

        private void Awake()
        {
            HideImmediate();
        }

        private void OnDestroy()
        {
            KillAllTweens();
            foreach (Material mat in _runtimeMaterials.Values)
            {
                if (mat != null)
                    Destroy(mat);
            }
            _runtimeMaterials.Clear();
        }

        public void UpdatePlacement(in HandFrameData frame, float deltaTime, bool allowSmoothing)
        {
            if (!frame.IsTracked)
                return;

            Vector3 toViewer = frame.HeadWorldPos - frame.WristWorldPos;
            Vector3 toViewerDir = toViewer.sqrMagnitude > 1e-5f ? toViewer.normalized : -frame.HeadForward;
            Vector3 targetPos = frame.WristWorldPos + toViewerDir * _towardViewerOffset + Vector3.up * _verticalOffset;

            Vector3 lookAwayDir = targetPos - frame.HeadWorldPos;
            if (lookAwayDir.sqrMagnitude < 1e-5f)
                lookAwayDir = frame.HeadForward;

            Vector3 upRef = frame.HeadUp.sqrMagnitude > 1e-4f ? frame.HeadUp.normalized : Vector3.up;
            Quaternion targetRot = Quaternion.LookRotation(lookAwayDir.normalized, upRef);

            if (!_hasPlacedOnce || !allowSmoothing)
            {
                transform.SetPositionAndRotation(targetPos, targetRot);
                _hasPlacedOnce = true;
                return;
            }

            float dt = Mathf.Max(0f, deltaTime);
            Vector3 nextPos = _followPositionSpeed <= 0f
                ? targetPos
                : Vector3.Lerp(transform.position, targetPos, 1f - Mathf.Exp(-_followPositionSpeed * dt));

            Quaternion nextRot = _followRotationSpeed <= 0f
                ? targetRot
                : Quaternion.Slerp(transform.rotation, targetRot, 1f - Mathf.Exp(-_followRotationSpeed * dt));

            transform.SetPositionAndRotation(nextPos, nextRot);
        }

        public void HideImmediate()
        {
            KillAllTweens();
            _hasPlacedOnce = false;
            _lastHighlightedIndex = -1;

            if (_chargeRoot != null)
            {
                _chargeRoot.localScale = Vector3.zero;
                _chargeRoot.gameObject.SetActive(false);
            }

            if (_dialRoot != null)
            {
                _dialRoot.localScale = Vector3.zero;
                _dialRoot.gameObject.SetActive(false);
            }
        }

        public void ShowHidden()
        {
            _hasPlacedOnce = false;
            _lastHighlightedIndex = -1;

            if (_chargeRoot != null && _chargeRoot.gameObject.activeSelf)
            {
                _chargeRoot.DOKill();
                _chargeRoot.DOScale(Vector3.zero, 0.14f)
                    .SetEase(Ease.InBack)
                    .OnComplete(() => { if (_chargeRoot != null) _chargeRoot.gameObject.SetActive(false); });
            }

            if (_dialRoot != null && _dialRoot.gameObject.activeSelf)
            {
                _dialRoot.DOKill();
                _dialRoot.DOScale(Vector3.zero, 0.16f)
                    .SetEase(Ease.InBack)
                    .OnComplete(() => { if (_dialRoot != null) _dialRoot.gameObject.SetActive(false); });
            }
        }

        public void ShowPrimedHint()
        {
            if (_dialRoot != null && _dialRoot.gameObject.activeSelf)
            {
                _dialRoot.DOKill();
                _dialRoot.gameObject.SetActive(false);
            }

            if (_chargeRoot != null)
            {
                _chargeRoot.gameObject.SetActive(true);
                _chargeRoot.DOKill();
                _chargeRoot.localScale = Vector3.one * 0.55f;
                _chargeRoot.DOScale(Vector3.one * 0.80f, 0.16f).SetEase(Ease.OutBack);
            }

            for (int i = 0; i < _chargeTickRenderers.Length; i++)
            {
                MeshRenderer tick = _chargeTickRenderers[i];
                if (tick == null)
                    continue;

                ApplyRendererColor(tick, _primedHintColor);
                tick.transform.localScale = Vector3.one * 0.82f;
            }

            if (_chargeLabel != null)
                _chargeLabel.text = "CURL";
        }

        public void ShowArmingProgress(float progress01)
        {
            float clamped = Mathf.Clamp01(progress01);

            if (_dialRoot != null && _dialRoot.gameObject.activeSelf)
            {
                _dialRoot.DOKill();
                _dialRoot.gameObject.SetActive(false);
            }

            if (_chargeRoot != null)
            {
                bool wasInactive = !_chargeRoot.gameObject.activeSelf;
                _chargeRoot.gameObject.SetActive(true);
                if (wasInactive || _chargeRoot.localScale.x < 0.92f)
                {
                    _chargeRoot.DOKill();
                    if (wasInactive)
                        _chargeRoot.localScale = Vector3.one * 0.6f;
                    _chargeRoot.DOScale(Vector3.one, 0.18f).SetEase(Ease.OutBack);
                }
            }

            int totalTicks = _chargeTickRenderers.Length;
            float litCount = clamped * totalTicks;
            for (int i = 0; i < totalTicks; i++)
            {
                MeshRenderer tick = _chargeTickRenderers[i];
                if (tick == null)
                    continue;

                float tickFill = Mathf.Clamp01(litCount - i);
                Color tickColor = Color.Lerp(_chargeInactiveColor, _chargeActiveColor, tickFill);
                ApplyRendererColor(tick, tickColor);
                tick.transform.localScale = Vector3.one * Mathf.Lerp(0.85f, 1.12f, tickFill);
            }

            if (_chargeLabel != null)
                _chargeLabel.text = $"{Mathf.RoundToInt(clamped * 100f)}%";
        }

        public void ShowOpen(IReadOnlyList<WristOptionData> options, int selectedIndex, float needleAngleDeg)
        {
            if (_chargeRoot != null && _chargeRoot.gameObject.activeSelf)
            {
                _chargeRoot.DOKill();
                _chargeRoot.gameObject.SetActive(false);
            }

            if (_dialRoot != null)
            {
                _dialRoot.gameObject.SetActive(true);
                _dialRoot.DOKill();
                _dialRoot.localScale = Vector3.one * 0.45f;
                _dialRoot.DOScale(Vector3.one, _transitionDuration).SetEase(Ease.OutBack);
            }

            _lastHighlightedIndex = -1;
            _smoothedNeedleDeg = needleAngleDeg;
            ApplyOpenVisuals(options, selectedIndex, needleAngleDeg, instant: true);
        }

        public void UpdateOpenSelection(IReadOnlyList<WristOptionData> options, int selectedIndex, float needleAngleDeg, float deltaTime)
        {
            float t = 1f - Mathf.Exp(-24f * Mathf.Max(0f, deltaTime));
            _smoothedNeedleDeg = Mathf.Lerp(_smoothedNeedleDeg, needleAngleDeg, t);
            ApplyOpenVisuals(options, selectedIndex, _smoothedNeedleDeg, instant: false);
        }

        public void PlayConfirmFeedback(IReadOnlyList<WristOptionData> options, int confirmedIndex)
        {
            if (confirmedIndex >= 0 && confirmedIndex < _optionSlots.Length)
            {
                OptionSlotRefs slot = _optionSlots[confirmedIndex];
                if (slot.WedgeRenderer != null)
                    ApplyRendererColor(slot.WedgeRenderer, _confirmFlashColor);

                if (slot.Root != null)
                {
                    slot.Root.DOKill();
                    slot.Root.DOScale(Vector3.one * (_selectedScale * 1.12f), 0.14f)
                        .SetEase(Ease.OutBack)
                        .OnComplete(() =>
                        {
                            if (slot.Root != null)
                                slot.Root.DOScale(Vector3.one * _selectedScale, 0.16f).SetEase(Ease.OutQuad);
                        });
                }
            }

            if (_hubTitleText != null && options != null && confirmedIndex >= 0 && confirmedIndex < options.Count)
                _hubTitleText.text = options[confirmedIndex].Label;

            if (_hubHintText != null)
                _hubHintText.text = "SELECTED";
        }

        private void ApplyOpenVisuals(IReadOnlyList<WristOptionData> options, int selectedIndex, float needleAngleDeg, bool instant)
        {
            if (_needlePivot != null)
                _needlePivot.localRotation = Quaternion.Euler(0f, 0f, -needleAngleDeg);

            bool selectionChanged = selectedIndex != _lastHighlightedIndex;
            _lastHighlightedIndex = selectedIndex;

            int count = Mathf.Min(_optionSlots.Length, options != null ? options.Count : 0);
            for (int i = 0; i < count; i++)
            {
                OptionSlotRefs slot = _optionSlots[i];
                WristOptionData opt = options[i];
                bool isSelected = i == selectedIndex;

                if (slot.LabelText != null)
                {
                    if (slot.LabelText.text != opt.Label)
                        slot.LabelText.text = opt.Label;
                    slot.LabelText.color = isSelected ? _labelActiveColor : _labelIdleColor;
                }

                if (slot.WedgeRenderer != null)
                {
                    Color targetColor = isSelected ? opt.AccentColor : _wedgeIdleColor;
                    ApplyRendererColor(slot.WedgeRenderer, targetColor);
                }

                if (selectionChanged && slot.Root != null)
                {
                    Vector3 targetPos = new Vector3(0f, 0f, isSelected ? -_selectedForwardLift : 0f);
                    Vector3 targetScale = Vector3.one * (isSelected ? _selectedScale : 1f);

                    slot.Root.DOKill();
                    if (instant)
                    {
                        slot.Root.localPosition = targetPos;
                        slot.Root.localScale = targetScale;
                    }
                    else
                    {
                        slot.Root.DOLocalMove(targetPos, 0.16f).SetEase(Ease.OutQuad);
                        slot.Root.DOScale(targetScale, 0.16f).SetEase(isSelected ? Ease.OutBack : Ease.OutQuad);
                    }
                }
            }

            if (selectionChanged)
            {
                if (_needleRenderer != null && options != null && selectedIndex >= 0 && selectedIndex < options.Count)
                    ApplyRendererColor(_needleRenderer, options[selectedIndex].AccentColor);

                if (_hubTitleText != null && options != null && selectedIndex >= 0 && selectedIndex < options.Count)
                    _hubTitleText.text = options[selectedIndex].Label;

                if (_hubHintText != null)
                    _hubHintText.text = "OPEN / PINCH";
            }
        }

        private void ApplyRendererColor(MeshRenderer renderer, Color color)
        {
            if (renderer == null)
                return;

            if (!_runtimeMaterials.TryGetValue(renderer, out Material mat) || mat == null)
            {
                mat = renderer.material;
                _runtimeMaterials[renderer] = mat;
            }

            if (mat.HasProperty(s_BaseColorId))
                mat.SetColor(s_BaseColorId, color);
            if (mat.HasProperty(s_ColorId))
                mat.SetColor(s_ColorId, color);
        }

        private void KillAllTweens()
        {
            if (_chargeRoot != null) _chargeRoot.DOKill();
            if (_dialRoot != null) _dialRoot.DOKill();

            for (int i = 0; i < _optionSlots.Length; i++)
            {
                if (_optionSlots[i].Root != null)
                    _optionSlots[i].Root.DOKill();
            }
        }
    }
}
