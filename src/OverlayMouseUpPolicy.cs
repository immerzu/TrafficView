namespace TrafficView
{
    internal enum OverlayMouseUpAction
    {
        None,
        ShowMenu,
        CommitLocation
    }

    /// <summary>
    /// Entscheidet, was beim Loslassen einer Maustaste auf dem Overlay geschieht.
    /// Ein einfacher Klick oeffnet das Menue, ein abgeschlossener Ziehvorgang uebernimmt
    /// die Position - auch dann, wenn Menue- und Ziehtaste dieselbe Taste sind.
    /// </summary>
    internal static class OverlayMouseUpPolicy
    {
        internal static OverlayMouseUpAction Resolve(
            bool isDragButton,
            bool isMenuButton,
            bool dragMoved,
            bool menuSuppressed)
        {
            if (dragMoved)
            {
                return isDragButton ? OverlayMouseUpAction.CommitLocation : OverlayMouseUpAction.None;
            }

            if (isMenuButton && !menuSuppressed)
            {
                return OverlayMouseUpAction.ShowMenu;
            }

            return OverlayMouseUpAction.None;
        }
    }
}
