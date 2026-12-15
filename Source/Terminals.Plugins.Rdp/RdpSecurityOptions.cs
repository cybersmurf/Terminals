using System;

namespace Terminals.Data
{
    [Serializable]
    public class RdpSecurityOptions
    {
        public Boolean Enabled { get; set; }
        public Boolean EnableEncryption { get; set; }
        
        public Boolean EnableTLSAuthentication { get; set; }
        public Boolean EnableNLAAuthentication { get; set; }

        /// <summary>
        /// Sign in to the remote computer using Microsoft Entra ID account (enablerdsaadauth in rdp files).
        /// </summary>
        public Boolean EnableEntraIdAuthentication { get; set; }

        /// <summary>
        /// Remote Credential Guard: Kerberos requests are redirected back to this computer,
        /// the signed-in Windows account is used and its credentials aren't sent to the remote computer.
        /// </summary>
        public Boolean RemoteCredentialGuard { get; set; }

        /// <summary>
        /// Restricted Admin mode: credentials aren't delegated to the remote computer.
        /// Ignored, if <see cref="RemoteCredentialGuard"/> is used.
        /// </summary>
        public Boolean RestrictedAdmin { get; set; }

        /// <summary>
        /// Fully qualified name of Kerberos Key Distribution Center proxy (kdcproxyname in rdp files).
        /// </summary>
        public String KdcProxyName { get; set; }

        private string workingFolder;
        public String WorkingFolder
        {
            get
            {
                return this.workingFolder;
            }
            set
            {
                this.workingFolder = value;
            }
        }

        private string startProgram;
        public String StartProgram
        {
            get
            {
                return this.startProgram;
            }
            set
            {
                this.startProgram = value;
            }
        }

        internal RdpSecurityOptions Copy()
        {
            return new RdpSecurityOptions
                {
                    Enabled = this.Enabled,
                    EnableEncryption = this.EnableEncryption,
                    EnableNLAAuthentication = this.EnableNLAAuthentication,
                    EnableTLSAuthentication = this.EnableTLSAuthentication,
                    EnableEntraIdAuthentication = this.EnableEntraIdAuthentication,
                    RemoteCredentialGuard = this.RemoteCredentialGuard,
                    RestrictedAdmin = this.RestrictedAdmin,
                    KdcProxyName = this.KdcProxyName,
                    WorkingFolder = this.WorkingFolder,
                    StartProgram = this.StartProgram
                };
        }
    }
}
