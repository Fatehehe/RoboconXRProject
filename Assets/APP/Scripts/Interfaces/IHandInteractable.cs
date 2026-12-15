namespace RoboconXR.Interfaces
{
    /// <summary>
    /// Contract for world objects that react to fingertip trigger entry and exit.
    /// </summary>
    public interface IHandInteractable
    {
        void OnTipEnter();
        void OnTipExit();
    }
}
