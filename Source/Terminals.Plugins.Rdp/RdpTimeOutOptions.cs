using System;

namespace Terminals.Data
{
    [Serializable]
    public class RdpTimeOutOptions
    {
        private int shutdownTimeout = 10;
        /// <summary>
        /// Gets or sets the value in range 10 - 600
        /// </summary>
        public Int32 ShutdownTimeout
        {
            get
            {
                return CorrectValueToInterval(10, 600, shutdownTimeout);
            }
            set
            {
                shutdownTimeout = CorrectValueToInterval(10, 600, value);
            }
        }

        private int overallTimeout = 600;
        /// <summary>
        /// Gets or sets the value in range 10 - 600
        /// </summary>
        public Int32 OverallTimeout
        {
            get
            {
                return CorrectValueToInterval(10, 600, overallTimeout);
            }
            set
            {
               overallTimeout = CorrectValueToInterval(10, 600, value);
            }
        }

        private int connectionTimeout = 600;
        /// <summary>
        /// Gets or sets the value in range 10 - 600
        /// </summary>
        public Int32 ConnectionTimeout
        {
            get
            {
                return CorrectValueToInterval(10, 600, connectionTimeout);
            }
            set
            {
                connectionTimeout = CorrectValueToInterval(10, 600, value);
            }
        }

        private int idleTimeout = 240;
        /// <summary>
        /// Gets or sets the value in range 10 - 600, default is 240
        /// </summary>
        public Int32 IdleTimeout
        {
            get
            {
                return CorrectValueToInterval(10, 240, idleTimeout);
            }
            set
            {
                idleTimeout = CorrectValueToInterval(10, 240, value);
            }
        }

        internal const int MIN_KEEP_ALIVE_INTERVAL = 10;

        internal const int MAX_KEEP_ALIVE_INTERVAL = 3600;

        internal const int MIN_RECONNECT_ATTEMPTS = 1;

        internal const int MAX_RECONNECT_ATTEMPTS = 200;

        internal const int DEFAULT_RECONNECT_ATTEMPTS = 20;

        private int keepAliveInterval;
        /// <summary>
        /// Gets or sets seconds between keep alive packets, 0 is switched off, otherwise in range 10 - 3600.
        /// Keeps the connection open through network devices, which close idle connections.
        /// </summary>
        public Int32 KeepAliveInterval
        {
            get
            {
                return CorrectKeepAliveInterval(this.keepAliveInterval);
            }
            set
            {
                this.keepAliveInterval = CorrectKeepAliveInterval(value);
            }
        }

        /// <summary>
        /// Remote desktop client reconnects itself to the same session after network failure,
        /// before the connection is reported as lost. Switched off by default.
        /// </summary>
        public Boolean AutoReconnect { get; set; }

        private int maxReconnectAttempts = DEFAULT_RECONNECT_ATTEMPTS;
        /// <summary>
        /// Gets or sets number of automatic reconnect attempts in range 1 - 200, default is 20.
        /// </summary>
        public Int32 MaxReconnectAttempts
        {
            get
            {
                return CorrectValueToInterval(MIN_RECONNECT_ATTEMPTS, MAX_RECONNECT_ATTEMPTS, this.maxReconnectAttempts);
            }
            set
            {
                this.maxReconnectAttempts = CorrectValueToInterval(MIN_RECONNECT_ATTEMPTS, MAX_RECONNECT_ATTEMPTS, value);
            }
        }

        private static int CorrectKeepAliveInterval(int value)
        {
            if (value <= 0)
                return 0;

            return CorrectValueToInterval(MIN_KEEP_ALIVE_INTERVAL, MAX_KEEP_ALIVE_INTERVAL, value);
        }

        private static int CorrectValueToInterval(int minimum, int maximum, int value)
        {
            if (value > maximum)
                return maximum;

            if (value < minimum)
                return minimum;

            return value;
        }

        internal RdpTimeOutOptions Copy()
        {
            return new RdpTimeOutOptions
                {
                    IdleTimeout = this.IdleTimeout,
                    ConnectionTimeout = this.ConnectionTimeout,
                    OverallTimeout = this.OverallTimeout,
                    ShutdownTimeout = this.ShutdownTimeout,
                    KeepAliveInterval = this.KeepAliveInterval,
                    AutoReconnect = this.AutoReconnect,
                    MaxReconnectAttempts = this.MaxReconnectAttempts
                };
        }
    }
}
