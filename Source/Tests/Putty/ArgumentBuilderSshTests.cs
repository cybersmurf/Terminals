using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Plugins.Putty;

namespace Tests.Putty
{
    [TestClass]
    public class ArgumentBuilderTests : PuttyArgumentBuilderTests<SshOptions>
    {
        [TestInitialize]
        public void Setup()
        {
            this.Protocol = SshConnectionPlugin.SSH;

            this.Options = new SshOptions()
            {
                SessionName = "session",
                EnableCompression = false,
                X11Forwarding = false,
                EnablePagentAuthentication = false,
                EnablePagentForwarding = false,
                SshVersion = SshVersion.SshNegotiate,
                Verbose = false
            };
        }

        [TestMethod]
        public void ValidFavoriteAndCredentials__Build_GeneratesLoginAndPasswordFileAttributes()
        {
            string arguments = this.BuildArguments(@"C:\Temp\putty-1.tmp");
            Assert.AreEqual(" -load session -ssh -l user -pwfile C:\\Temp\\putty-1.tmp -noagent -a -x server", arguments, "Arguments weren't built as expected");
        }

        [TestMethod]
        public void PasswordFile_Build_NeverPutsPasswordToCommandLine()
        {
            string arguments = this.BuildArguments(@"C:\Users\My Name\AppData\Local\Temp\Terminals\putty-1.tmp");
            StringAssert.Contains(arguments, " -pwfile \"C:\\Users\\My Name\\AppData\\Local\\Temp\\Terminals\\putty-1.tmp\"");
            Assert.IsFalse(arguments.Contains("password"), "Password can't be visible in the process list");
            Assert.IsFalse(arguments.Contains(" -pw "), "-pw shows the password in the process list");
        }

        [TestMethod]
        public void NoPasswordFile_Build_OmitsPassword()
        {
            string arguments = this.BuildArguments();
            Assert.IsFalse(arguments.Contains(" -pw"), "PuTTY asks for the password itself");
        }

        [TestMethod]
        public void PrivateKeyFile_Build_GeneratesQuotedKeyAttribute()
        {
            this.Options.PrivateKeyFile = @"C:\Keys\my server.ppk";
            string arguments = this.BuildArguments();
            StringAssert.Contains(arguments, " -i \"C:\\Keys\\my server.ppk\" ");
        }

        [TestMethod]
        public void Copy_KeepsPrivateKeyFile()
        {
            this.Options.PrivateKeyFile = "key.ppk";
            var copy = (SshOptions)this.Options.Copy();
            Assert.AreEqual("key.ppk", copy.PrivateKeyFile);
        }

        [TestMethod]
        public void X11ForwardingTrue_Build_GeneratesXAttribute()
        {
            this.Options.X11Forwarding = true;
            string arguments = this.BuildArguments();
            Assert.IsTrue(arguments.Contains(" -X "), "-X for X11 should be present.");
        }

        [TestMethod]
        public void EnablePagentAuthenticationTrue_Build_GeneratesAgentAttribute()
        {
            this.Options.EnablePagentAuthentication = true;
            string arguments = this.BuildArguments();
            Assert.IsTrue(arguments.Contains(" -agent"), "-agent should be present.");
        }

        [TestMethod]
        public void EnablePagentForwardingTrue_Build_GeneratesAAttribute()
        {
            this.Options.EnablePagentForwarding = true;
            string arguments = this.BuildArguments();
            Assert.IsTrue(arguments.Contains(" -A "), "-A should be present.");
        }

        [TestMethod]
        public void EnableCompressionTrue_Build_GeneratesCompressionAttribute()
        {
            this.Options.EnableCompression = true;
            string arguments = this.BuildArguments();
            Assert.IsTrue(arguments.Contains(" -C "), "-C for compression should be present.");
        }

        [TestMethod]
        public void SshVersion1_Build_Generates1Attribute()
        {
            this.Options.SshVersion = SshVersion.SshVersion1;
            string arguments = this.BuildArguments();
            Assert.IsTrue(arguments.Contains(" -1 "), "-1 should be present.");
        }

        [TestMethod]
        public void SshVersion2_Build_Generates2Attribute()
        {
            this.Options.SshVersion = SshVersion.SshVersion2;
            string arguments = this.BuildArguments();
            Assert.IsTrue(arguments.Contains(" -2 "), "-2 should be present.");
        }

        [TestMethod]
        public void SshNegotiate_Build_GeneratesNoVersionAttribute()
        {
            this.Options.SshVersion = SshVersion.SshNegotiate;
            string arguments = this.BuildArguments();
            Assert.IsTrue(!arguments.Contains(" -1 "), "-1 should NOT be present.");
            Assert.IsTrue(!arguments.Contains(" -2 "), "-2 should NOT be present.");
        }
    }
}

