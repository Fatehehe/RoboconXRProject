using System.Collections.Generic;
using RoboconXR.Gestures;
using RoboconXR.WristUI;

namespace RoboconXR.Interfaces
{
    /// <summary>
    /// Presentation contract for rendering and animating the wrist-mounted radial UI.
    /// </summary>
    public interface IWristMenuView
    {
        void UpdatePlacement(in HandFrameData frame, float deltaTime, bool allowSmoothing);
        void HideImmediate();
        void ShowHidden();
        void ShowPrimedHint();
        void ShowArmingProgress(float progress01);
        void ShowOpen(IReadOnlyList<WristOptionData> options, int selectedIndex, float needleAngleDeg);
        void UpdateOpenSelection(IReadOnlyList<WristOptionData> options, int selectedIndex, float needleAngleDeg, float deltaTime);
        void PlayConfirmFeedback(IReadOnlyList<WristOptionData> options, int confirmedIndex);
    }
}
