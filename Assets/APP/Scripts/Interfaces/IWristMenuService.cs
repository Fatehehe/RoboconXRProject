using System;
using System.Collections.Generic;
using RoboconXR.WristUI;

namespace RoboconXR.Interfaces
{
    /// <summary>
    /// Manages the wrist circular menu lifecycle, wrist-roll option selection, and selection events.
    /// </summary>
    public interface IWristMenuService
    {
        WristInteractionState CurrentState { get; }
        WristMenuOptionId SelectedOption { get; }
        WristMenuOptionId LastConfirmedOption { get; }
        int SelectedOptionIndex { get; }
        float DwellProgress { get; }
        float CurrentTwistDegrees { get; }
        IReadOnlyList<WristOptionData> Options { get; }

        event Action<WristStateChangedEvent> StateChanged;
        event Action MenuOpened;
        event Action MenuDismissed;
        event Action<WristOptionHighlightedEvent> OptionHighlighted;
        event Action<WristOptionConfirmedEvent> OptionConfirmed;

        bool TryGetOption(WristMenuOptionId optionId, out WristOptionData option);
        void Dismiss();
    }
}
