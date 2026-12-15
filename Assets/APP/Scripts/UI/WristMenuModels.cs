using System;
using RoboconXR.Enums;
using UnityEngine;

namespace RoboconXR.UI
{
    /// <summary>
    /// Data definition for a single wedge option on the wrist radial menu.
    /// </summary>
    [Serializable]
    public sealed class WristOptionData
    {
        public WristMenuOptionId OptionId = WristMenuOptionId.Option1;
        public string Key = "option_1";
        public string Label = "OPTION 1";
        public Color AccentColor = new Color(0.12f, 0.52f, 0.90f, 1f);
    }
}
