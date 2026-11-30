using System;
using System.Net;
using System.Net.Sockets;

namespace TrafficClassificationPrototype
{
    /// <summary>
    /// Dekodiert Paketrahmen aus Microsoft-Windows-NDIS-PacketCapture.
    /// WLAN liefert rohe 802.11-Frames, Ethernet liefert Ethernet-Frames.
    /// </summary>
    internal static class NdisPacketParser
    {
        /// <summary>
        /// Wandelt einen rohen 802.11-Datenframe in einen Ethernet-Frame um.
        /// Der Protected-Bit wird ignoriert: ndiscap liefert die Nutzlast bereits
        /// entschluesselt (siehe etl2pcapng). Retry-Frames werden ueber die
        /// Sequenznummer erkannt; die Entscheidung trifft der Aufrufer.
        /// </summary>
        internal static byte[] Convert80211(byte[] data, out bool retry, out ulong sequenceKey)
        {
            retry = false;
            sequenceKey = 0UL;

            if (data == null || data.Length < 24)
            {
                return null;
            }

            int frameControl = data[0] | (data[1] << 8);
            int frameType = (frameControl >> 2) & 0x3;
            int subType = (frameControl >> 4) & 0xF;
            if (frameType != 2)
            {
                return null;
            }

            int flags = data[1];
            bool toDs = (flags & 0x01) != 0;
            bool fromDs = (flags & 0x02) != 0;
            retry = (flags & 0x08) != 0;

            for (int macByte = 10; macByte <= 15; macByte++)
            {
                sequenceKey = (sequenceKey << 8) | (ulong)data[macByte];
            }

            uint sequenceControl = (uint)((data[22] | (data[23] << 8)) & 0xFFFF);
            sequenceKey = (sequenceKey << 16) | sequenceControl;

            int headerLength = 24;
            if (toDs && fromDs)
            {
                headerLength += 6;
            }

            bool qos = (subType & 0x8) != 0;
            if (qos)
            {
                headerLength += 2;
                if ((flags & 0x80) != 0)
                {
                    headerLength += 4;
                }
            }

            if (data.Length < headerLength + 8)
            {
                return null;
            }

            int llc = headerLength;
            if (data[llc] != 0xAA || data[llc + 1] != 0xAA || data[llc + 2] != 0x03)
            {
                return null;
            }

            int etherType = (data[llc + 6] << 8) | data[llc + 7];
            if (etherType != 0x0800 && etherType != 0x86DD && etherType != 0x0806)
            {
                return null;
            }

            int payloadLength = data.Length - (llc + 8);
            byte[] ethernet = new byte[14 + payloadLength];
            ethernet[12] = (byte)(etherType >> 8);
            ethernet[13] = (byte)(etherType & 0xFF);
            Array.Copy(data, llc + 8, ethernet, 14, payloadLength);
            return ethernet;
        }

        internal static bool TryGetEndpoints(byte[] ethernet, out IPAddress source, out IPAddress destination)
        {
            source = null;
            destination = null;
            if (ethernet == null || ethernet.Length < 14)
            {
                return false;
            }

            int offset = 12;
            int etherType = (ethernet[offset] << 8) | ethernet[offset + 1];
            offset += 2;

            // VLAN-Tags ueberspringen (802.1Q / QinQ).
            while ((etherType == 0x8100 || etherType == 0x88A8) && ethernet.Length >= offset + 4)
            {
                etherType = (ethernet[offset + 2] << 8) | ethernet[offset + 3];
                offset += 4;
            }

            if (etherType == 0x0800)
            {
                if (ethernet.Length < offset + 20)
                {
                    return false;
                }

                int versionAndHeader = ethernet[offset];
                if ((versionAndHeader >> 4) != 4)
                {
                    return false;
                }

                int headerLength = (versionAndHeader & 0x0F) * 4;
                if (headerLength < 20 || ethernet.Length < offset + headerLength)
                {
                    return false;
                }

                byte[] src = new byte[4];
                byte[] dst = new byte[4];
                Array.Copy(ethernet, offset + 12, src, 0, 4);
                Array.Copy(ethernet, offset + 16, dst, 0, 4);
                source = new IPAddress(src);
                destination = new IPAddress(dst);
                return true;
            }

            if (etherType == 0x86DD)
            {
                if (ethernet.Length < offset + 40)
                {
                    return false;
                }

                if ((ethernet[offset] >> 4) != 6)
                {
                    return false;
                }

                byte[] src = new byte[16];
                byte[] dst = new byte[16];
                Array.Copy(ethernet, offset + 8, src, 0, 16);
                Array.Copy(ethernet, offset + 24, dst, 0, 16);
                source = new IPAddress(src);
                destination = new IPAddress(dst);
                return true;
            }

            return false;
        }
    }
}
