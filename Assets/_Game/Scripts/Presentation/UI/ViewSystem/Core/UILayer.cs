namespace Game.Presentation.UI.ViewSystem
{
    public enum UILayer
    {
        Background, // Static backgrounds or 2D backdrops
        Screen,     // Full screens (MainMenu, DeckBuilder, BattleView). Mutually exclusive or stacked.
        HUD,        // Persistent gameplay heads-up display
        Popup,      // Modal dialogs, settings, card inspection, confirmation boxes
        Overlay,    // Tooltips, drag-and-drop ghosts
        Toast       // Auto-dismissing notification banners and floating alerts
    }

    public enum ViewState
    {
        Hidden,
        Showing,
        Visible,
        Hiding
    }
}
