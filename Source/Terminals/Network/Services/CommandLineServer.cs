using System;
using System.IO;
using System.IO.Pipes;
using System.Runtime.Serialization;
using System.Threading;
using System.Xml;
using Terminals.CommandLine;
#if NETFRAMEWORK
using System.Security.AccessControl;
using System.Security.Principal;
#endif

namespace Terminals.Network
{
    /// <summary>
    /// Receives command line arguments from next started application instance of the same user
    /// over named pipe. Replaces WCF net.pipe service, which isn't available in .NET 5+.
    /// Message: 4 bytes length of the content followed by CommandLineArgs serialized by DataContractSerializer.
    /// The server answers by one byte, when the command was processed.
    /// </summary>
    internal sealed class CommandLineServer
    {
        private const string PIPE_BASE_NAME = "Terminals.CommandLineService";

        private const int MAX_MESSAGE_LENGTH = 1024 * 1024;

        private const int ACKNOWLEDGED = 1;

        private const int CLIENT_CONNECT_TIMEOUT = 5000;

        private const int CLOSE_TIMEOUT = 2000;

        private const int RELEASE_TIMEOUT = 100;

        private static readonly DataContractSerializer serializer = new DataContractSerializer(typeof(CommandLineArgs));

        private readonly string pipeName;

        private readonly Action<CommandLineArgs> processCommand;

        private volatile bool closing;

        private Thread listener;

        /// <summary>
        /// Pipe names are visible across sessions on terminal server, so the user sid isolates the users.
        /// </summary>
        private static string UserSpecificPipeName
        {
            get { return string.Format("{0}.{1}", PIPE_BASE_NAME, WindowsUserIdentifiers.GetCurrentUserSid()); }
        }

        internal CommandLineServer(MainForm mainForm)
            : this(UserSpecificPipeName, args => ProcessByMainForm(mainForm, args))
        {
        }

        internal CommandLineServer(string pipeName, Action<CommandLineArgs> processCommand)
        {
            this.pipeName = pipeName;
            this.processCommand = processCommand;
        }

        private static void ProcessByMainForm(MainForm mainForm, CommandLineArgs args)
        {
            // the same as WCF did, the command is processed by the UI thread
            mainForm.Invoke(new Action(() =>
            {
                mainForm.HandleCommandLineActions(args);
                mainForm.BringToFront();
                mainForm.Focus();
            }));
        }

        internal void Open()
        {
            this.closing = false;
            this.listener = new Thread(this.Listen)
            {
                IsBackground = true,
                Name = "Command line server"
            };
            this.listener.Start();
        }

        internal void Close()
        {
            if (this.listener == null)
                return;

            this.closing = true;
            DateTime timeout = DateTime.Now.AddMilliseconds(CLOSE_TIMEOUT);
            while (this.listener.IsAlive && DateTime.Now < timeout)
            {
                ReleaseWaitingListener(this.pipeName);
                this.listener.Join(RELEASE_TIMEOUT);
            }

            this.listener = null;
        }

        /// <summary>
        /// The listener waits for a client, so connect it, it then finds out the server is closing.
        /// </summary>
        private static void ReleaseWaitingListener(string pipeName)
        {
            try
            {
                using (var client = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut))
                {
                    client.Connect(RELEASE_TIMEOUT);
                }
            }
            catch (TimeoutException)
            {
                // the listener isn't waiting
            }
            catch (IOException)
            {
                // the listener closed the pipe in between
            }
        }

        private void Listen()
        {
            while (!this.closing)
            {
                try
                {
                    using (NamedPipeServerStream pipe = CreateServerPipe(this.pipeName))
                    {
                        pipe.WaitForConnection();
                        if (this.closing)
                            return;

                        this.ProcessRequest(pipe);
                    }
                }
                catch (Exception exception)
                {
                    if (this.closing)
                        return;

                    Logging.Error("Command line server wasn't able to process request.", exception);
                }
            }
        }

        private void ProcessRequest(NamedPipeServerStream pipe)
        {
            byte[] content = ReadMessage(pipe);
            CommandLineArgs args = Deserialize(content);
            this.processCommand(args);
            pipe.WriteByte(ACKNOWLEDGED);
            pipe.WaitForPipeDrain();
        }

        private static NamedPipeServerStream CreateServerPipe(string pipeName)
        {
#if NETFRAMEWORK
            var security = new PipeSecurity();
            SecurityIdentifier currentUser = WindowsIdentity.GetCurrent().User;
            security.AddAccessRule(new PipeAccessRule(currentUser, PipeAccessRights.FullControl, AccessControlType.Allow));
            return new NamedPipeServerStream(pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
                PipeOptions.None, 0, 0, security);
#else
            return new NamedPipeServerStream(pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
                PipeOptions.CurrentUserOnly);
#endif
        }

        /// <summary>
        /// Sends the command to already running application instance.
        /// Returns true, if the instance received and processed the command; otherwise false.
        /// </summary>
        internal static bool ForwardCommand(CommandLineArgs args)
        {
            return ForwardCommand(UserSpecificPipeName, args, CLIENT_CONNECT_TIMEOUT);
        }

        internal static bool ForwardCommand(string pipeName, CommandLineArgs args, int connectTimeout)
        {
            try
            {
                using (NamedPipeClientStream pipe = CreateClientPipe(pipeName))
                {
                    pipe.Connect(connectTimeout);
                    WriteMessage(pipe, Serialize(args));
                    return pipe.ReadByte() == ACKNOWLEDGED;
                }
            }
            catch (TimeoutException)
            {
                return false;
            }
            catch (IOException)
            {
                return false;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
        }

        private static NamedPipeClientStream CreateClientPipe(string pipeName)
        {
#if NETFRAMEWORK
            return new NamedPipeClientStream(".", pipeName, PipeDirection.InOut);
#else
            return new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.CurrentUserOnly);
#endif
        }

        private static byte[] Serialize(CommandLineArgs args)
        {
            using (var stream = new MemoryStream())
            {
                serializer.WriteObject(stream, args);
                return stream.ToArray();
            }
        }

        private static CommandLineArgs Deserialize(byte[] content)
        {
            using (XmlDictionaryReader reader = XmlDictionaryReader.CreateTextReader(content, new XmlDictionaryReaderQuotas()))
            {
                return (CommandLineArgs)serializer.ReadObject(reader);
            }
        }

        private static void WriteMessage(Stream pipe, byte[] content)
        {
            byte[] length = BitConverter.GetBytes(content.Length);
            pipe.Write(length, 0, length.Length);
            pipe.Write(content, 0, content.Length);
            pipe.Flush();
        }

        private static byte[] ReadMessage(Stream pipe)
        {
            byte[] lengthBytes = ReadExactly(pipe, sizeof(int));
            int length = BitConverter.ToInt32(lengthBytes, 0);
            if (length <= 0 || length > MAX_MESSAGE_LENGTH)
                throw new InvalidDataException("Invalid command line message length " + length);

            return ReadExactly(pipe, length);
        }

        private static byte[] ReadExactly(Stream pipe, int count)
        {
            var buffer = new byte[count];
            int offset = 0;
            while (offset < count)
            {
                int read = pipe.Read(buffer, offset, count - offset);
                if (read == 0)
                    throw new EndOfStreamException("Command line message isn't complete.");

                offset += read;
            }

            return buffer;
        }
    }
}
