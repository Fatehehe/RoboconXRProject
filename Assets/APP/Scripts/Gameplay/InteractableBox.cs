using DG.Tweening;
using UnityEngine;
using UnityEngine.XR.Hands;

public sealed class InteractableBox : MonoBehaviour, IHandInteractable
{
    [SerializeField] private float pressScale = 0.9f;
    [SerializeField] private Vector3 pressOffset = new(0f, -0.008f, 0f);
    [SerializeField] private float duration = 0.15f;

    private Vector3 _initialLocalPos;
    private Vector3 _initialLocalScale;
    private int _activeContacts;

    private void Awake()
    {
        _initialLocalPos = transform.localPosition;
        _initialLocalScale = transform.localScale;
    }

    public void OnTipEnter(Handedness handedness, XRHandJointID jointId)
    {
        _activeContacts++;
        if (_activeContacts != 1) return;

        transform.DOKill();
        transform.DOLocalMove(_initialLocalPos + pressOffset, duration).SetEase(Ease.OutQuad);
        transform.DOScale(_initialLocalScale * pressScale, duration).SetEase(Ease.OutBack);
    }

    public void OnTipExit(Handedness handedness, XRHandJointID jointId)
    {
        _activeContacts = Mathf.Max(0, _activeContacts - 1);
        if (_activeContacts != 0) return;

        transform.DOKill();
        transform.DOLocalMove(_initialLocalPos, duration).SetEase(Ease.OutQuad);
        transform.DOScale(_initialLocalScale, duration).SetEase(Ease.OutBack);
    }

    private void OnDestroy()
    {
        transform.DOKill();
    }
}