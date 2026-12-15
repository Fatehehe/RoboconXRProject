using System.Collections.Generic;
using UnityEngine;

namespace RoboconXR.Gestures.Rules
{
    /// <summary>
    /// Combines multiple atomic <see cref="HandGestureRuleSO"/> rules using All (AND) or Any (OR) semantics.
    /// </summary>
    [CreateAssetMenu(fileName = "CompositeGestureRule", menuName = "RoboconXR/Gestures/Composite")]
    public sealed class CompositeGestureRuleSO : HandGestureRuleSO
    {
        [Header("Composition")]
        [SerializeField] private GestureMatchMode _matchMode = GestureMatchMode.All;
        [SerializeField] private List<HandGestureRuleSO> _rules = new List<HandGestureRuleSO>();

        public IReadOnlyList<HandGestureRuleSO> Rules => _rules;

        public override bool Evaluate(in HandFrameData frame)
        {
            if (!frame.IsTracked || _rules == null || _rules.Count == 0)
                return false;

            if (_matchMode == GestureMatchMode.All)
            {
                for (int i = 0; i < _rules.Count; i++)
                {
                    if (_rules[i] == null || _rules[i] == this)
                        continue;

                    if (!_rules[i].Evaluate(in frame))
                        return false;
                }
                return true;
            }

            for (int i = 0; i < _rules.Count; i++)
            {
                if (_rules[i] != null && _rules[i] != this && _rules[i].Evaluate(in frame))
                    return true;
            }
            return false;
        }
    }
}
