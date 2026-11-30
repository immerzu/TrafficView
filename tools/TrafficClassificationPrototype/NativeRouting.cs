using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace TrafficClassificationPrototype
{
    /// <summary>
    /// Fragt die beste Route ueber GetBestRoute2 ab (keine Administratorrechte noetig).
    /// Die Ausgabestruktur MIB_IPFORWARD_ROW2 wird als Rohpuffer gelesen, weil nur der
    /// InterfaceIndex benoetigt wird (Offset 8 nach NET_LUID).
    /// </summary>
    internal static class NativeRouting
    {
        private const int SockaddrInetSize = 28;
        private const int ForwardRowBufferSize = 128;
        private const int InterfaceIndexOffset = 8;

        [DllImport("iphlpapi.dll", SetLastError = true)]
        private static extern uint GetBestRoute2(
            IntPtr interfaceLuid,
            uint interfaceIndex,
            IntPtr sourceAddress,
            IntPtr destinationAddress,
            uint addressSortOptions,
            IntPtr bestRoute,
            IntPtr bestSourceAddress);

        internal static bool TryGetBestRouteInterface(IPAddress destination, out int interfaceIndex, out string adapterName)
        {
            interfaceIndex = 0;
            adapterName = null;
            if (destination == null)
            {
                return false;
            }

            IntPtr destinationBuffer = IntPtr.Zero;
            IntPtr routeBuffer = IntPtr.Zero;
            IntPtr sourceBuffer = IntPtr.Zero;

            try
            {
                destinationBuffer = BuildSockaddrInet(destination);
                routeBuffer = Marshal.AllocHGlobal(ForwardRowBufferSize);
                sourceBuffer = Marshal.AllocHGlobal(SockaddrInetSize);
                ZeroMemory(routeBuffer, ForwardRowBufferSize);
                ZeroMemory(sourceBuffer, SockaddrInetSize);

                uint result = GetBestRoute2(
                    IntPtr.Zero,
                    0,
                    IntPtr.Zero,
                    destinationBuffer,
                    0,
                    routeBuffer,
                    sourceBuffer);

                if (result != 0)
                {
                    return false;
                }

                interfaceIndex = Marshal.ReadInt32(routeBuffer, InterfaceIndexOffset);
                adapterName = FindAdapterName(interfaceIndex);
                return interfaceIndex > 0;
            }
            finally
            {
                if (destinationBuffer != IntPtr.Zero)
                {
                    Marshal.FreeHGlobal(destinationBuffer);
                }

                if (routeBuffer != IntPtr.Zero)
                {
                    Marshal.FreeHGlobal(routeBuffer);
                }

                if (sourceBuffer != IntPtr.Zero)
                {
                    Marshal.FreeHGlobal(sourceBuffer);
                }
            }
        }

        private static IntPtr BuildSockaddrInet(IPAddress address)
        {
            IntPtr buffer = Marshal.AllocHGlobal(SockaddrInetSize);
            ZeroMemory(buffer, SockaddrInetSize);

            byte[] addressBytes = address.GetAddressBytes();
            if (address.AddressFamily == AddressFamily.InterNetwork)
            {
                Marshal.WriteInt16(buffer, 0, (short)AddressFamily.InterNetwork);
                Marshal.Copy(addressBytes, 0, new IntPtr(buffer.ToInt64() + 4), 4);
            }
            else
            {
                Marshal.WriteInt16(buffer, 0, (short)AddressFamily.InterNetworkV6);
                Marshal.Copy(addressBytes, 0, new IntPtr(buffer.ToInt64() + 8), 16);
            }

            return buffer;
        }

        private static void ZeroMemory(IntPtr buffer, int length)
        {
            byte[] zeros = new byte[length];
            Marshal.Copy(zeros, 0, buffer, length);
        }

        internal static string FindAdapterName(int interfaceIndex)
        {
            if (interfaceIndex <= 0)
            {
                return null;
            }

            NetworkInterface[] adapters = NetworkInterface.GetAllNetworkInterfaces();
            for (int i = 0; i < adapters.Length; i++)
            {
                try
                {
                    IPInterfaceProperties properties = adapters[i].GetIPProperties();
                    IPInterfaceProperties ipv4 = properties;
                    if (ipv4 != null)
                    {
                        try
                        {
                            IPv4InterfaceProperties v4 = properties.GetIPv4Properties();
                            if (v4 != null && v4.Index == interfaceIndex)
                            {
                                return adapters[i].Name;
                            }
                        }
                        catch (NetworkInformationException)
                        {
                        }
                    }

                    try
                    {
                        IPv6InterfaceProperties v6 = properties.GetIPv6Properties();
                        if (v6 != null && v6.Index == interfaceIndex)
                        {
                            return adapters[i].Name;
                        }
                    }
                    catch (NetworkInformationException)
                    {
                    }
                }
                catch (NetworkInformationException)
                {
                }
            }

            return "ifIndex " + interfaceIndex.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
