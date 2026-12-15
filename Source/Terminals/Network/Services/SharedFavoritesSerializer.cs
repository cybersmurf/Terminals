using System.Collections.Generic;
using System.IO;
using System.Xml;
using System.Xml.Serialization;

namespace Terminals.Network
{
    /// <summary>
    /// Converts favorites shared over network to XML and back. Only the SharedFavorite type is accepted,
    /// so the received data can't create any other objects (BinaryFormatter used before allowed it
    /// and isn't available in .NET 9+ anymore).
    /// </summary>
    internal static class SharedFavoritesSerializer
    {
        private static readonly XmlSerializer serializer = new XmlSerializer(typeof(List<SharedFavorite>));

        internal static byte[] Serialize(List<SharedFavorite> favorites)
        {
            using (var stream = new MemoryStream())
            {
                serializer.Serialize(stream, favorites);
                return stream.ToArray();
            }
        }

        internal static List<SharedFavorite> Deserialize(Stream stream)
        {
            var settings = new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null
            };

            using (XmlReader reader = XmlReader.Create(stream, settings))
            {
                return (List<SharedFavorite>)serializer.Deserialize(reader);
            }
        }
    }
}
