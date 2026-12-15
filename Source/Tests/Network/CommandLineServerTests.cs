using System;
using System.Diagnostics;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.CommandLine;
using Terminals.Network;

namespace Tests.Network
{
    [TestClass]
    public class CommandLineServerTests
    {
        private const int CONNECT_TIMEOUT = 2000;

        private string pipeName;

        [TestInitialize]
        public void SetUp()
        {
            this.pipeName = "Terminals.Tests." + Guid.NewGuid().ToString("N");
        }

        [TestMethod]
        public void RunningServer_ForwardCommand_ProcessesArguments()
        {
            CommandLineArgs received = null;
            var server = new CommandLineServer(this.pipeName, args => received = args);
            server.Open();
            try
            {
                var sent = new CommandLineArgs { url = "rdp://server", favs = "A,B" };

                bool forwarded = CommandLineServer.ForwardCommand(this.pipeName, sent, CONNECT_TIMEOUT);

                Assert.IsTrue(forwarded, "Running instance has to confirm the command.");
                Assert.IsNotNull(received);
                Assert.AreEqual("rdp://server", received.url);
                Assert.AreEqual("A,B", received.favs);
            }
            finally
            {
                server.Close();
            }
        }

        [TestMethod]
        public void TwoCommands_ForwardCommand_ProcessesBoth()
        {
            int processed = 0;
            var server = new CommandLineServer(this.pipeName, args => processed++);
            server.Open();
            try
            {
                CommandLineServer.ForwardCommand(this.pipeName, new CommandLineArgs(), CONNECT_TIMEOUT);
                CommandLineServer.ForwardCommand(this.pipeName, new CommandLineArgs(), CONNECT_TIMEOUT);

                Assert.AreEqual(2, processed);
            }
            finally
            {
                server.Close();
            }
        }

        [TestMethod]
        public void FailingProcessing_ForwardCommand_ReturnsFalse()
        {
            var server = new CommandLineServer(this.pipeName, args => throw new InvalidOperationException("Form closed"));
            server.Open();
            try
            {
                bool forwarded = CommandLineServer.ForwardCommand(this.pipeName, new CommandLineArgs(), CONNECT_TIMEOUT);

                Assert.IsFalse(forwarded);
            }
            finally
            {
                server.Close();
            }
        }

        [TestMethod]
        public void ClosedServer_ForwardCommand_ReturnsFalse()
        {
            var server = new CommandLineServer(this.pipeName, args => { });
            server.Open();
            Stopwatch closing = Stopwatch.StartNew();
            server.Close();
            closing.Stop();

            bool forwarded = CommandLineServer.ForwardCommand(this.pipeName, new CommandLineArgs(), 200);

            Assert.IsFalse(forwarded);
            Assert.IsLessThan(2000L, closing.ElapsedMilliseconds, "Closing waits for the listener only shortly.");
        }
    }
}
