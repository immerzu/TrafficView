using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Threading;

namespace TrafficView
{
    internal enum TrafficClassificationState
    {
        Disabled,
        Starting,
        Running,
        Failed
    }

    internal sealed class TrafficClassificationSnapshot
    {
        internal long IntranetDownloadBytes;
        internal long IntranetUploadBytes;
        internal long InternetDownloadBytes;
        internal long InternetUploadBytes;
        internal int EventsLost;
        internal long HelperEventCount;
        internal long HelperUptimeMilliseconds;
        internal DateTime ReceivedUtc;
    }

    /// <summary>
    /// Steuert den separaten Administrator-Erfassungsprozess und liest dessen
    /// Zaehlerstaende ueber eine lokale Named Pipe. Die Hauptanwendung bleibt
    /// ohne erhoehte Rechte.
    /// </summary>
    internal sealed class TrafficClassificationClient : IDisposable
    {
        private const string HelperFileName = "TrafficView.Capture.exe";

        private readonly object sync = new object();
        private readonly string pipeName;
        private readonly string helperPath;
        private NamedPipeServerStream server;
        private StreamReader reader;
        private Thread readerThread;
        private Process helperProcess;
        private volatile bool stopRequested;
        private TrafficClassificationState state = TrafficClassificationState.Disabled;
        private string lastError = string.Empty;
        private DateTime lastSnapshotUtc = DateTime.MinValue;

        internal TrafficClassificationClient()
        {
            this.pipeName = "TrafficViewCapture_" + Guid.NewGuid().ToString("N");
            this.helperPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, HelperFileName);
        }

        internal event EventHandler<TrafficClassificationSnapshot> SnapshotReceived;
        internal event EventHandler StateChanged;

        internal TrafficClassificationState State { get { return this.state; } }
        internal string LastError { get { return this.lastError; } }
        internal DateTime LastSnapshotUtc { get { return this.lastSnapshotUtc; } }
        internal bool IsRunning { get { return this.state == TrafficClassificationState.Running; } }

        internal bool HelperAvailable { get { return File.Exists(this.helperPath); } }

        internal void Start()
        {
            lock (this.sync)
            {
                if (this.state == TrafficClassificationState.Starting || this.state == TrafficClassificationState.Running)
                {
                    return;
                }

                this.stopRequested = false;
                this.lastError = string.Empty;
                this.lastSnapshotUtc = DateTime.MinValue;

                if (!File.Exists(this.helperPath))
                {
                    this.SetState(TrafficClassificationState.Failed, "Der Erfassungsprozess fehlt: " + HelperFileName);
                    return;
                }

                try
                {
                    this.server = new NamedPipeServerStream(
                        this.pipeName,
                        PipeDirection.In,
                        1,
                        PipeTransmissionMode.Byte,
                        PipeOptions.Asynchronous);
                }
                catch (Exception ex)
                {
                    this.SetState(TrafficClassificationState.Failed, ex.Message);
                    return;
                }

                this.SetState(TrafficClassificationState.Starting, string.Empty);

                this.readerThread = new Thread(ReadLoop);
                this.readerThread.IsBackground = true;
                this.readerThread.Name = "TrafficClassificationPipe";
                this.readerThread.Start();
            }

            try
            {
                ProcessStartInfo startInfo = new ProcessStartInfo();
                startInfo.FileName = this.helperPath;
                startInfo.Arguments = "--pipe \"" + this.pipeName + "\" --parent " +
                    Process.GetCurrentProcess().Id.ToString(CultureInfo.InvariantCulture);
                startInfo.UseShellExecute = true;
                startInfo.Verb = "runas";
                startInfo.WindowStyle = ProcessWindowStyle.Hidden;
                this.helperProcess = Process.Start(startInfo);
            }
            catch (Win32Exception ex)
            {
                if (ex.NativeErrorCode == 1223)
                {
                    this.Fail("Die Administratorfreigabe wurde abgelehnt.");
                }
                else
                {
                    this.Fail("Der Erfassungsprozess konnte nicht gestartet werden: " + ex.Message);
                }
            }
            catch (Exception ex)
            {
                this.Fail("Der Erfassungsprozess konnte nicht gestartet werden: " + ex.Message);
            }
        }

