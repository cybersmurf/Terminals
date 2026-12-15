namespace Terminals.Data.DB
{
    /// <summary>
    /// Stored values of one row in CredentialBase table.
    /// </summary>
    internal partial class DbCredentialBase
    {
        public int Id { get; set; }

        public string EncryptedUserName { get; set; }

        public string EncryptedDomain { get; set; }

        public string EncryptedPassword { get; set; }
    }
}
