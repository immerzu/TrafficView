using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Threading;

namespace TrafficView.Capture
{
    /// <summary>
    /// Administrator-Erfassungsprozess fuer TrafficView.
    /// Sendet jede Sekunde vier kumulierte Byte-Zaehler ueber eine lokale Named Pipe.
    /// Protokoll (zeilenweise):
    ///   READY
    ///   S;intranetDown;intranetUp;internetDown;internetUp;eventsLost;eventCount;epochMs
    ///   ERROR;meldung
    ///   STOP
    /// </summary>
    internal static class CaptureProgram
    {
        private static int Main(string[] args)
        {
            string pipeName = ReadArgument(args, "--pipe");
            int parentPid = ReadInt(args, "--parent", -1);

            if (string.IsNullOrWhiteSpace(pipeName))
            {
                return 4;
            }

            NamedPipeClientStream pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
            try
            {
                pipe.Connect(10000);
            }
            catch (Exception)
            {
                return 3;
            }

            StreamWriter writer = new StreamWriter(pipe);
            writer.AutoFlush = true;

            NetworkState networkState = new NetworkState();
            System.Net.IPAddress verificationPeer;
            System.Net.IPAddress.TryParse(ReadArgument(args, "--verify-peer"), out verificationPeer);
            NdisTrafficCounter counter = new NdisTrafficCounter(networkState, verificationPeer);

            string sessionName = "TrafficViewCapture-" + Process.GetCurrentProcess().Id;
            NdisCaptureSession session;
            try
            {
                networkState.Refresh();
                session = new NdisCaptureSession(counter, sessionName);
            }
            catch (Exception ex)
            {
                TryWrite(writer, "ERROR;" + ex.Message.Replace('\r', ' ').Replace('\n', ' '));
                return 2;
            }

            TryWrite(writer, "READY");
            ManualResetEvent stopSignal = new ManualResetEvent(false);
            Thread commandThread = new Thread(delegate()
            {
                try { new StreamReader(pipe).ReadLine(); } catch (Exception) { }
                stopSignal.Set();
            });
            commandThread.IsBackground = true;
            commandThread.Start();

            bool parentAlive = parentPid > 0;
            DateTime lastRefresh = DateTime.UtcNow;
            Stopwatch stopwatch = Stopwatch.StartNew();

            while (true)
            {
                bool stopping = stopSignal.WaitOne(1000);
                if (stopping) { session.Stop(); }

                counter.ResetDedupeWindow();

                if (session.ProcessingError != null)
                {
                    TryWrite(writer, "ERROR;Paketverarbeitung ausgefallen: " + session.ProcessingError.Replace('\r', ' ').Replace('\n', ' '));
                    break;
                }

                if (!stopping && (DateTime.UtcNow - lastRefresh).TotalSeconds >= 5)
                {
                    try
                    {
                        networkState.Refresh();
                        lastRefresh = DateTime.UtcNow;
                    }
                    catch (Exception ex)
                    {
                        TryWrite(writer, "ERROR;Netzwerkerkennung ausgefallen: " + ex.Message.Replace('\r', ' ').Replace('\n', ' '));
                        break;
                    }
                }

                if (parentAlive && !IsProcessAlive(parentPid))
                {
                    parentAlive = false;
                    break;
                }

                try
                {
                    foreach (System.Collections.Generic.KeyValuePair<DateTime, long[]> day in counter.GetInternetDays())
                    {
                        writer.WriteLine(string.Format(CultureInfo.InvariantCulture, "D;{0:yyyy-MM-dd};{1};{2}",
                            day.Key, day.Value[0], day.Value[1]));
                    }
                    if (verificationPeer != null)
                    {
                        writer.WriteLine(string.Format(CultureInfo.InvariantCulture, "R;{0};{1};{2}",
                            counter.DuplicatePackets, counter.DuplicateBytes, counter.DistinctRetryPackets));
                        writer.WriteLine(string.Format(CultureInfo.InvariantCulture, "P;{0};{1};{2};{3}",
                            counter.PeerLocalDownload, counter.PeerLocalUpload,
                            counter.PeerInternetDownload, counter.PeerInternetUpload));
                    }
                    writer.WriteLine(string.Format(CultureInfo.InvariantCulture, "H;{0};{1};{2};{3};{4}",
                        counter.TotalPackets, counter.UnknownPackets, counter.OversizedFragments,
                        session.PayloadErrors, networkState.HasPhysicalAdapter ? 1 : 0));
                    string line = string.Format(
                        CultureInfo.InvariantCulture,
                        "S;{0};{1};{2};{3};{4};{5};{6}",
                        counter.IntranetDownloadBytes,
                        counter.IntranetUploadBytes,
                        counter.InternetDownloadBytes,
                        counter.InternetUploadBytes,
                        session.EventsLost,
                        session.EventCount,
                        (long)stopwatch.ElapsedMilliseconds);
                    writer.WriteLine(line);
                    if (stopping) { break; }
                }
                catch (IOException)
                {
                    break;
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
            }

            session.Dispose();
            TryWrite(writer, "STOP");
            try
            {
                writer.Dispose();
            }
            catch (Exception)
            {
            }

            try
            {
                pipe.Dispose();
            }
            catch (Exception)
            {
            }

            return 0;
        }

        private static bool IsProcessAlive(int pid)
        {
            try
            {
                Process process = Process.GetProcessById(pid);
                return !process.HasExited;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static void TryWrite(StreamWriter writer, string line)
        {
            try
            {
                writer.WriteLine(line);
            }
            catch (Exception)
            {
            }
        }

        private static int ReadInt(string[] args, string name, int fallback)
        {
            string value = ReadArgument(args, name);
            int parsed;
            if (value != null && int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
            {
                return parsed;
            }

            return fallback;
        }

        private static string ReadArgument(string[] args, string name)
        {
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                {
                    return args[i + 1];
                }
            }

            return null;
        }
    }
}
