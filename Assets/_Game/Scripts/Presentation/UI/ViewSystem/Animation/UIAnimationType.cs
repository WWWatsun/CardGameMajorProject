namespace Game.Presentation.UI.ViewSystem
{
    public enum UIAnimationType
    {
        MoveOffset,     // Move by relative offset from base anchoredPosition (e.g. fly-in from (0, -500))
        Fade,           // CanvasGroup alpha transition (0 to 1, or 1 to 0)
        Scale,          // Local scale transition (e.g. (0,0,0) to (1,1,1))
        Rotate,         // Local euler rotation transition (e.g. (0,0,-90) to (0,0,0))
        PunchScale,     // DOTween punch scale (emphasis pop / bounce)
        PunchPosition,  // DOTween punch position (recoil / tap)
        ShakePosition,  // DOTween shake position (rumble / error alert)
        AnimationClip   // Legacy or Mecanim AnimationClip playback
    }

    public enum UIPlayMode
    {
        Parallel,       // All actions run concurrently (DOTween Join)
        Sequential      // Actions run one after another (DOTween Append)
    }
}
