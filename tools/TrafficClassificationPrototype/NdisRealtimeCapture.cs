using System;
using System.Diagnostics;
using System.Threading;
using Microsoft.Diagnostics.Tracing;
using Microsoft.Diagnostics.Tracing.Session;

namespace TrafficClassificationPrototype
{
    /// <summary>
    /// Echtzeit-Erfassung ueber Microsoft-Windows-NDIS-PacketCapture mit der
    /// offiziellen Bibliothek Microsoft.Diagnostics.Tracing.TraceEvent.
    /// Es wird keine ETL-, XML- oder PCAP-Datei geschrieben.
    /// </summary>
    internal sealed class NdisRealtimeCapture : IDisposable
    {
        internal static readonly Guid NdisPacketCaptureProvider = new Guid("2ed6006e-4729-4609-b423-3ee7bcd678ef");

        private readonly TraceEventSession session;
        private readonly Thread processingThread;
        private readonly NdisTrafficCounter counter;
        private long eventCount;
        private long allEvents;
        private long frameEvents;
        private bool disposed;

        internal NdisRealtimeCapture(NdisTrafficCounter counter, string sessionName)
        {
            this.counter = counter;

            this.session = new TraceEventSession(sessionName, null);
            this.session.EnableProvider(NdisPacketCaptureProvider, TraceEventLevel.Verbose, ulong.MaxValue);
            this.session.Source.Dynamic.All += OnEvent;

            this.processingThread = new Thread(ProcessEvents);
            this.processingThread.IsBackground = true;
            this.processingThread.Name = "NdisRealtimeProcessing";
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
                Console.Error.WriteLine("Verarbeitung beendet: " + ex.Message);
            }
        }

        private void OnEvent(TraceEvent data)
        {
            Interlocked.Increment(ref this.allEvents);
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
                return;
            }

            byte[] frame = fragmentValue as byte[];
            if (frame == null || indexValue == null)
            {
                return;
            }

            Interlocked.Increment(ref this.frameEvents);

            int interfaceIndex = Convert.ToInt32(indexValue);
            ulong keywords = (ulong)data.Keywords;
            this.counter.HandlePacketEvent(interfaceIndex, keywords, frame);
        }

        internal long EventCount { get { return Interlocked.Read(ref this.eventCount); } }
        internal long AllEvents { get { return Interlocked.Read(ref this.allEvents); } }
        internal long FrameEvents { get { return Interlocked.Read(ref this.frameEvents); } }
        internal int EventsLost { get { return this.session.EventsLost; } }

        internal void Stop()
        {
            if (this.disposed)
            {
                return;
            }

            this.disposed = true;
            try
            {
                this.session.Stop(true);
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




