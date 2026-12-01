using System;
using System.Collections.Generic;
using System.Management;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace TrafficView.Capture
{
    /// <summary>
    /// Ermittelt physische Netzwerkadapter und deren lokale Subnetze.
    /// Wird regelmaessig neu aufgebaut, damit Adapter- und Routenaenderungen
    /// beruecksichtigt werden.
    /// </summary>
    internal sealed class NetworkState
    {
        internal sealed class LocalNetwork
        {
            public IPAddress Address;
            public int PrefixLength;
            public int InterfaceIndex;
            public string InterfaceName;
        }

        private sealed class PhysicalAdapter
        {
            public int Index;
            public string MacAddress;
            public string Name;
        }

        private sealed class NetworkRoute
        {
            public IPAddress Destination;
            public int PrefixLength;
            public IPAddress NextHop;
            public int InterfaceIndex;
        }

        private readonly object sync = new object();
        private HashSet<int> physicalIndexes = new HashSet<int>();
        private List<LocalNetwork> localNetworks = new List<LocalNetwork>();
        private List<NetworkRoute> routes = new List<NetworkRoute>();

        internal void Refresh()
        {
            List<PhysicalAdapter> physical = QueryPhysicalAdapters();
            HashSet<int> indexes = new HashSet<int>();
            Dictionary<string, int> indexByMac = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, int> indexByName = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (PhysicalAdapter adapter in physical)
            {
                indexes.Add(adapter.Index);
                if (!string.IsNullOrEmpty(adapter.MacAddress))
                {
                    indexByMac[adapter.MacAddress] = adapter.Index;
                }

                if (!string.IsNullOrEmpty(adapter.Name))
                {
                    indexByName[adapter.Name] = adapter.Index;
                }
            }

            List<LocalNetwork> networks = new List<LocalNetwork>();
            NetworkInterface[] interfaces = NetworkInterface.GetAllNetworkInterfaces();
            for (int i = 0; i < interfaces.Length; i++)
            {
                NetworkInterface adapter = interfaces[i];
                if (adapter.OperationalStatus != OperationalStatus.Up ||
                    adapter.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                    adapter.NetworkInterfaceType == NetworkInterfaceType.Tunnel)
                {
                    continue;
                }

                int interfaceIndex = ResolveInterfaceIndex(adapter, indexByMac, indexByName);
                if (!indexes.Contains(interfaceIndex))
                {
                    continue;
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

                foreach (UnicastIPAddressInformation unicast in properties.UnicastAddresses)
                {
                    if (unicast.Address.AddressFamily != AddressFamily.InterNetwork &&
                        unicast.Address.AddressFamily != AddressFamily.InterNetworkV6)
                    {
                        continue;
                    }

                    networks.Add(new LocalNetwork
                    {
                        Address = unicast.Address,
                        PrefixLength = unicast.PrefixLength,
                        InterfaceIndex = interfaceIndex,
                        InterfaceName = adapter.Name
                    });
                }
            }

            List<NetworkRoute> currentRoutes = QueryRoutes();
            lock (this.sync)
            {
                this.physicalIndexes = indexes;
                this.localNetworks = networks;
                this.routes = currentRoutes;
            }
        }

        internal bool IsPhysical(int interfaceIndex)
        {
            lock (this.sync)
            {
                // Never fall back to virtual interfaces: that would count VPN payload
                // in addition to the physical encrypted envelope.
                return this.physicalIndexes.Contains(interfaceIndex);
            }
        }

        internal bool HasPhysicalAdapter
        {
            get { lock (this.sync) { return this.localNetworks.Count > 0; } }
        }

        internal bool IsLocalDestination(IPAddress remote, LocalNetwork local)
        {
            if (IsLocalScope(remote) || IsInSameSubnet(local.Address, remote, local.PrefixLength))
            {
                return true;
            }

            lock (this.sync)
            {
                // Scope is evaluated on the *captured physical interface*, not on
                // the current VPN default route. Public on-link LANs are local too.
                foreach (NetworkRoute route in this.routes)
                {
                    if (route.InterfaceIndex != local.InterfaceIndex ||
                        route.Destination.AddressFamily != remote.AddressFamily)
                    {
                        continue;
                    }

                    if (remote.Equals(route.NextHop)) { return true; }
                    if (route.PrefixLength > 0 &&
                        (route.NextHop.Equals(IPAddress.Any) || route.NextHop.Equals(IPAddress.IPv6Any)) &&
                        IsInSameSubnet(route.Destination, remote, route.PrefixLength))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        internal LocalNetwork FindLocal(IPAddress address)
        {
            lock (this.sync)
            {
                for (int i = 0; i < this.localNetworks.Count; i++)
                {
                    if (this.localNetworks[i].Address.Equals(address))
                    {
                        return this.localNetworks[i];
                    }
                }
            }

            return null;
        }

        internal List<string> Describe()
        {
            List<string> lines = new List<string>();
            lock (this.sync)
            {
                foreach (int index in this.physicalIndexes)
                {
                    lines.Add("ifIndex " + index);
                }

                foreach (LocalNetwork network in this.localNetworks)
                {
                    lines.Add(network.Address + "/" + network.PrefixLength + " " + network.InterfaceName);
                }
            }

            return lines;
        }

        internal static bool IsInSameSubnet(IPAddress left, IPAddress right, int prefixLength)
        {
            if (left == null || right == null || left.AddressFamily != right.AddressFamily)
            {
                return false;
            }

            byte[] leftBytes = left.GetAddressBytes();
            byte[] rightBytes = right.GetAddressBytes();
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

            if (fullBytes >= leftBytes.Length || fullBytes >= rightBytes.Length)
            {
                return true;
            }

            int mask = (0xFF << (8 - remainingBits)) & 0xFF;
            return (leftBytes[fullBytes] & mask) == (rightBytes[fullBytes] & mask);
        }

        internal static bool IsLocalScope(IPAddress address)
        {
            if (address == null)
            {
                return false;
            }

            if (address.AddressFamily == AddressFamily.InterNetwork)
            {
                if (address.ToString() == "255.255.255.255")
                {
                    return true;
                }

                byte[] bytes = address.GetAddressBytes();
                return (bytes[0] & 0xF0) == 0xE0;
            }

            if (address.AddressFamily == AddressFamily.InterNetworkV6)
            {
                return address.IsIPv6LinkLocal || address.IsIPv6Multicast;
            }

            return false;
        }

        private static int ResolveInterfaceIndex(
            NetworkInterface adapter,
            Dictionary<string, int> indexByMac,
            Dictionary<string, int> indexByName)
        {
            try
            {
                IPInterfaceProperties properties = adapter.GetIPProperties();
                IPv4InterfaceProperties ipv4 = properties.GetIPv4Properties();
                if (ipv4 != null) { return ipv4.Index; }
                IPv6InterfaceProperties ipv6 = properties.GetIPv6Properties();
                if (ipv6 != null) { return ipv6.Index; }
            }
            catch (NetworkInformationException) { }
            string mac = FormatMacAddress(adapter.GetPhysicalAddress());
            int index;
            if (!string.IsNullOrEmpty(mac) && indexByMac.TryGetValue(mac, out index))
            {
                return index;
            }

            if (indexByName.TryGetValue(adapter.Name, out index))
            {
                return index;
            }

            return -1;
        }

        private static string FormatMacAddress(PhysicalAddress address)
        {
            if (address == null || address.Equals(PhysicalAddress.None))
            {
                return null;
            }

            byte[] bytes = address.GetAddressBytes();
            if (bytes == null || bytes.Length == 0)
            {
                return null;
            }

            return BitConverter.ToString(bytes).Replace('-', ':');
        }

        private static List<PhysicalAdapter> QueryPhysicalAdapters()
        {
            List<PhysicalAdapter> adapters = new List<PhysicalAdapter>();
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    "root\\StandardCimv2",
                    "SELECT InterfaceIndex, Name FROM MSFT_NetAdapter WHERE HardwareInterface = TRUE AND InterfaceOperationalStatus = 1"))
                {
                    foreach (ManagementObject adapter in searcher.Get())
                    {
                        object indexValue = adapter["InterfaceIndex"];
                        if (indexValue == null)
                        {
                            continue;
                        }

                        PhysicalAdapter entry = new PhysicalAdapter();
                        entry.Index = Convert.ToInt32(indexValue);
                        entry.Name = adapter["Name"] as string;
                        adapters.Add(entry);
                    }
                }
            }
            catch (Exception)
            {
                // No unsafe fallback to VPN/virtual adapters on discovery failure.
            }

            return adapters;
        }

        private static List<NetworkRoute> QueryRoutes()
        {
            List<NetworkRoute> result = new List<NetworkRoute>();
            using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                "root\\StandardCimv2", "SELECT DestinationPrefix, NextHop, InterfaceIndex FROM MSFT_NetRoute"))
            {
                foreach (ManagementObject row in searcher.Get())
                {
                    string[] prefix = Convert.ToString(row["DestinationPrefix"]).Split('/');
                    IPAddress destination, nextHop;
                    int length;
                    if (prefix.Length == 2 && IPAddress.TryParse(prefix[0], out destination) &&
                        int.TryParse(prefix[1], out length) &&
                        IPAddress.TryParse(Convert.ToString(row["NextHop"]), out nextHop))
                    {
                        result.Add(new NetworkRoute { Destination = destination, PrefixLength = length,
                            NextHop = nextHop, InterfaceIndex = Convert.ToInt32(row["InterfaceIndex"]) });
                    }
                }
            }
            return result;
        }
    }
}
