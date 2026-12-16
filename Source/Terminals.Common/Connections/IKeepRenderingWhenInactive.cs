namespace Terminals.Connections
{
    /// <summary>
    /// Connection, which can ask to stay visible behind the selected tab, when its tab isn't selected.
    /// Remote desktop may stop drawing the remote session, when its control is hidden.
    /// </summary>
    public interface IKeepRenderingWhenInactive
    {
        /// <summary>
        /// Gets true, if the connection control has to stay visible, when its tab isn't selected.
        /// </summary>
        bool KeepRenderingWhenInactive { get; }
    }
}
