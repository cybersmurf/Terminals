using System;

namespace Terminals.Data.DB.Access
{
    /// <summary>
    /// The current Windows account doesn't have permission for the requested change in the shared database.
    /// </summary>
    [Serializable]
    internal class AccessDeniedException : Exception
    {
        internal AccessDeniedException(string message)
            : base(message)
        {
        }
    }
}
