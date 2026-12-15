using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using Terminals.Connections;
using Terminals.Data;

namespace Terminals.Network
{
    internal class Server
    {
        private readonly IPersistence persistence;

        private readonly ConnectionManager connectionManager;

        private readonly TcpListener server = new TcpListener(IPAddress.Any, SERVER_PORT);
        internal const int SERVER_PORT = 1216;
        public bool ServerOnline { get; private set; }

        public Server(IPersistence persistence, ConnectionManager connectionManager)
        {
            this.persistence = persistence;
            this.connectionManager = connectionManager;
        }

        public void Stop()
        {
            ServerOnline = false;
        }

        public void Start()
        {
            ServerOnline = true;
            ThreadPool.QueueUserWorkItem(new WaitCallback(StartServer), null);
        }

        private static void FinishDisconnect(Socket incomingSocket)
        {
            incomingSocket.Disconnect(true);
        }

        private void StartServer(object data)
        {
            try
            {
                while (ServerOnline)
                {
                    this.server.Start();
                    Socket incomingSocket = this.server.AcceptSocket();
                    byte[] received = new byte[512];
                    incomingSocket.Receive(received, received.Length, 0);
                    string userName = Encoding.Default.GetString(received);
                    SendFavorites(incomingSocket);
                }
                this.server.Stop();
            }
            catch (Exception exc)
            {
                Logging.Error("StartServer", exc);
            }
        }

        private void SendFavorites(Socket incomingSocket)
        {
            List<SharedFavorite> list = FavoritesToSharedList();
            Byte[] data = SharedFavoritesSerializer.Serialize(list);
            incomingSocket.Send(data);
            FinishDisconnect(incomingSocket);
        }

        private List<SharedFavorite> FavoritesToSharedList()
        {
            IFavorites favoritesToShare = this.persistence.Favorites;
            var list = new List<SharedFavorite>();

            foreach (IFavorite favorite in favoritesToShare)
            {
                FavoriteConfigurationElement configFavorite = ModelConverterV2ToV1.ConvertToFavorite(favorite, persistence, this.connectionManager);
                list.Add(SharedFavorite.ConvertFromFavorite(this.persistence, configFavorite));
            }
            return list;
        }
    }
}
