using System;
using System.Collections;
using System.Collections.Generic;
using System.Net;
using System.Reflection;
using System.Threading;

namespace TrafficView.Capture
{
    internal static class CaptureTests
    {
        private static void Assert(bool condition, string message)
        {
            if (!condition) { throw new Exception(message); }
        }

        private static void Set(object target, string name, object value)
        {
            target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
        }

        private static NetworkState State()
        {
            NetworkState state = new NetworkState();
            Set(state, "physicalIndexes", new HashSet<int>(new int[] { 42 }));
            Set(state, "localNetworks", new List<NetworkState.LocalNetwork> {
                new NetworkState.LocalNetwork { Address = IPAddress.Parse("10.1.1.2"), PrefixLength = 24, InterfaceIndex = 42 },
                new NetworkState.LocalNetwork { Address = IPAddress.Parse("2001:db8:1::2"), PrefixLength = 64, InterfaceIndex = 42 }
            });
            return state;
        }

        private static byte[] Frame(string source, string destination)
        {
            byte[] frame = new byte[142];
            frame[12] = 8; frame[13] = 0;
            frame[14] = 0x45; frame[16] = 0; frame[17] = 128;
            Array.Copy(IPAddress.Parse(source).GetAddressBytes(), 0, frame, 26, 4);
            Array.Copy(IPAddress.Parse(destination).GetAddressBytes(), 0, frame, 30, 4);
            return frame;
        }

        private static byte[] Wireless(bool retry)
        {
            byte[] ethernet = Frame("10.1.1.2", "203.0.113.5");
            byte[] wireless = new byte[24 + 8 + ethernet.Length - 14];
            wireless[0] = 8; wireless[1] = retry ? (byte)9 : (byte)1;
            for (int i = 10; i < 16; i++) { wireless[i] = (byte)i; }
            wireless[22] = 16;
            wireless[24] = 0xAA; wireless[25] = 0xAA; wireless[26] = 3;
            wireless[30] = 8;
            Array.Copy(ethernet, 14, wireless, 32, ethernet.Length - 14);
            return wireless;
        }

        private static byte[] FrameV6(string source, string destination)
        {
            byte[] frame = new byte[154];
            frame[12] = 0x86; frame[13] = 0xDD;
            frame[14] = 0x60; frame[19] = 100; frame[20] = 17; frame[21] = 64;
            Array.Copy(IPAddress.Parse(source).GetAddressBytes(), 0, frame, 22, 16);
            Array.Copy(IPAddress.Parse(destination).GetAddressBytes(), 0, frame, 38, 16);
            return frame;
        }

        private static void Send(NdisTrafficCounter counter, int index, byte[] frame, DateTime localDate)
        {
            counter.HandlePacketEvent(index, 0x1C0000001UL, frame, localDate);
        }

