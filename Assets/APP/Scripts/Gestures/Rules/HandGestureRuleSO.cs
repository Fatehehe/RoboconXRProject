using RoboconXR.Gestures;
using RoboconXR.Interfaces;
using UnityEngine;

namespace RoboconXR.Gestures.Rules
{
    /// <summary>
    /// Base ScriptableObject for reusable, composable hand gesture conditions.
    /// Subclass to add new custom gestures without modifying managers or services.
    /// </summary>
    public abstract class HandGestureRuleSO : ScriptableObject, IHandGesture
    {
        [Header("Identity")]
        [SerializeField] private HandGestureId _gestureId = HandGestureId.Custom;
        [SerializeField] private string _gestureName = "Gesture";

        public HandGestureId GestureId => _gestureId;
        public string GestureName => string.IsNullOrWhiteSpace(_gestureName) ? name : _gestureName;

        public abstract bool Evaluate(in HandFrameData frame);
    }
}
