using RoboconXR.Interfaces;
using UnityEngine;

public sealed class HandTipInteractor : MonoBehaviour
{
    private void OnTriggerEnter(Collider other)
    {
        if (other.TryGetComponent<IHandInteractable>(out var interactable))
        {
            interactable.OnTipEnter();
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.TryGetComponent<IHandInteractable>(out var interactable))
        {
            interactable.OnTipExit();
        }
    }
}