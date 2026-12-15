using System;
using System.Text;

namespace Terminals.Network.Tools.Pcap
{
    /// <summary>
    /// Read only hexadecimal view of captured packet: offset, bytes and printable ASCII characters.
    /// </summary>
    internal static class HexDump
    {
        internal static string Format(byte[] data, int bytesPerLine)
        {
            if (data == null || data.Length == 0)
                return string.Empty;

            if (bytesPerLine <= 0)
                throw new ArgumentOutOfRangeException(nameof(bytesPerLine));

            var result = new StringBuilder((data.Length / bytesPerLine + 1) * (bytesPerLine * 4 + 12));
            for (int lineStart = 0; lineStart < data.Length; lineStart += bytesPerLine)
            {
                int count = Math.Min(bytesPerLine, data.Length - lineStart);
                result.Append(lineStart.ToString("X8")).Append("  ");
                for (int index = 0; index < bytesPerLine; index++)
                {
                    if (index < count)
                        result.Append(data[lineStart + index].ToString("X2")).Append(' ');
                    else
                        result.Append("   ");
                }

                result.Append(' ');
                for (int index = 0; index < count; index++)
                {
                    byte value = data[lineStart + index];
                    result.Append(value >= 0x20 && value < 0x7F ? (char)value : '.');
                }

                result.Append("\r\n");
            }

            return result.ToString();
        }
    }
}
