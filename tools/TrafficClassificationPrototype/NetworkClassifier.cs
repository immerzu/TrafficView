using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;

namespace TrafficClassificationPrototype
{
    internal enum TrafficScope
    {
        Loopback,
        Intranet,
        Internet,
        Unknown
    }

    /// <summary>
    /// Lokale Netze und Routing. Eine private Zieladresse allein gilt nicht als
    /// Intranet-Nachweis: entscheidend ist, ob das Ziel im eigenen Subnetz liegt
    /// oder ueber eine lokale (OnLink-)Route erreichbar ist.
    /// </summary>
    internal sealed class NetworkClassifier
    {
        private readonly List<LocalNetwork> localNetworks = new List<LocalNetwork>();
        private readonly List<string> vpnInterfaceNames = new List<string>();

        internal sealed class LocalNetwork
        {
            public IPAddress Address;
            public int PrefixLength;
            public string InterfaceName;
            public int InterfaceIndex;
            public bool IsVpn;
        }

        internal NetworkClassifier()
        {
            Reload();
        }

        internal void Reload()
        {
            this.localNetworks.Clear();
            this.vpnInterfaceNames.Clear();

            NetworkInterface[] interfaces = NetworkInterface.GetAllNetworkInterfaces();
            for (int i = 0; i < interfaces.Length; i++)
            {
                NetworkInterface adapter = interfaces[i];
                if (adapter.OperationalStatus != OperationalStatus.Up ||
                    adapter.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                {
                    continue;
                }

                bool isVpn = IsVpnAdapter(adapter);
                if (isVpn)
                {
                    this.vpnInterfaceNames.Add(adapter.Name);
                }

                IPInterfaceProperties properties;
                try
                {
                    properties = adapter.GetIPProperties();
                }
                catch (NetworkInformationException)
                {
                    continue;
                }

                int interfaceIndex = GetInterfaceIndex(properties);
                foreach (UnicastIPAddressInformation unicast in properties.UnicastAddresses)
                {
                    if (unicast.Address.AddressFamily != AddressFamily.InterNetwork &&
                        unicast.Address.AddressFamily != AddressFamily.InterNetworkV6)
                    {
                        continue;
                    }

                    this.localNetworks.Add(new LocalNetwork
                    {
                        Address = unicast.Address,
                        PrefixLength = unicast.PrefixLength,
                        InterfaceName = adapter.Name,
                        InterfaceIndex = interfaceIndex,
                        IsVpn = isVpn
                    });
                }
            }
        }

        /// <summary>
        /// Klassifiziert ein Ziel. Loopback wird getrennt gefuehrt, weil es den PC
        /// nicht verlaesst. Private Adressen ausserhalb des eigenen Subnetzes sind
        /// "Unknown", nicht Intranet.
        /// </summary>
        internal TrafficScope Classify(IPAddress destination, out string detail)
        {
            detail = string.Empty;
            if (destination == null)
            {
                detail = "keine Zieladresse";
                return TrafficScope.Unknown;
            }

            if (IPAddress.IsLoopback(destination))
            {
                detail = "Loopback";
                return TrafficScope.Loopback;
            }

            if (destination.AddressFamily == AddressFamily.InterNetwork)
            {
                byte[] bytes = destination.GetAddressBytes();
                if (bytes[0] == 255 && bytes[1] == 255 && bytes[2] == 255 && bytes[3] == 255)
                {
                    detail = "Broadcast 255.255.255.255";
                    return TrafficScope.Intranet;
                }

                if (bytes[0] >= 224 && bytes[0] <= 239)
                {
                    detail = "Multicast (IPv4)";
                    return TrafficScope.Unknown;
                }
            }
            else if (destination.AddressFamily == AddressFamily.InterNetworkV6)
            {
                if (destination.IsIPv6Multicast)
                {
                    detail = "Multicast (IPv6)";
                    return TrafficScope.Unknown;
                }

                if (destination.IsIPv6LinkLocal)
                {
                    detail = "Link-Local (IPv6)";
                    return TrafficScope.Intranet;
                }
            }

            for (int i = 0; i < this.localNetworks.Count; i++)
            {
                LocalNetwork network = this.localNetworks[i];
                if (network.Address.AddressFamily != destination.AddressFamily)
                {
                    continue;
                }

                if (IsInSameSubnet(network.Address, destination, network.PrefixLength))
                {
                    detail = "eigenes Subnetz " + network.Address + "/" + network.PrefixLength.ToString(CultureInfo.InvariantCulture) +
                        " ueber " + network.InterfaceName + (network.IsVpn ? " (VPN)" : string.Empty);
                    return TrafficScope.Intranet;
                }
            }

            // Private Adresse, aber nicht im eigenen Subnetz: kein Intranet-Nachweis.
            // Fuehrt die Route durch den VPN-Tunnel, ist das tatsaechliche Ziel unbekannt.
            // Private Adresse, aber nicht im eigenen Subnetz: kein Intranet-Nachweis.
            // Verlaesst der Verkehr ueber VPN das Heimnetz, ist er Internet.
            if (IsPrivateAddress(destination))
            {
                if (IsVpnRoute(destination))
                {
                    detail = "private Adresse ueber VPN -> Internet (Ziel im Tunnel unbekannt)";
                    return TrafficScope.Internet;
                }

                detail = "private Adresse ausserhalb der eigenen Subnetze";
                return TrafficScope.Unknown;
            }

            // Externe Adresse: VPN-Verkehr verlaesst das Heimnetz und ist Internet.
            if (IsVpnRoute(destination))
            {
                detail = "Route ueber VPN -> Internet (Ziel im Tunnel unbekannt)";
                return TrafficScope.Internet;
            }

            string routeDetail;
            if (TryDescribeRoute(destination, out routeDetail))
            {
                detail = routeDetail;
                return TrafficScope.Internet;
            }

            detail = "keine Route ermittelbar";
            return TrafficScope.Unknown;
        }

        /// <summary>
        /// Liefert das erste aktive IPv4-Subnetz (bevorzugt ohne VPN) fuer den Selbsttest.
        /// </summary>
        internal LocalNetwork GetPrimaryLocalNetwork()
        {
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < this.localNetworks.Count; i++)
                {
                    LocalNetwork network = this.localNetworks[i];
                    if (network.Address.AddressFamily != AddressFamily.InterNetwork)
                    {
                        continue;
                    }

                    if (pass == 0 && network.IsVpn)
                    {
                        continue;
                    }

                    if (network.PrefixLength > 0 && network.PrefixLength < 31)
                    {
                        return network;
                    }
                }
            }