        public static int Main()
        {
            try
            {
                NetworkState state = State();
                NdisTrafficCounter counter = new NdisTrafficCounter(state);
                DateTime before = new DateTime(2026, 11, 30, 23, 59, 59, DateTimeKind.Local);
                DateTime after = before.AddSeconds(1);
                byte[] internetUp = Frame("10.1.1.2", "203.0.113.5");
                byte[] internetDown = Frame("203.0.113.5", "10.1.1.2");
                Send(counter, 42, internetUp, before);
                Send(counter, 42, internetDown, after);
                Send(counter, 99, internetUp, after); // Virtual VPN payload must never count.
                Send(counter, 42, Frame("10.1.1.2", "10.1.1.20"), after);
                Send(counter, 42, Frame("10.1.1.2", "224.0.0.251"), after);
                Assert(counter.InternetUploadBytes == 142 && counter.InternetDownloadBytes == 142,
                    "Physical upload/download or local/VPN exclusion failed.");
                Dictionary<DateTime, long[]> days = counter.GetInternetDays();
                Assert(days.Count == 2 && days[before.Date][1] == 142 && days[after.Date][0] == 142 &&
                    days[before.Date][0] == 0 && days[after.Date][1] == 0, "Packet date/month assignment failed.");
                days[after.Date][0] = 9999;
                Assert(counter.GetInternetDays()[after.Date][0] == 142, "Snapshot aliases mutable counters.");

                NetworkState empty = new NetworkState();
                Assert(!empty.IsPhysical(99), "Empty adapter discovery includes virtual adapters.");
                Type routeType = typeof(NetworkState).GetNestedType("NetworkRoute", BindingFlags.NonPublic);
                object route = Activator.CreateInstance(routeType, true);
                routeType.GetField("Destination").SetValue(route, IPAddress.Parse("203.0.113.0"));
                routeType.GetField("PrefixLength").SetValue(route, 24);
                routeType.GetField("NextHop").SetValue(route, IPAddress.Any);
                routeType.GetField("InterfaceIndex").SetValue(route, 42);
                IList routes = (IList)typeof(NetworkState).GetField("routes", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(state);
                routes.Add(route);
                Send(counter, 42, internetUp, after);
                Assert(counter.InternetUploadBytes == 142, "Public on-link LAN was billed as Internet.");
                routes.Clear();

                NdisTrafficCounter ipv6Counter = new NdisTrafficCounter(state);
                byte[] ipv6Up = FrameV6("2001:db8:1::2", "2001:db8:2::99");
                byte[] ipv6Down = FrameV6("2001:db8:2::99", "2001:db8:1::2");
                Send(ipv6Counter, 42, ipv6Up, before);
                Send(ipv6Counter, 42, ipv6Down, after);
                Send(ipv6Counter, 99, ipv6Up, after);
                Send(ipv6Counter, 99, ipv6Down, after);
                Send(ipv6Counter, 42, FrameV6("2001:db8:1::2", "2001:db8:1::20"), after);
                Send(ipv6Counter, 42, FrameV6("2001:db8:1::2", "fe80::1"), after);
                Send(ipv6Counter, 42, FrameV6("fe80::1", "2001:db8:1::2"), after);
                Send(ipv6Counter, 42, FrameV6("2001:db8:1::2", "ff02::1"), after);
                Send(ipv6Counter, 42, FrameV6("2001:db8:1::2", "::1"), after);
                Assert(ipv6Counter.InternetUploadBytes == 154 && ipv6Counter.InternetDownloadBytes == 154,
                    "IPv6 physical upload/download or local/link-local/multicast/loopback/VPN exclusion failed.");
                Dictionary<DateTime, long[]> ipv6Days = ipv6Counter.GetInternetDays();
                Assert(ipv6Days[before.Date][1] == 154 && ipv6Days[after.Date][0] == 154,
                    "IPv6 packet-date assignment failed.");
                object ipv6Route = Activator.CreateInstance(routeType, true);
                routeType.GetField("Destination").SetValue(ipv6Route, IPAddress.Parse("2001:db8:2::"));
                routeType.GetField("PrefixLength").SetValue(ipv6Route, 64);
                routeType.GetField("NextHop").SetValue(ipv6Route, IPAddress.IPv6Any);
                routeType.GetField("InterfaceIndex").SetValue(ipv6Route, 42);
                routes.Add(ipv6Route);
                Send(ipv6Counter, 42, ipv6Up, after);
                Send(ipv6Counter, 42, ipv6Down, after);
                Assert(ipv6Counter.InternetUploadBytes == 154 && ipv6Counter.InternetDownloadBytes == 154,
                    "Public-scope IPv6 on-link LAN was billed as Internet.");
                routes.Clear();

                NdisTrafficCounter wirelessCounter = new NdisTrafficCounter(state);
                byte[] original = Wireless(false);
                wirelessCounter.HandlePacketEvent(42, 0x1C0010000UL, original, after);
                wirelessCounter.HandlePacketEvent(42, 0x1C0010000UL, Wireless(true), after);
                Assert(wirelessCounter.InternetUploadBytes == original.Length && wirelessCounter.DuplicatePackets == 1,
                    "WLAN retry was double counted.");
                byte[] distinct = Wireless(true);
                distinct[distinct.Length - 1] = 123;
                wirelessCounter.HandlePacketEvent(42, 0x1C0010000UL, distinct, after);
                Assert(wirelessCounter.InternetUploadBytes == original.Length * 2 &&
                    wirelessCounter.DistinctRetryPackets == 1,
                    "Distinct packet after WLAN sequence reuse was discarded as retry.");
                byte[] qosOriginal = new byte[original.Length + 2];
                Array.Copy(original, 0, qosOriginal, 0, 24);
                qosOriginal[0] = 0x88;
                qosOriginal[24] = 1;
                Array.Copy(original, 24, qosOriginal, 26, original.Length - 24);
                wirelessCounter.HandlePacketEvent(42, 0x1C0010000UL, qosOriginal, after);
                byte[] qosRetryOtherTid = (byte[])qosOriginal.Clone();
                qosRetryOtherTid[1] |= 8;
                qosRetryOtherTid[24] = 2;
                wirelessCounter.HandlePacketEvent(42, 0x1C0010000UL, qosRetryOtherTid, after);
                Assert(wirelessCounter.InternetUploadBytes == original.Length * 2 + qosOriginal.Length * 2,
                    "Independent QoS traffic identifiers shared a retry sequence space.");
                Thread reset = new Thread(delegate() { for (int i = 0; i < 10000; i++) { wirelessCounter.ResetDedupeWindow(); } });
                reset.Start();
                for (int i = 0; i < 10000; i++) { wirelessCounter.HandlePacketEvent(42, 0x1C0010000UL, original, after); }
                reset.Join();
                Console.WriteLine("Capture unit tests: IPv4/IPv6 physical/VPN/local exclusion, packet dates, public on-link routes, WLAN retry/QoS/concurrency passed.");
                return 0;
            }
            catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
        }
    }
}
