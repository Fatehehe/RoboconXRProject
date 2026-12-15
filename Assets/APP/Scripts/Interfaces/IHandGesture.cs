using RoboconXR.Gestures;

namespace RoboconXR.Interfaces
{
    /// <summary>
    /// Stateless reusable gesture evaluator operating on a per-frame <see cref="HandFrameData"/> snapshot.
    /// </summary>
    public interface IHandGesture
    {
        HandGestureId GestureId { get; }
        string GestureName { get; }
        bool Evaluate(in HandFrameData frame);
    }

    /// <summary>
    /// Stateful gesture or multi-step sequence detector updated over time.
    /// </summary>
    public interface IStatefulHandGesture
    {
        HandGestureId GestureId { get; }
        string GestureName { get; }
        GestureSequenceSnapshot CurrentSnapshot { get; }
        bool IsActive { get; }

        void Tick(in HandFrameData frame, float deltaTime);
        void Reset();
    }
}
