namespace Terminals.Data.DB
{
    /// <summary>
    /// Stored credential set, row in Credentials table joined with its CredentialBase row.
    /// </summary>
    internal partial class DbCredentialSet : DbCredentialBase
    {
        public string Name { get; set; }
    }
}
