using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace TrafficClassificationPrototype
{
    /// <summary>
    /// Minimaler pcapng-Containerleser (Blockstruktur nach Spezifikation).
    /// Die Protokolldekodierung erfolgt mit PacketDotNet.
    /// </summary>
    internal sealed class PcapNgReader
    {
        internal sealed class Block
        {
            public int InterfaceId;
            public long TimestampMicroseconds;
            public int OriginalLength;
            public byte[] Data;
            public int LinkType;
        }

        internal static List<Block> Read(string path)
        {
            List<Block> blocks = new List<Block>();
            Dictionary<int, int> linkTypes = new Dictionary<int, int>();
            byte[] bytes = File.ReadAllBytes(path);
            int offset = 0;

            while (offset + 12 <= bytes.Length)
            {
                uint blockType = BitConverter.ToUInt32(bytes, offset);
                int blockLength = (int)BitConverter.ToUInt32(bytes, offset + 4);
                if (blockLength < 12 || offset + blockLength > bytes.Length)
                {
                    break;
                }

                int bodyOffset = offset + 8;
                int bodyLength = blockLength - 12;

                if (blockType == 0x00000001 && bodyLength >= 8)
                {
                    // Interface Description Block
                    int linkType = BitConverter.ToUInt16(bytes, bodyOffset);
                    linkTypes[linkTypes.Count] = linkType;
                }
                else if (blockType == 0x00000006 && bodyLength >= 20)
                {
                    // Enhanced Packet Block
                    int interfaceId = (int)BitConverter.ToUInt32(bytes, bodyOffset);
                    uint timestampHigh = BitConverter.ToUInt32(bytes, bodyOffset + 4);
                    uint timestampLow = BitConverter.ToUInt32(bytes, bodyOffset + 8);
                    int capturedLength = (int)BitConverter.ToUInt32(bytes, bodyOffset + 12);
                    int originalLength = (int)BitConverter.ToUInt32(bytes, bodyOffset + 16);
                    if (capturedLength < 0 || 20 + capturedLength > bodyLength)
                    {
                        offset += blockLength;
                        continue;
                    }

                    byte[] data = new byte[capturedLength];
                    Array.Copy(bytes, bodyOffset + 20, data, 0, capturedLength);
                    int linkType;
                    if (!linkTypes.TryGetValue(interfaceId, out linkType))
                    {
                        linkType = 1; // Ethernet als Rueckfall
                    }

                    blocks.Add(new Block
                    {
                        InterfaceId = interfaceId,
                        TimestampMicroseconds = ((long)timestampHigh << 32 | timestampLow) / 1000L,
                        OriginalLength = originalLength,
                        Data = data,
                        LinkType = linkType
                    });
                }

                offset += blockLength;
            }

            return blocks;
        }
    }
}