            return null;
        }

        /// <summary>
        /// Prueft, ob die Adresse eine lokale Unicast-Adresse dieses PCs ist. Damit
        /// laesst sich die Remote-Seite eines Ereignisses unabhaengig von der
        /// Event-Richtung bestimmen.
        /// </summary>
        /// <summary>
        /// Adresse eines VPN-Tunneladapters (TUN). Innere Pakete tragen diese Adresse.
        /// </summary>
        internal bool IsTunnelAddress(IPAddress address)
        {
            if (address == null)
            {
                return false;
            }

            for (int i = 0; i < this.localNetworks.Count; i++)
            {
                LocalNetwork network = this.localNetworks[i];
                if (network.IsVpn && network.Address.AddressFamily == address.AddressFamily && network.Address.Equals(address))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Adresse eines physischen Adapters (nicht VPN, nicht Loopback).
        /// </summary>
        internal bool IsPhysicalAddress(IPAddress address)
        {
            if (address == null || IPAddress.IsLoopback(address))
            {
                return false;
            }

            for (int i = 0; i < this.localNetworks.Count; i++)
            {
                LocalNetwork network = this.localNetworks[i];
                if (!network.IsVpn && network.Address.AddressFamily == address.AddressFamily && network.Address.Equals(address))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// True, wenn der Internetverkehr ueber den VPN-Tunnel laeuft (Full-Tunnel).
        /// </summary>
        internal bool IsFullTunnelActive()
        {
            return this.IsVpnRoute(IPAddress.Parse("8.8.8.8"));
        }

        internal bool IsLocalAddress(IPAddress address)
        {
            if (address == null)
            {
                return false;
            }

            if (IPAddress.IsLoopback(address))
            {
                return true;
            }

            for (int i = 0; i < this.localNetworks.Count; i++)
            {
                IPAddress local = this.localNetworks[i].Address;
                if (local.AddressFamily == address.AddressFamily && local.Equals(address))
                {
                    return true;
                }
            }

            return false;
        }

        internal bool IsVpnRoute(IPAddress destination)
        {
            string detail;
            string routeInterface;
            if (TryGetRouteInterface(destination, out routeInterface, out detail))
            {
                return this.vpnInterfaceNames.Contains(routeInterface);
            }

            return false;
        }

        private bool TryDescribeRoute(IPAddress destination, out string detail)
        {
            string interfaceName;
            string routeDetail;
            bool found = TryGetRouteInterface(destination, out interfaceName, out routeDetail);
            detail = found ? routeDetail : string.Empty;
            return found;
        }

        /// <summary>
        /// Fragt die beste Route ueber GetBestRoute2 ab. Der Aufruf braucht keine
        /// Administratorrechte.
        /// </summary>
        private static bool TryGetRouteInterface(IPAddress destination, out string interfaceName, out string detail)
        {
            interfaceName = null;
            detail = string.Empty;

            try
            {
                int interfaceIndex;
                string adapterName;
                if (!NativeRouting.TryGetBestRouteInterface(destination, out interfaceIndex, out adapterName))
                {
                    return false;
                }

                interfaceName = adapterName;
                detail = "Route ueber " + adapterName + " (ifIndex " + interfaceIndex.ToString(CultureInfo.InvariantCulture) + ")";
                return true;
            }
            catch (Exception ex)
            {
                detail = "Routenfrage fehlgeschlagen: " + ex.GetType().Name;
                return false;
            }
        }

        internal static bool IsPrivateAddress(IPAddress address)
        {
            if (address == null)
            {
                return false;
            }

            if (address.AddressFamily == AddressFamily.InterNetwork)
            {
                byte[] b = address.GetAddressBytes();
                if (b[0] == 10)
                {
                    return true;
                }

                if (b[0] == 172 && b[1] >= 16 && b[1] <= 31)
                {
                    return true;
                }

                if (b[0] == 192 && b[1] == 168)
                {
                    return true;
                }

                if (b[0] == 169 && b[1] == 254)
                {
                    return true;
                }

                return false;
            }

            if (address.AddressFamily == AddressFamily.InterNetworkV6)
            {
                return address.IsIPv6LinkLocal || IsUniqueLocalIpv6(address);
            }

            return false;
        }

        private static bool IsUniqueLocalIpv6(IPAddress address)
        {
            byte[] b = address.GetAddressBytes();
            return b.Length == 16 && (b[0] & 0xFE) == 0xFC;
        }

        internal static bool IsInSameSubnet(IPAddress left, IPAddress right, int prefixLength)
        {
            if (left == null || right == null || left.AddressFamily != right.AddressFamily)
            {
                return false;
            }

            byte[] leftBytes = left.GetAddressBytes();
            byte[] rightBytes = right.GetAddressBytes();
            if (leftBytes.Length != rightBytes.Length)
            {
                return false;
            }

            int fullBytes = prefixLength / 8;
            int remainingBits = prefixLength % 8;
            for (int i = 0; i < fullBytes && i < leftBytes.Length; i++)
            {
                if (leftBytes[i] != rightBytes[i])
                {
                    return false;
                }
            }

            if (remainingBits == 0)
            {
                return true;
            }

            int mask = (0xFF << (8 - remainingBits)) & 0xFF;
            return (leftBytes[fullBytes] & mask) == (rightBytes[fullBytes] & mask);
        }

        private static bool IsVpnAdapter(NetworkInterface adapter)
        {
            string text = (adapter.Name + " " + adapter.Description).ToLowerInvariant();
            return text.Contains("vpn") ||
                text.Contains("mullvad") ||
                text.Contains("wireguard") ||
                text.Contains("openvpn") ||
                text.Contains("tap-windows") ||
                text.Contains("tap adapter") ||
                text.Contains("tunnel");
        }

        internal static int GetInterfaceIndex(IPInterfaceProperties properties)
        {
            try
            {
                return properties.GetIPv4Properties() != null
                    ? properties.GetIPv4Properties().Index
                    : 0;
            }
            catch (NetworkInformationException)
            {
                return 0;
            }
        }

        internal string DescribeLocalNetworks()
        {
            StringBuilder builder = new StringBuilder();
            for (int i = 0; i < this.localNetworks.Count; i++)
            {
                LocalNetwork network = this.localNetworks[i];
                builder.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "  {0}/{1}  {2}{3}",
                    network.Address,
                    network.PrefixLength,
                    network.InterfaceName,
                    network.IsVpn ? "  [VPN]" : string.Empty));
            }

            return builder.ToString();
        }
    }
}

