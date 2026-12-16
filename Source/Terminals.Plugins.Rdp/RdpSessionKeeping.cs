using Terminals.Data;

namespace Terminals.Connections
{
    /// <summary>
    /// Converts keep alive and automatic reconnect options to the values of the remote desktop client control.
    /// </summary>
    internal static class RdpSessionKeeping
    {
        /// <summary>
        /// Returns the keep alive interval in milliseconds as expected by the client, 0 switches it off.
        /// </summary>
        internal static int ToKeepAliveMilliseconds(RdpTimeOutOptions timeOuts)
        {
            return timeOuts.KeepAliveInterval * 1000;
        }

        /// <summary>
        /// Returns number of automatic reconnect attempts, 0 if automatic reconnect is switched off.
        /// </summary>
        internal static int ToMaxReconnectAttempts(RdpTimeOutOptions timeOuts)
        {
            return timeOuts.AutoReconnect ? timeOuts.MaxReconnectAttempts : 0;
        }
    }
}
