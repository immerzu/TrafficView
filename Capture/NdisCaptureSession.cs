using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Threading;
using Microsoft.Diagnostics.Tracing;
using Microsoft.Diagnostics.Tracing.Session;

namespace TrafficView.Capture
{
    /// <summary>
    /// Echtzeit-Erfassung ueber Microsoft-Windows-NDIS-PacketCapture.
    /// Es werden keine ETL-, XML- oder PCAP-Dateien geschrieben.
    /// </summary>
    internal sealed class NdisCaptureSession : IDisposable
    {
        internal static readonly Guid NdisPacketCaptureProvider = new Guid("2ed6006e-4729-4609-b423-3ee7bcd678ef");

        private readonly TraceEventSession session;
        private readonly Thread processingThread;
        private readonly NdisTrafficCounter counter;
        private long eventCount;
        private long payloadErrors;
        private int finalEventsLost;
        private volatile string processingError;
        private volatile bool disposed;

        internal NdisCaptureSession(NdisTrafficCounter counter, string sessionName)
        {
            this.counter = counter;
            this.session = new TraceEventSession(sessionName, null);
            this.session.EnableProvider(NdisPacketCaptureProvider, TraceEventLevel.Verbose, ulong.MaxValue);
            this.session.Source.Dynamic.All += OnEvent;

            this.processingThread = new Thread(ProcessEvents);
            this.processingThread.IsBackground = true;
            this.processingThread.Name = "TrafficViewCapture";
            this.processingThread.Start();
        }

        private void ProcessEvents()
        {
            try
            {
                this.session.Source.Process();
            }
            catch (Exception ex)
            {
                if (!this.disposed) { this.processingError = ex.Message; }
            }
            if (!this.disposed && this.processingError == null)
            {
                this.processingError = "Die Paketverarbeitung wurde unerwartet beendet.";
            }
        }

        private void OnEvent(TraceEvent data)
        {
            if (data.ProviderGuid != NdisPacketCaptureProvider)
            {
                return;
            }

            int id = (int)data.ID;
            if (id != 1001 && id != 1003)
            {
                return;
            }

            Interlocked.Increment(ref this.eventCount);

            object indexValue;
            object fragmentValue;
            try
            {
                indexValue = data.PayloadByName("LowerIfIndex");
                fragmentValue = data.PayloadByName("Fragment");
            }
            catch (Exception)
            {
                Interlocked.Increment(ref this.payloadErrors);
                return;
            }

            byte[] frame = fragmentValue as byte[];
            if (frame == null || indexValue == null)
            {
                Interlocked.Increment(ref this.payloadErrors);
                return;
            }

            this.counter.HandlePacketEvent(Convert.ToInt32(indexValue), (ulong)data.Keywords, frame, data.TimeStamp, data.ProcessorNumber);
        }

        internal long EventCount { get { return Interlocked.Read(ref this.eventCount); } }
        internal int EventsLost { get { return this.disposed ? this.finalEventsLost : this.session.EventsLost; } }
        internal long PayloadErrors { get { return Interlocked.Read(ref this.payloadErrors); } }
        internal string ProcessingError { get { return this.processingError; } }

        internal void Stop()
        {
            if (this.disposed)
            {
                return;
            }

            this.finalEventsLost = this.session.EventsLost;
            this.disposed = true;
            try
            {
                this.session.Stop(true);
                this.finalEventsLost = this.session.EventsLost;
                this.session.Dispose();
            }
            catch (Exception)
            {
            }

            if (this.processingThread != null)
            {
                this.processingThread.Join(5000);
            }
        }

        public void Dispose()
        {
            Stop();
        }
    }
}
