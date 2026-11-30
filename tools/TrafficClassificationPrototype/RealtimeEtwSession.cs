using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace TrafficClassificationPrototype
{
    /// <summary>
    /// Echtzeit-Consumer fuer Microsoft-Windows-Kernel-Network (TV-NET-003).
    /// Keine ETL-/XML-Zwischendateien; Ereignisse werden direkt verarbeitet.
    /// Messverluste werden aus EVENT_TRACE_PROPERTIES gelesen.
    /// </summary>
    internal sealed class RealtimeEtwSession : IDisposable
    {
        private const string SessionName = "NT Kernel Logger";
        private const uint EventTraceRealTimeMode = 0x00000100;
        private const uint ProcessTraceModeRealTime = 0x00000100;
        private const uint ProcessTraceModeEventRecord = 0x10000000;
        private const uint EventTraceFlagNetworkTcpIp = 0x00010000;
        private const uint WnodeFlagTracedGuid = 0x00020000;
        private const uint ControlStop = 1;
        private const uint ErrorSuccess = 0;

        private static readonly Guid SystemTraceControlGuid =
            new Guid("9e814aad-3204-11d2-9a82-006008a86939");

        private readonly object syncRoot = new object();
        private readonly EventRecordCallback callbackDelegate;
        private readonly List<NetworkRecord> records = new List<NetworkRecord>();
        private ulong sessionHandle;
        private ulong traceHandle;
        private IntPtr propertiesBuffer = IntPtr.Zero;
        private Thread processThread;
        private volatile bool running;
        private long eventsLost;
        private string lastError;
        private uint processTraceResult;

        internal RealtimeEtwSession()
        {
            // Delegat muss waehrend ProcessTrace am Leben bleiben.
            this.callbackDelegate = this.OnEventRecord;
        }

        internal sealed class NetworkRecord
        {
            public int EventId;
            public int Size;
            public byte[] SourceAddress;
            public byte[] DestinationAddress;
        }

        internal bool IsRunning
        {
            get { return this.running; }
        }

        internal long EventsLost
        {
            get { return Interlocked.Read(ref this.eventsLost); }
        }

        internal string LastError
        {
            get { return this.lastError; }
        }

        internal uint ProcessTraceResult
        {
            get { return this.processTraceResult; }
        }

        internal List<NetworkRecord> Records
        {
            get
            {
                lock (this.syncRoot)
                {
                    return new List<NetworkRecord>(this.records);
                }
            }
        }

        internal bool Start(out string error)
        {
            error = null;
            try
            {
                this.propertiesBuffer = this.CreatePropertiesBuffer();

                // Ein Kernel-Logger heisst fest "NT Kernel Logger". Laeuft er bereits,
                // darf keine zweite Sitzung gestartet werden.
                uint queryResult = ControlTrace(0UL, SessionName, this.propertiesBuffer, 0);
                if (queryResult == ErrorSuccess)
                {
                    error = "Der Kernel-Logger ist bereits aktiv (z. B. durch ein anderes Werkzeug).";
                    return false;
                }

                uint result = StartTrace(out this.sessionHandle, SessionName, this.propertiesBuffer);
                if (result != ErrorSuccess)
                {
                    error = "StartTrace fehlgeschlagen: " + DescribeError(result);
                    this.sessionHandle = 0UL;
                    return false;
                }


                EVENT_TRACE_LOGFILE logfile = new EVENT_TRACE_LOGFILE();
                logfile.LoggerName = Marshal.StringToHGlobalUni(SessionName);
                logfile.ProcessTraceMode = ProcessTraceModeRealTime | ProcessTraceModeEventRecord;
                logfile.EventRecordCallback = Marshal.GetFunctionPointerForDelegate(this.callbackDelegate);

                this.traceHandle = OpenTrace(ref logfile);
                if (this.traceHandle == ulong.MaxValue)
                {
                    error = "OpenTrace fehlgeschlagen: " + DescribeError((uint)Marshal.GetLastWin32Error());
                    Marshal.FreeHGlobal(logfile.LoggerName);
                    this.StopSession();
                    return false;
                }

                this.running = true;
                this.processThread = new Thread(delegate()
                {
                    try
                    {
                        ulong[] handles = new ulong[] { this.traceHandle };
                        this.processTraceResult = ProcessTrace(handles, 1, IntPtr.Zero, IntPtr.Zero);
                        if (this.processTraceResult != ErrorSuccess)
                        {
                            this.lastError = "ProcessTrace: " + DescribeError(this.processTraceResult);
                        }
                    }
                    catch (Exception ex)
                    {
                        this.lastError = "ProcessTrace-Ausnahme: " + ex.Message;
                    }
                });
                this.processThread.IsBackground = true;
                this.processThread.Name = "TrafficView.EtwRealtime";
                this.processThread.Start();
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                this.StopSession();
                return false;
            }
        }

        internal void Stop()
        {
            this.running = false;
            try
            {
                if (this.traceHandle != 0UL)
                {
                    CloseTrace(this.traceHandle);
                    this.traceHandle = 0UL;
                }
            }
            catch (Exception)
            {
            }

            this.StopSession();

            if (this.processThread != null && this.processThread.IsAlive)
            {
                this.processThread.Join(3000);
            }

            // Verluste aus der abgeschlossenen Sitzung lesen.
            try
            {
                if (this.propertiesBuffer != IntPtr.Zero)
                {
                    EVENT_TRACE_PROPERTIES properties = ReadProperties(this.propertiesBuffer);
                    Interlocked.Exchange(ref this.eventsLost, properties.EventsLost);
                }
            }
            catch (Exception)
            {
            }
        }

        private void StopSession()
        {
            try
            {
                if (this.sessionHandle != 0UL && this.propertiesBuffer != IntPtr.Zero)
                {
                    ControlTrace(this.sessionHandle, SessionName, this.propertiesBuffer, ControlStop);
                }
            }
            catch (Exception)
            {
            }
            finally
            {
                this.sessionHandle = 0UL;
            }
        }

        private IntPtr CreatePropertiesBuffer()
        {
            int structSize = Marshal.SizeOf(typeof(EVENT_TRACE_PROPERTIES));
            byte[] sessionNameBytes = Encoding.Unicode.GetBytes(SessionName + "\0");
            int totalSize = structSize + sessionNameBytes.Length;

            EVENT_TRACE_PROPERTIES properties = new EVENT_TRACE_PROPERTIES();
            properties.Wnode.BufferSize = (uint)totalSize;
            properties.Wnode.Flags = WnodeFlagTracedGuid;
            properties.Wnode.Guid = SystemTraceControlGuid;
            properties.Wnode.ClientContext = 1;
            properties.BufferSize = 64;
            properties.MinimumBuffers = 4;
            properties.MaximumBuffers = 16;
            properties.FlushTimer = 1;
            properties.LogFileMode = EventTraceRealTimeMode;
            properties.EnableFlags = EventTraceFlagNetworkTcpIp;
            properties.LoggerNameOffset = (uint)structSize;

            IntPtr buffer = Marshal.AllocHGlobal(totalSize);
            Marshal.StructureToPtr(properties, buffer, false);
            Marshal.Copy(sessionNameBytes, 0, new IntPtr(buffer.ToInt64() + structSize), sessionNameBytes.Length);
            return buffer;
        }

        private static EVENT_TRACE_PROPERTIES ReadProperties(IntPtr buffer)
        {
            return (EVENT_TRACE_PROPERTIES)Marshal.PtrToStructure(buffer, typeof(EVENT_TRACE_PROPERTIES));
        }

        private void OnEventRecord(IntPtr eventRecordPointer)
        {
            try
            {
                EVENT_RECORD record = (EVENT_RECORD)Marshal.PtrToStructure(eventRecordPointer, typeof(EVENT_RECORD));
                int eventId = record.EventHeader.EventDescriptor.Id;
                bool isPayload = eventId == 10 || eventId == 11 || eventId == 26 || eventId == 27 ||
                    eventId == 42 || eventId == 43 || eventId == 58 || eventId == 59;
                if (!isPayload || record.UserData == IntPtr.Zero || record.UserDataLength < 20)
                {
                    return;
                }

                bool isIpv6 = eventId == 26 || eventId == 27 || eventId == 58 || eventId == 59;
                int addressBytes = isIpv6 ? 16 : 4;
                int required = 8 + (addressBytes * 2) + 4;
                if (record.UserDataLength < required)
                {
                    return;
                }

                int size = Marshal.ReadInt32(record.UserData, 4);
                if (size <= 0)
                {
                    return;
                }

                byte[] source = new byte[addressBytes];
                byte[] destination = new byte[addressBytes];
                Marshal.Copy(new IntPtr(record.UserData.ToInt64() + 8), source, 0, addressBytes);
                Marshal.Copy(new IntPtr(record.UserData.ToInt64() + 8 + addressBytes), destination, 0, addressBytes);

                NetworkRecord networkRecord = new NetworkRecord
                {
                    EventId = eventId,
                    Size = size,
                    SourceAddress = source,
                    DestinationAddress = destination
                };

                lock (this.syncRoot)
                {
                    // Begrenzung: Der Prototyp haelt hoechstens 200.000 Ereignisse.
                    if (this.records.Count < 200000)
                    {
                        this.records.Add(networkRecord);
                    }
                }
            }
            catch (Exception)
            {
            }
        }

        public void Dispose()
        {
            this.Stop();
            if (this.propertiesBuffer != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(this.propertiesBuffer);
                this.propertiesBuffer = IntPtr.Zero;
            }
        }

        private static string DescribeError(uint code)
        {
            return code.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct WNODE_HEADER
        {
            public uint BufferSize;
            public uint ProviderId;
            public ulong HistoricalContext;
            public long TimeStamp;
            public Guid Guid;
            public uint ClientContext;
            public uint Flags;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct EVENT_TRACE_PROPERTIES
        {
            public WNODE_HEADER Wnode;
            public uint BufferSize;
            public uint MinimumBuffers;
            public uint MaximumBuffers;
            public uint MaximumFileSize;
            public uint LogFileMode;
            public uint FlushTimer;
            public uint EnableFlags;
            public int AgeLimit;
            public uint NumberOfBuffers;
            public uint FreeBuffers;
            public uint EventsLost;
            public uint BuffersWritten;
            public uint LogBuffersLost;
            public uint RealTimeBuffersLost;
            public IntPtr LoggerThreadId;
            public uint LogFileNameOffset;
            public uint LoggerNameOffset;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct EVENT_TRACE_HEADER
        {
            public ushort Size;
            public ushort FieldTypeFlags;
            public uint Version;
            public uint ThreadId;
            public uint ProcessId;
            public long TimeStamp;
            public Guid Guid;
            public uint KernelTime;
            public uint UserTime;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct EVENT_DESCRIPTOR
        {
            public ushort Id;
            public byte Version;
            public byte Channel;
            public byte Level;
            public byte Opcode;
            public ushort Task;
            public ulong Keyword;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct EVENT_HEADER
        {
            public ushort Size;
            public ushort HeaderType;
            public ushort Flags;
            public ushort EventProperty;
            public uint ThreadId;
            public uint ProcessId;
            public long TimeStamp;
            public Guid ProviderId;
            public EVENT_DESCRIPTOR EventDescriptor;
            public ulong ProcessorTime;
            public Guid ActivityId;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct ETW_BUFFER_CONTEXT
        {
            public byte ProcessorNumber;
            public byte Alignment;
            public ushort LoggerId;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct EVENT_RECORD
        {
            public EVENT_HEADER EventHeader;
            public ETW_BUFFER_CONTEXT BufferContext;
            public ushort ExtendedDataCount;
            public ushort UserDataLength;
            public IntPtr ExtendedData;
            public IntPtr UserData;
            public IntPtr UserContext;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct SYSTEMTIME
        {
            public ushort Year;
            public ushort Month;
            public ushort DayOfWeek;
            public ushort Day;
            public ushort Hour;
            public ushort Minute;
            public ushort Second;
            public ushort Milliseconds;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct TIME_ZONE_INFORMATION
        {
            public int Bias;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)] public ushort[] StandardName;
            public SYSTEMTIME StandardDate;
            public int StandardBias;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)] public ushort[] DaylightName;
            public SYSTEMTIME DaylightDate;
            public int DaylightBias;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct EVENT_TRACE
        {
            public EVENT_TRACE_HEADER Header;
            public uint InstanceId;
            public uint ParentInstanceId;
            public Guid ParentGuid;
            public IntPtr MofData;
            public uint MofLength;
            public uint ClientContext;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct TRACE_LOGFILE_HEADER
        {
            public uint BufferSize;
            public uint Version;
            public uint ProviderVersion;
            public uint NumberOfProcessors;
            public long EndTime;
            public uint TimerResolution;
            public uint MaximumFileSize;
            public uint LogFileMode;
            public uint BuffersWritten;
            public Guid LogInstanceGuid;
            public IntPtr LoggerName;
            public IntPtr LogFileName;
            public TIME_ZONE_INFORMATION TimeZone;
            public long BootTime;
            public long PerfFreq;
            public long StartTime;
            public uint ReservedFlags;
            public uint BuffersLost;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct EVENT_TRACE_LOGFILE
        {
            public IntPtr LogFileName;
            public IntPtr LoggerName;
            public long CurrentTime;
            public uint BuffersRead;
            public uint ProcessTraceMode;
            public EVENT_TRACE CurrentEvent;
            public TRACE_LOGFILE_HEADER LogfileHeader;
            public IntPtr BufferCallback;
            public uint BufferSize;
            public uint Filled;
            public uint EventsLost;
            public IntPtr EventRecordCallback;
            public uint IsKernelTrace;
            public IntPtr Context;
        }

        private delegate void EventRecordCallback(IntPtr eventRecord);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern uint StartTrace(out ulong sessionHandle, string sessionName, IntPtr properties);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern uint ControlTrace(ulong sessionHandle, string sessionName, IntPtr properties, uint controlCode);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern ulong OpenTrace(ref EVENT_TRACE_LOGFILE logfile);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern uint ProcessTrace(ulong[] handleArray, uint handleCount, IntPtr startTime, IntPtr endTime);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern uint CloseTrace(ulong traceHandle);
    }
}


