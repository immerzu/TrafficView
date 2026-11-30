using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Security.Principal;
using System.Xml;

namespace TrafficClassificationPrototype
{
    /// <summary>
    /// Erfasst den Kernel-Netzwerkverkehr ueber die Windows-Bordmittel logman und
    /// tracerpt. Ein eigener Echtzeit-Consumer wurde bewusst nicht implementiert:
    /// die ETW-Interop-Strukturen (EVENT_TRACE_LOGFILE) sind ohne Administratorrechte
    /// nicht testbar, und logman/tracerpt liefern dasselbe Ereignismodell.
    /// </summary>
    internal sealed class EtwCollector
    {
        private const string SessionName = "TrafficClassificationPrototype";
        private const string ProviderName = "Microsoft-Windows-Kernel-Network";
        private const string ProviderGuid = "{7DD42A49-5329-4832-8DFD-43D979153A88}";

        internal static bool IsAdministrator()
        {
            try
            {
                using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
                {
                    WindowsPrincipal principal = new WindowsPrincipal(identity);
                    return principal.IsInRole(WindowsBuiltInRole.Administrator);
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        internal sealed class CollectedEvent
        {
            public int EventId;
            public DateTime TimeStampUtc;
            public string Protocol;
            public IPAddress LocalAddress;
            public IPAddress RemoteAddress;
            public int LocalPort;
            public int RemotePort;
            public int Size;
            public bool IsUpload;
            public int ProcessId;
        }

        /// <summary>
        /// Startet eine Kernel-Netzwerksitzung, wartet die angegebene Dauer und beendet sie.
        /// Liefert den Pfad der XML-Auswertung oder null bei Fehlern.
        /// </summary>
        internal string Collect(int seconds, string workDirectory, out string error)
        {
            error = null;
            string etlPath = Path.Combine(workDirectory, "traffic.etl");
            string xmlPath = Path.Combine(workDirectory, "traffic.xml");

            try
            {
                DeleteIfExists(etlPath);
                DeleteIfExists(xmlPath);

                RunProcess("logman.exe", string.Format(
                    CultureInfo.InvariantCulture,
                    "start \"{0}\" -p {1} 0xFFFFFFFFFFFFFFFF 5 -o \"{2}\" -ets",
                    SessionName,
                    ProviderGuid,
                    etlPath));

                System.Threading.Thread.Sleep(Math.Max(1, seconds) * 1000);

                RunProcess("logman.exe", string.Format(CultureInfo.InvariantCulture, "stop \"{0}\" -ets", SessionName));

                RunProcess("tracerpt.exe", string.Format(
                    CultureInfo.InvariantCulture,
                    "\"{0}\" -of XML -o \"{1}\" -y",
                    etlPath,
                    xmlPath));

                if (!File.Exists(xmlPath))
                {
                    error = "tracerpt hat keine XML-Ausgabe erzeugt.";
                    return null;
                }

                return xmlPath;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                TryStopSession();
                return null;
            }
        }

        internal static void TryStopSession()
        {
            try
            {
                RunProcess("logman.exe", string.Format(CultureInfo.InvariantCulture, "stop \"{0}\" -ets", SessionName));
            }
            catch (Exception)
            {
            }
        }

        private static void RunProcess(string fileName, string arguments)
        {
            ProcessStartInfo startInfo = new ProcessStartInfo(fileName, arguments);
            startInfo.UseShellExecute = false;
            startInfo.CreateNoWindow = true;
            startInfo.RedirectStandardOutput = true;
            startInfo.RedirectStandardError = true;

            using (Process process = Process.Start(startInfo))
            {
                string standardOutput = process.StandardOutput.ReadToEnd();
                string standardError = process.StandardError.ReadToEnd();
                process.WaitForExit();

                if (process.ExitCode != 0)
                {
                    throw new InvalidOperationException(string.Format(
                        CultureInfo.InvariantCulture,
                        "{0} {1} ist mit Code {2} beendet: {3} {4}",
                        fileName,
                        arguments,
                        process.ExitCode,
                        standardOutput.Trim(),
                        standardError.Trim()));
                }
            }
        }

        /// <summary>
        /// Liest die tracerpt-XML. Beruecksichtigt werden die Ereignis-IDs 10/11 (IPv4)
        /// und 26/27 (IPv6); alle uebrigen Ereignisse (Connect, Disconnect, Retransmit,
        /// Fail, Copy) werden verworfen, damit Pakete nicht doppelt gezaehlt werden.
        /// </summary>
        internal static List<CollectedEvent> ParseTraceXml(string xmlPath)
        {
            List<CollectedEvent> events = new List<CollectedEvent>();
            XmlDocument document = new XmlDocument();
            document.Load(xmlPath);

            XmlNodeList nodes = document.SelectNodes("//*[local-name()='Event']");
            if (nodes == null)
            {
                return events;
            }

            for (int i = 0; i < nodes.Count; i++)
            {
                XmlElement element = nodes[i] as XmlElement;
                if (element == null)
                {
                    continue;
                }

                CollectedEvent collected = ParseEvent(element);
                if (collected != null)
                {
                    events.Add(collected);
                }
            }

            return events;
        }

        private static CollectedEvent ParseEvent(XmlElement element)
        {
            int eventId = ReadInt(element, "EventID", -1);
            if (eventId != 10 && eventId != 11 && eventId != 26 && eventId != 27)
            {
                return null;
            }

            string sizeText = ReadData(element, "size");
            string daddrText = ReadData(element, "daddr");
            string saddrText = ReadData(element, "saddr");
            string dportText = ReadData(element, "dport");
            string sportText = ReadData(element, "sport");

            int size;
            if (!int.TryParse(sizeText, NumberStyles.Integer, CultureInfo.InvariantCulture, out size) || size <= 0)
            {
                return null;
            }

            IPAddress daddr = ParseAddress(daddrText);
            IPAddress saddr = ParseAddress(saddrText);
            if (daddr == null || saddr == null)
            {
                return null;
            }

            bool isUpload = eventId == 10 || eventId == 26;
            return new CollectedEvent
            {
                EventId = eventId,
                TimeStampUtc = ReadTimeStamp(element),
                Protocol = eventId == 10 || eventId == 11 ? "TCP/UDP IPv4" : "TCP/UDP IPv6",
                LocalAddress = isUpload ? saddr : daddr,
                RemoteAddress = isUpload ? daddr : saddr,
                LocalPort = ReadIntText(isUpload ? sportText : dportText),
                RemotePort = ReadIntText(isUpload ? dportText : sportText),
                Size = size,
                IsUpload = isUpload,
                ProcessId = ReadDataInt(element, "PID")
            };
        }

        private static DateTime ReadTimeStamp(XmlElement element)
        {
            XmlNode node = element.SelectSingleNode(".//*[local-name()='TimeCreated']");
            if (node != null && node.Attributes != null)
            {
                XmlAttribute systemTime = node.Attributes["SystemTime"];
                if (systemTime != null)
                {
                    DateTime parsed;
                    if (DateTime.TryParse(systemTime.Value, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out parsed))
                    {
                        return parsed;
                    }
                }
            }

            return DateTime.UtcNow;
        }

        private static string ReadData(XmlElement element, string name)
        {
            XmlNode node = element.SelectSingleNode(".//*[local-name()='Data' and @Name='" + name + "']");
            return node != null ? node.InnerText.Trim() : null;
        }

        private static int ReadDataInt(XmlElement element, string name)
        {
            return ReadIntText(ReadData(element, name));
        }

        private static int ReadIntText(string text)
        {
            int value;
            return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value) ? value : 0;
        }

        private static int ReadInt(XmlElement element, string localName, int fallback)
        {
            XmlNode node = element.SelectSingleNode(".//*[local-name()='" + localName + "']");
            if (node == null)
            {
                return fallback;
            }

            int value;
            return int.TryParse(node.InnerText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value) ? value : fallback;
        }

        private static IPAddress ParseAddress(string text)
        {
            IPAddress address;
            return !string.IsNullOrWhiteSpace(text) && IPAddress.TryParse(text.Trim(), out address) ? address : null;
        }

        private static void DeleteIfExists(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (IOException)
            {
            }
        }
    }
}