        internal void Stop()
        {
            Thread thread;
            Process process;
            NamedPipeServerStream currentServer;
            lock (this.sync)
            {
                this.stopRequested = true;
                thread = this.readerThread;
                process = this.helperProcess;
                currentServer = this.server;
                this.readerThread = null;
                this.helperProcess = null;
                this.server = null;
            }

            try
            {
                if (currentServer != null)
                {
                    currentServer.Dispose();
                }
            }
            catch (Exception)
            {
            }

            if (thread != null)
            {
                thread.Join(3000);
            }

            if (process != null)
            {
                try
                {
                    if (!process.WaitForExit(3000))
                    {
                        process.Kill();
                        process.WaitForExit(2000);
                    }
                }
                catch (Exception)
                {
                }

                try
                {
                    process.Dispose();
                }
                catch (Exception)
                {
                }
            }

            this.SetState(TrafficClassificationState.Disabled, string.Empty);
        }

        private void ReadLoop()
        {
            NamedPipeServerStream currentServer;
            lock (this.sync)
            {
                currentServer = this.server;
            }

            try
            {
                currentServer.WaitForConnection();
                this.reader = new StreamReader(currentServer);
                while (!this.stopRequested)
                {
                    string line = this.reader.ReadLine();
                    if (line == null)
                    {
                        break;
                    }

                    this.HandleLine(line);
                }
            }
            catch (Exception ex)
            {
                if (!this.stopRequested)
                {
                    this.Fail("Verbindung zum Erfassungsprozess verloren: " + ex.Message);
                }
            }
            finally
            {
                if (!this.stopRequested && this.state != TrafficClassificationState.Failed)
                {
                    this.Fail("Der Erfassungsprozess wurde beendet.");
                }
            }
        }

        private void HandleLine(string line)
        {
            if (line == "READY")
            {
                this.SetState(TrafficClassificationState.Running, string.Empty);
                return;
            }

            if (line.StartsWith("ERROR;", StringComparison.Ordinal))
            {
                this.Fail(line.Substring(6));
                return;
            }

            if (line.StartsWith("STOP", StringComparison.Ordinal))
            {
                return;
            }

            if (!line.StartsWith("S;", StringComparison.Ordinal))
            {
                return;
            }

            string[] parts = line.Split(';');
            if (parts.Length < 8)
            {
                return;
            }

            TrafficClassificationSnapshot snapshot = new TrafficClassificationSnapshot();
            snapshot.IntranetDownloadBytes = ParseLong(parts[1]);
            snapshot.IntranetUploadBytes = ParseLong(parts[2]);
            snapshot.InternetDownloadBytes = ParseLong(parts[3]);
            snapshot.InternetUploadBytes = ParseLong(parts[4]);
            snapshot.EventsLost = (int)ParseLong(parts[5]);
            snapshot.HelperEventCount = ParseLong(parts[6]);
            snapshot.HelperUptimeMilliseconds = ParseLong(parts[7]);
            snapshot.ReceivedUtc = DateTime.UtcNow;
            this.lastSnapshotUtc = snapshot.ReceivedUtc;

            EventHandler<TrafficClassificationSnapshot> handler = this.SnapshotReceived;
            if (handler != null)
            {
                handler(this, snapshot);
            }
        }

        private static long ParseLong(string value)
        {
            long parsed;
            if (long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
            {
                return parsed;
            }

            return 0L;
        }

        private void Fail(string message)
        {
            this.lastError = message == null ? string.Empty : message;
            this.SetState(TrafficClassificationState.Failed, this.lastError);
        }

        private void SetState(TrafficClassificationState newState, string error)
        {
            bool changed;
            lock (this.sync)
            {
                changed = this.state != newState;
                this.state = newState;
                if (!string.IsNullOrEmpty(error))
                {
                    this.lastError = error;
                }
            }

            if (changed || !string.IsNullOrEmpty(error))
            {
                EventHandler handler = this.StateChanged;
                if (handler != null)
                {
                    handler(this, EventArgs.Empty);
                }
            }
        }

        public void Dispose()
        {
            Stop();
        }
    }
}

