using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace TrafficView
{
    internal enum TrafficUsagePeriod
    {
        Daily,
        Weekly,
        Monthly
    }

    internal sealed class TrafficUsageSummary
    {
        public long DownloadBytes { get; set; }

        public long UploadBytes { get; set; }

        public long TotalBytes
        {
            get { return SafeAdd(this.DownloadBytes, this.UploadBytes); }
        }

        private static long SafeAdd(long left, long right)
        {
            if (left > long.MaxValue - right)
            {
                return long.MaxValue;
            }

            return Math.Max(0L, left) + Math.Max(0L, right);
        }
    }

    internal sealed class TrafficUsageSummaries
    {
        public TrafficUsageSummaries()
        {
            this.Daily = new TrafficUsageSummary();
            this.Weekly = new TrafficUsageSummary();
            this.Monthly = new TrafficUsageSummary();
        }

        public TrafficUsageSummary Daily { get; private set; }

        public TrafficUsageSummary Weekly { get; private set; }

        public TrafficUsageSummary Monthly { get; private set; }

        /// <summary>
        /// True, wenn mindestens eine Quelle nicht gelesen werden konnte; die Summen sind
        /// dann unvollstaendig, aber nicht stillschweigend null.
        /// </summary>
        public bool IsIncomplete { get; set; }
    }

    internal sealed class TrafficUsageLog
    {
        private const string UsageFileName = "Verbrauch.txt";
        private const string UsageArchiveFileName = "Verbrauch.archiv.txt";
        private const string CompressedArchiveFileNamePrefix = "Verbrauch.archiv.";
        private const string CompressedArchiveFileNameSuffix = ".txt.gz";
        private const long MaxActiveUsageFileBytes = 2L * 1024L * 1024L;
        private const string UsageRescueFileName = "Verbrauch.notgespeichert.txt";
        private const string UsageRescueFilePattern = "Verbrauch.notgespeichert*.txt";
        private const string UsageRescueTransactionSuffix = ".meta";
        // Ein Datensatz je Messintervall (Standard 1 s) wird sofort geschrieben: Bei einem
        // harten Prozessende geht damit hoechstens der zuletzt erfasste Datensatz verloren,
        // nicht ein Puffer von bis zu acht Saetzen.
        private const int FlushPendingRecordThreshold = 1;
        private const int FlushIntervalSeconds = 2;
        private const int MaxPendingRecordsInMemory = 4096;
        private const int BlockedMaintenanceRetryMinutes = 10;
        private const int RescueStorageWarningFileCount = 20;
        private const long RescueStorageWarningBytes = 2L * 1024L * 1024L;
        private const int FlushWorkerPollIntervalMs = 1000;
        private const int FlushRetryBaseDelayMs = 5000;
        private const int FlushRetryMaxDelayMs = 60000;
        private const int RescueImportInitialRetryDelayMs = 2000;
        private const int RescueImportMaxRetryDelayMs = 60000;
        private readonly object syncRoot = new object();
        private readonly object operationGate = new object();
        private readonly object workerSync = new object();
        private readonly List<string> pendingLines = new List<string>();
        private readonly AutoResetEvent flushSignal = new AutoResetEvent(false);
        private DateTime lastMaintenanceUtc = DateTime.MinValue;
        private DateTime nextBlockedCompressionUtc = DateTime.MinValue;
        private DateTime lastSuccessfulFlushUtc = DateTime.MinValue;
        private DateTime nextFlushAttemptUtc = DateTime.MinValue;
        private int consecutiveFlushFailures;
        private bool rescueImportPending;
        private int rescueImportAttempts;
        private DateTime nextRescueImportAttemptUtc = DateTime.MinValue;
        private Thread flushWorker;
        private bool shutdownRequested;
        private long rotationScanCount;
        private long rotationScanBytes;
        private volatile int rotationRequestedAfterImport;

        public TrafficUsageLog()
        {
            try
            {
                // Gibt dem Prozess bei einem regulaeren Ende (auch beim Herunterfahren des
                // Systems) die Chance, ausstehende Zeilen noch zu schreiben. Ein hartes
                // Beenden ueber den Task-Manager liefert dieses Ereignis nicht - dort bleibt
                // nur das kurze Speicherintervall bzw. die Rettungsdatei.
                AppDomain.CurrentDomain.ProcessExit += this.OnProcessExit;
            }
            catch (Exception ex)
            {
                AppLog.WarnOnce(
                    "traffic-usage-process-exit-hook-failed",
                    "Die Absicherung fuer ausstehende Verbrauchsdaten beim Prozessende konnte nicht registriert werden.",
                    ex);
            }
        }

        private void OnProcessExit(object sender, EventArgs e)
        {
            try
            {
                if (this.PendingRecordCount > 0 && !this.IsShutdownRequested())
                {
                    this.Shutdown(TimeSpan.FromSeconds(2));
                }
            }
            catch (Exception ex)
            {
                AppLog.WarnOnce(
                    "traffic-usage-process-exit-flush-failed",
                    "Ausstehende Verbrauchsdaten konnten beim Prozessende nicht gespeichert werden.",
                    ex);
            }
        }

        /// <summary>
        /// Anzahl der vollstaendigen Dateianalysen (Rotation) seit dem Start; fuer Tests und Diagnose.
        /// </summary>
        internal int RotationScanCount
        {
            get { return (int)Interlocked.Read(ref this.rotationScanCount); }
        }

        /// <summary>
        /// Summe der dabei gelesenen Bytes; fuer Tests und Diagnose.
        /// </summary>
        internal long RotationScanBytes
        {
            get { return Interlocked.Read(ref this.rotationScanBytes); }
        }

        public int PendingRecordCount
        {
            get
            {
                lock (this.syncRoot)
                {
                    return this.pendingLines.Count;
                }
            }
        }

        public bool QueueUsage(MonitorSettings settings, long downloadBytes, long uploadBytes)
        {
            if (settings == null)
            {
                return false;
            }

            long safeDownloadBytes = Math.Max(0L, downloadBytes);
            long safeUploadBytes = Math.Max(0L, uploadBytes);
            if (safeDownloadBytes <= 0L && safeUploadBytes <= 0L)
            {
                return false;
            }

            string adapterKey = GetAdapterKey(settings);
            string line = string.Format(
                CultureInfo.InvariantCulture,
                "{0}|{1}|{2}|{3}",
                DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture),
                adapterKey,
                safeDownloadBytes,
                safeUploadBytes);

            lock (this.syncRoot)
            {
                this.pendingLines.Add(line);
            }

            return true;
        }

        /// <summary>
        /// Fordert eine baldige Speicherung an, ohne den aufrufenden Thread zu blockieren.
        /// Es laeuft immer hoechstens ein Hintergrundauftrag; weitere Anforderungen werden
        /// zusammengefasst.
        /// </summary>
        public void RequestFlush()
        {
            if (this.IsShutdownRequested())
            {
                return;
            }

            this.EnsureFlushWorkerStarted();

            if (this.IsShutdownRequested())
            {
                return;
            }

            this.flushSignal.Set();
        }

        /// <summary>
        /// Fordert die Uebernahme einer Rettungsdatei aus einem frueheren Lauf an.
        /// Die Arbeit laeuft im Hintergrund; der Aufruf blockiert nicht.
        /// </summary>
        public void RequestRescueImport()
        {
            lock (this.workerSync)
            {
                if (this.shutdownRequested)
                {
                    return;
                }

                this.rescueImportPending = true;
                this.nextRescueImportAttemptUtc = DateTime.MinValue;
            }

            this.EnsureFlushWorkerStarted();
            this.flushSignal.Set();
        }

        /// <summary>
        /// Beendet den Hintergrundauftrag und speichert ausstehende Daten im Rahmen der
        /// angegebenen Frist. Gibt false zurueck, wenn Daten nicht gespeichert werden konnten.
        /// </summary>
        public bool Shutdown(TimeSpan timeout)
        {
            DateTime deadline = DateTime.UtcNow + timeout;
            Thread worker;
            bool workerStopped = true;

            lock (this.workerSync)
            {
                this.shutdownRequested = true;
                worker = this.flushWorker;
            }

            if (worker != null)
            {
                this.flushSignal.Set();

                TimeSpan remaining = deadline - DateTime.UtcNow;
                if (remaining < TimeSpan.Zero)
                {
                    remaining = TimeSpan.Zero;
                }

                workerStopped = worker.Join(remaining);
                if (!workerStopped)
                {
                    AppLog.WarnOnce(
                        "traffic-usage-flush-worker-stop-timeout",
                        "Der Hintergrund-Schreibvorgang fuer Verbrauchsdaten wurde nicht rechtzeitig beendet.");
                }
            }

            if (!workerStopped)
            {
                // Solange der Hintergrundauftrag laeuft, darf weder erfolgreich gemeldet
                // noch parallel gerettet werden: das koennte Zeilen doppelt schreiben.
                AppLog.WarnOnce(
                    "traffic-usage-shutdown-incomplete",
                    "Verbrauchsdaten konnten beim Beenden nicht sicher gespeichert werden, weil der Hintergrund-Schreibvorgang noch aktiv ist.");
                return false;
            }

            bool flushed = this.TryFlushPendingUntil(deadline);

            if (!flushed)
            {
                // Letzter Ausweg: die Zeilen unveraendert in eine Rettungsdatei schreiben,
                // damit sie beim Prozessende nicht verloren gehen.
                flushed = this.TryPersistPendingToRescueFile();
            }

            return flushed;
        }

        public bool FlushPending()
        {
            lock (this.operationGate)
            {
                return this.FlushPendingLocked();
            }
        }

        private bool FlushPendingLocked()
        {
            this.RunMaintenanceIfNeeded();

            List<string> linesToWrite;
            lock (this.syncRoot)
            {
                if (this.pendingLines.Count == 0)
                {
                    return true;
                }

                linesToWrite = new List<string>(this.pendingLines);
                this.pendingLines.Clear();
            }

            string path = GetUsageFilePath();

            try
            {
                EnsureUsageDirectoryExists();
                AppendAllLinesDirect(path, linesToWrite.ToArray());

                this.RunMaintenanceIfNeeded();
                this.RegisterFlushResult(true);
                return true;
            }
            catch (Exception ex)
            {
                lock (this.syncRoot)
                {
                    this.pendingLines.InsertRange(0, linesToWrite);
                }

                this.RegisterFlushResult(false);

                AppLog.WarnOnce(
                    "traffic-usage-flush-failed",
                    string.Format("Verbrauchsdaten konnten nicht nach '{0}' geschrieben werden.", path),
                    ex);
                return false;
            }
        }

        private bool TryFlushPendingUntil(DateTime deadline)
        {
            TimeSpan remaining = deadline - DateTime.UtcNow;
            if (remaining < TimeSpan.Zero)
            {
                remaining = TimeSpan.Zero;
            }

            if (!Monitor.TryEnter(this.operationGate, remaining))
            {
                return false;
            }

            try
            {
                return this.FlushPendingLocked();
            }
            finally
            {
                Monitor.Exit(this.operationGate);
            }
        }

        private void RegisterFlushResult(bool succeeded)
        {
            if (succeeded)
            {
                lock (this.syncRoot)
                {
                    this.lastSuccessfulFlushUtc = DateTime.UtcNow;
                }

                lock (this.workerSync)
                {
                    this.consecutiveFlushFailures = 0;
                    this.nextFlushAttemptUtc = DateTime.MinValue;
                }

                return;
            }

            lock (this.workerSync)
            {
                this.consecutiveFlushFailures++;
                int delayMilliseconds = FlushRetryBaseDelayMs * this.consecutiveFlushFailures;
                if (delayMilliseconds > FlushRetryMaxDelayMs)
                {
                    delayMilliseconds = FlushRetryMaxDelayMs;
                }

                this.nextFlushAttemptUtc = DateTime.UtcNow.AddMilliseconds(delayMilliseconds);
            }
        }

        private bool TryPersistPendingToRescueFile()
        {
            lock (this.operationGate)
            {
                return this.TryPersistPendingToRescueFileLocked();
            }
        }

        private bool TryPersistPendingToRescueFileLocked()
        {
            List<string> linesToWrite;
            lock (this.syncRoot)
            {
                if (this.pendingLines.Count == 0)
                {
                    return true;
                }

                linesToWrite = new List<string>(this.pendingLines);
                this.pendingLines.Clear();
            }

            string rescuePath = GetUsageRescueFilePath();
            string transactionPath = GetUsageRescueTransactionFilePath();

            try
            {
                EnsureUsageDirectoryExists();

                // Offene Transaktionen zuerst abschliessen. Bleibt eine offen, werden die
                // neuen Daten in eine eigene Datei geschrieben - niemals in eine laufende
                // Transaktion hinein (sonst waere der Positionsnachweis wertlos).
                List<string> openRescuePaths = EnumerateRescueFilePaths();
                if (openRescuePaths.Count > 0)
                {
                    this.ImportRescueFilesLocked();
                    openRescuePaths = EnumerateRescueFilePaths();
                }

                bool written = false;
                if (openRescuePaths.Count > 0)
                {
                    if (openRescuePaths.Count == 1 &&
                        !File.Exists(openRescuePaths[0] + UsageRescueTransactionSuffix))
                    {
                        // Eine Rettungsdatei ohne Transaktionsdatei wurde noch nie uebernommen.
                        // Ihre Zeilen koennen daher angehaengt werden, statt eine weitere
                        // Generation anzulegen; die Transaktion wird anschliessend ueber den
                        // gesamten Dateiinhalt geschrieben.
                        string existingRescuePath = openRescuePaths[0];
                        try
                        {
                            AtomicAppendAllLines(existingRescuePath, linesToWrite);
                            rescuePath = existingRescuePath;
                            transactionPath = existingRescuePath + UsageRescueTransactionSuffix;
                            written = true;

                            AppLog.WarnOnce(
                                "traffic-usage-rescue-appended",
                                "Offene Rettungsdaten ohne Transaktionsnachweis wurden um die neuen Datensaetze ergaenzt, statt eine weitere Rettungsdatei anzulegen.");
                        }
                        catch (Exception appendException)
                        {
                            // Gesperrte oder nicht beschreibbare Rettungsdatei: Dann bleibt
                            // nur eine eigene Generation, damit die Daten nicht verloren gehen.
                            AppLog.WarnOnce(
                                "traffic-usage-rescue-append-failed",
                                "Die vorhandene Rettungsdatei konnte nicht ergaenzt werden; die neuen Daten werden in einer eigenen Datei gesichert.",
                                appendException);
                        }
                    }

                    if (!written)
                    {
                        rescuePath = CreateUniqueRescueFilePath();
                        transactionPath = rescuePath + UsageRescueTransactionSuffix;

                        AppLog.WarnOnce(
                            "traffic-usage-rescue-new-generation",
                            "Offene Rettungsdaten konnten nicht abgeschlossen werden; die neuen Daten werden in einer eigenen Rettungsdatei gesichert.");
                    }
                }

                if (!written)
                {
                    AtomicWriteAllLines(rescuePath, linesToWrite);
                }

                // Der Transaktionsnachweis beschreibt immer den gesamten Dateiinhalt, weil
                // eine Uebernahme die Rettungsdatei als Ganzes anhaengt.
                List<string> validLines = new List<string>();
                List<string> storedLines = ReadAllTrimmedUsageLines(rescuePath);
                for (int i = 0; i < storedLines.Count; i++)
                {
                    TrafficUsageRecord record;
                    if (TryParseRecord(storedLines[i], out record))
                    {
                        validLines.Add(storedLines[i]);
                    }
                }

                if (validLines.Count > 0)
                {
                    byte[] payload = BuildRescuePayload(validLines);
                    WriteRescueTransaction(
                        transactionPath,
                        validLines.Count,
                        payload.Length,
                        ComputePayloadHash(payload),
                        -1L);
                }
                else
                {
                    TryDeleteFile(transactionPath);
                }

                AppLog.WarnOnce(
                    "traffic-usage-rescued",
                    string.Format(
                        "{0} Verbrauchssaetze wurden beim Beenden nach '{1}' gesichert, weil die Verbrauchsdatei nicht geschrieben werden konnte.",
                        linesToWrite.Count,
                        rescuePath));
                return true;
            }
            catch (Exception ex)
            {
                lock (this.syncRoot)
                {
                    this.pendingLines.InsertRange(0, linesToWrite);
                }

                AppLog.WarnOnce(
                    "traffic-usage-rescue-failed",
                    string.Format(
                        "{0} Verbrauchssaetze konnten beim Beenden nicht gesichert werden.",
                        linesToWrite.Count),
                    ex);
                return false;
            }
        }

        private bool IsShutdownRequested()
        {
            lock (this.workerSync)
            {
                return this.shutdownRequested;
            }
        }

        private void EnsureFlushWorkerStarted()
        {
            lock (this.workerSync)
            {
                if (this.flushWorker != null || this.shutdownRequested)
                {
                    return;
                }

                Thread worker = new Thread(this.FlushWorkerLoop);
                worker.IsBackground = true;
                worker.Name = "TrafficView.UsageFlush";
                this.flushWorker = worker;
                worker.Start();
            }
        }

        private void FlushWorkerLoop()
        {
            while (true)
            {
                try
                {
                    int waitMilliseconds = (this.PendingRecordCount > 0 || this.IsRescueImportPending())
                        ? FlushWorkerPollIntervalMs
                        : Timeout.Infinite;
                    this.flushSignal.WaitOne(waitMilliseconds);

                    if (this.IsShutdownRequested())
                    {
                        lock (this.operationGate)
                        {
                            this.FlushPendingLocked();
                        }

                        return;
                    }

                    if (this.IsRescueImportDue())
                    {
                        lock (this.operationGate)
                        {
                            this.ImportRescueFilesLocked();
                        }
                    }

                    if (this.PendingRecordCount > MaxPendingRecordsInMemory)
                    {
                        // Dauerhafter Schreibfehler: Der Speicherpuffer darf nicht unbegrenzt
                        // wachsen. Die Zeilen wandern in die Rettungsdatei; die Verbrauchsdatei
                        // bleibt unangetastet und wird weiter versucht.
                        AppLog.WarnOnce(
                            "traffic-usage-pending-memory-limit",
                            string.Format(
                                CultureInfo.InvariantCulture,
                                "Mehr als {0} Verbrauchssaetze warten auf die Verbrauchsdatei; sie werden in die Rettungsdatei ausgelagert.",
                                MaxPendingRecordsInMemory));

                        lock (this.operationGate)
                        {
                            this.TryPersistPendingToRescueFileLocked();
                        }
                    }

                    if (!this.IsFlushDue())
                    {
                        continue;
                    }

                    lock (this.operationGate)
                    {
                        this.FlushPendingLocked();
                    }
                }
                catch (Exception ex)
                {
                    // Der Hintergrundauftrag darf nie sterben, sonst wuerde nicht mehr gespeichert.
                    AppLog.WarnOnce(
                        "traffic-usage-flush-worker-failed",
                        "Der Hintergrund-Schreibvorgang fuer Verbrauchsdaten ist unerwartet fehlgeschlagen.",
                        ex);
                    Thread.Sleep(FlushWorkerPollIntervalMs);
                }
            }
        }

        private bool IsFlushDue()
        {
            lock (this.workerSync)
            {
                if (this.nextFlushAttemptUtc != DateTime.MinValue &&
                    DateTime.UtcNow < this.nextFlushAttemptUtc)
                {
                    return false;
                }
            }

            lock (this.syncRoot)
            {
                if (this.pendingLines.Count == 0)
                {
                    return false;
                }

                if (this.pendingLines.Count >= FlushPendingRecordThreshold)
                {
                    return true;
                }

                return (DateTime.UtcNow - this.lastSuccessfulFlushUtc).TotalSeconds >= FlushIntervalSeconds;
            }
        }

        private bool IsRescueImportPending()
        {
            lock (this.workerSync)
            {
                return this.rescueImportPending;
            }
        }

        private bool IsRescueImportDue()
        {
            lock (this.workerSync)
            {
                return this.rescueImportPending &&
                    (this.nextRescueImportAttemptUtc == DateTime.MinValue ||
                    DateTime.UtcNow >= this.nextRescueImportAttemptUtc);
            }
        }

        private void RegisterRescueImportResult(bool succeeded)
        {
            lock (this.workerSync)
            {
                if (succeeded)
                {
                    this.rescueImportPending = false;
                    this.rescueImportAttempts = 0;
                    this.nextRescueImportAttemptUtc = DateTime.MinValue;
                    return;
                }

                this.rescueImportAttempts++;
                int delayMilliseconds = RescueImportInitialRetryDelayMs << Math.Min(this.rescueImportAttempts - 1, 5);
                if (delayMilliseconds > RescueImportMaxRetryDelayMs)
                {
                    delayMilliseconds = RescueImportMaxRetryDelayMs;
                }

                this.nextRescueImportAttemptUtc = DateTime.UtcNow.AddMilliseconds(delayMilliseconds);
            }
        }

        /// <summary>
        /// Uebernimmt alle offenen Rettungsdateien. Jede Datei ist eine eigene Transaktion;
        /// offene Transaktionen werden nicht zusammengefuehrt.
        /// </summary>
        private bool ImportRescueFilesLocked()
        {
            List<string> rescuePaths = EnumerateRescueFilePaths();
            bool allSucceeded = true;

            for (int i = 0; i < rescuePaths.Count; i++)
            {
                if (!this.ImportSingleRescueFileLocked(rescuePaths[i]))
                {
                    allSucceeded = false;
                }
            }

            this.RegisterRescueImportResult(allSucceeded);
            return allSucceeded;
        }

        /// <summary>
        /// Uebernimmt eine Rettungsdatei. Ob eine Uebernahme bereits stattgefunden hat, wird
        /// ueber eine Transaktionsdatei mit der exakten Byteposition des Anhangs nachgewiesen -
        /// nicht ueber die Gleichheit von Zeilen. Dadurch bleiben unabhaengig entstandene,
        /// inhaltlich identische Datensaetze erhalten.
        /// </summary>
        private bool ImportSingleRescueFileLocked(string rescuePath)
        {
            string transactionPath = rescuePath + UsageRescueTransactionSuffix;

            try
            {
                if (!File.Exists(rescuePath))
                {
                    TryDeleteFile(transactionPath);
                    return true;
                }

                List<string> rescueLines = ReadAllTrimmedUsageLines(rescuePath);
                List<string> validLines = new List<string>();
                List<string> invalidLines = new List<string>();

                for (int i = 0; i < rescueLines.Count; i++)
                {
                    TrafficUsageRecord record;
                    if (TryParseRecord(rescueLines[i], out record))
                    {
                        validLines.Add(rescueLines[i]);
                    }
                    else
                    {
                        invalidLines.Add(rescueLines[i]);
                    }
                }

                if (validLines.Count == 0)
                {
                    // Nichts Uebernehmbares: unlesbare Zeilen bleiben erhalten, keine Transaktion noetig.
                    TryDeleteFile(transactionPath);

                    if (invalidLines.Count == 0)
                    {
                        TryDeleteFile(rescuePath);
                    }
                    else
                    {
                        AppLog.WarnOnce(
                            "traffic-usage-rescue-invalid-lines",
                            string.Format(
                                "{0} unlesbare Zeilen bleiben in der Rettungsdatei '{1}' erhalten.",
                                invalidLines.Count,
                                rescuePath));
                    }

                    return true;
                }

                string usagePath = GetUsageFilePath();
                byte[] payload = BuildRescuePayload(validLines);
                string payloadHash = ComputePayloadHash(payload);
                RescueTransaction transaction;

                if (TryReadRescueTransaction(transactionPath, out transaction) &&
                    transaction.LineCount == validLines.Count &&
                    transaction.PayloadBytes == payload.Length &&
                    string.Equals(transaction.PayloadHash, payloadHash, StringComparison.Ordinal))
                {
                    if (transaction.TargetOffset >= 0L &&
                        IsPayloadPresentAtOffset(usagePath, transaction.TargetOffset, payload, payloadHash))
                    {
                        // Der Anhang dieser Transaktion ist nachweislich vorhanden.
                        this.RequestRotationIfImportedRecordsAreOld(validLines);
                        return this.CompleteRescueImport(rescuePath, transactionPath, invalidLines);
                    }
                }
                else
                {
                    AppLog.WarnOnce(
                        "traffic-usage-rescue-without-transaction",
                        "Fuer die Rettungsdatei liegt keine gueltige Transaktionsinformation vor; die Datensaetze werden vollstaendig angehaengt.");
                }

                EnsureUsageDirectoryExists();

                bool needsLeadingLineBreak;
                long targetOffset = GetAppendOffset(usagePath, out needsLeadingLineBreak);
                WriteRescueTransaction(
                    transactionPath,
                    validLines.Count,
                    payload.Length,
                    payloadHash,
                    targetOffset);

                AppendPayloadAtomic(usagePath, payload, needsLeadingLineBreak);

                if (!IsPayloadPresentAtOffset(usagePath, targetOffset, payload, payloadHash))
                {
                    AppLog.WarnOnce(
                        "traffic-usage-rescue-verify-failed",
                        "Uebernommene Verbrauchsdaten konnten in der Verbrauchsdatei nicht nachgewiesen werden; die Rettungsdatei bleibt erhalten.");
                    return false;
                }

                this.RequestRotationIfImportedRecordsAreOld(validLines);
                return this.CompleteRescueImport(rescuePath, transactionPath, invalidLines);
            }
            catch (Exception ex)
            {
                AppLog.WarnOnce(
                    "traffic-usage-rescue-import-failed",
                    string.Format(
                        "Die Rettungsdatei '{0}' konnte nicht uebernommen werden; sie bleibt fuer einen weiteren Versuch erhalten.",
                        rescuePath),
                    ex);
                return false;
            }
        }

        private bool CompleteRescueImport(string rescuePath, string transactionPath, List<string> invalidLines)
        {
            if (invalidLines.Count == 0)
            {
                if (!TryDeleteFile(rescuePath))
                {
                    // Die Rettungsdatei ist noch gesperrt: Die Transaktionsdatei bleibt als
                    // Nachweis erhalten, damit ein spaeterer Versuch nicht doppelt anhaengt.
                    AppLog.WarnOnce(
                        "traffic-usage-rescue-delete-failed",
                        string.Format(
                            "Die Rettungsdatei '{0}' konnte nach der Uebernahme nicht entfernt werden; die Transaktionsinformation bleibt erhalten.",
                            rescuePath));
                    return false;
                }
            }
            else
            {
                // Unlesbare Zeilen bleiben erhalten, damit nichts stillschweigend verschwindet.
                AtomicWriteAllLines(rescuePath, invalidLines);
                AppLog.WarnOnce(
                    "traffic-usage-rescue-invalid-lines",
                    string.Format(
                        "{0} unlesbare Zeilen bleiben in der Rettungsdatei '{1}' erhalten.",
                        invalidLines.Count,
                        rescuePath));
            }

            TryDeleteFile(transactionPath);
            return true;
        }

        /// <summary>
        /// Loescht eine Datei und meldet, ob sie danach wirklich weg ist.
        /// </summary>
        private static bool TryDeleteFile(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return true;
            }

            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }

                return !File.Exists(path);
            }
            catch (Exception ex)
            {
                AppLog.WarnOnce(
                    "traffic-usage-file-delete-failed",
                    string.Format("Datei konnte nicht geloescht werden: '{0}'.", path),
                    ex);
                return false;
            }
        }

        private static string CreateUniqueRescueFilePath()
        {
            string directoryPath = GetUsageBaseDirectory();
            string baseName = Path.GetFileNameWithoutExtension(UsageRescueFileName);
            string extension = Path.GetExtension(UsageRescueFileName);

            for (int attempt = 0; attempt < 100; attempt++)
            {
                string candidatePath = Path.Combine(
                    directoryPath,
                    string.Format(
                        CultureInfo.InvariantCulture,
                        "{0}.{1}{2}",
                        baseName,
                        Guid.NewGuid().ToString("N").Substring(0, 12),
                        extension));

                if (!File.Exists(candidatePath))
                {
                    int openRescueFiles = EnumerateRescueFilePaths().Count;
                    if (openRescueFiles > 0)
                    {
                        AppLog.WarnOnce(
                            "traffic-usage-rescue-generations",
                            string.Format(
                                CultureInfo.InvariantCulture,
                                "{0} weitere Rettungsdatei(en) sind offen; fuer diese Daten wird eine neue Generation angelegt.",
                                openRescueFiles));
                    }

                    return candidatePath;
                }
            }

            throw new IOException("Es konnte kein freier Dateiname fuer die Rettungsdatei gefunden werden.");
        }

        private static byte[] BuildRescuePayload(List<string> lines)
        {
            StringBuilder builder = new StringBuilder();
            for (int i = 0; i < lines.Count; i++)
            {
                builder.Append(lines[i]);
                builder.Append("\r\n");
            }

            return new UTF8Encoding(false).GetBytes(builder.ToString());
        }

        private static string ComputePayloadHash(byte[] payload)
        {
            using (SHA256 sha256 = SHA256.Create())
            {
                byte[] hash = sha256.ComputeHash(payload);
                StringBuilder builder = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++)
                {
                    builder.Append(hash[i].ToString("x2", CultureInfo.InvariantCulture));
                }

                return builder.ToString();
            }
        }

        /// <summary>
        /// Liefert die Byteposition, an der der naechste Anhang beginnt. Fehlt am Dateiende
        /// ein Zeilenumbruch, wird ein CRLF vorangestellt und in der Position beruecksichtigt.
        /// </summary>
        private static long GetAppendOffset(string path, out bool needsLeadingLineBreak)
        {
            needsLeadingLineBreak = false;

            if (!File.Exists(path))
            {
                return 0L;
            }

            using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                long length = stream.Length;
                if (length <= 0L)
                {
                    return 0L;
                }

                stream.Seek(-1L, SeekOrigin.End);
                int lastByte = stream.ReadByte();
                if (lastByte != '\n' && lastByte != '\r')
                {
                    needsLeadingLineBreak = true;
                    return length + 2L;
                }

                return length;
            }
        }

        private static void AppendPayloadAtomic(string path, byte[] payload, bool needsLeadingLineBreak)
        {
            if (string.IsNullOrWhiteSpace(path) || payload == null)
            {
                return;
            }

            EnsurePortablePathAllowed(path, "Verbrauchsdatei");

            string directoryPath = Path.GetDirectoryName(path);
            if (!string.IsNullOrWhiteSpace(directoryPath))
            {
                Directory.CreateDirectory(directoryPath);
            }

            string tempPath = string.Format(
                CultureInfo.InvariantCulture,
                "{0}.{1}.tmp",
                path,
                Guid.NewGuid().ToString("N"));

            try
            {
                FileRetry.Execute("usage-write-rescue-payload", delegate
                {
                    using (FileStream tempStream = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        if (File.Exists(path))
                        {
                            using (FileStream sourceStream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                            {
                                sourceStream.CopyTo(tempStream);
                            }
                        }

                        if (needsLeadingLineBreak)
                        {
                            tempStream.WriteByte((byte)'\r');
                            tempStream.WriteByte((byte)'\n');
                        }

                        tempStream.Write(payload, 0, payload.Length);
                    }
                });

                AtomicReplaceFile(tempPath, path);
            }
            finally
            {
                DeleteIfExists(tempPath);
            }
        }

        private static bool IsPayloadPresentAtOffset(string path, long offset, byte[] payload, string payloadHash)
        {
            if (offset < 0L || payload == null || payload.Length == 0 || !File.Exists(path))
            {
                return false;
            }

            using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                if (stream.Length < offset + payload.Length)
                {
                    return false;
                }

                stream.Seek(offset, SeekOrigin.Begin);
                byte[] buffer = new byte[payload.Length];
                int totalRead = 0;
                while (totalRead < buffer.Length)
                {
                    int read = stream.Read(buffer, totalRead, buffer.Length - totalRead);
                    if (read <= 0)
                    {
                        return false;
                    }

                    totalRead += read;
                }

                return string.Equals(ComputePayloadHash(buffer), payloadHash, StringComparison.Ordinal);
            }
        }

        private static bool TryReadRescueTransaction(string path, out RescueTransaction transaction)
        {
            transaction = new RescueTransaction();
            transaction.TargetOffset = -1L;

            if (!File.Exists(path))
            {
                return false;
            }

            int lineCount = -1;
            int payloadBytes = -1;
            string payloadHash = null;
            long targetOffset = -1L;

            string[] lines = ReadAllTrimmedUsageLines(path).ToArray();
            for (int i = 0; i < lines.Length; i++)
            {
                int splitIndex = lines[i].IndexOf('=');
                if (splitIndex <= 0)
                {
                    continue;
                }

                string key = lines[i].Substring(0, splitIndex).Trim();
                string value = lines[i].Substring(splitIndex + 1).Trim();

                if (string.Equals(key, "lineCount", StringComparison.OrdinalIgnoreCase))
                {
                    int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out lineCount);
                }
                else if (string.Equals(key, "payloadBytes", StringComparison.OrdinalIgnoreCase))
                {
                    int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out payloadBytes);
                }
                else if (string.Equals(key, "payloadSha256", StringComparison.OrdinalIgnoreCase))
                {
                    payloadHash = value;
                }
                else if (string.Equals(key, "targetOffset", StringComparison.OrdinalIgnoreCase))
                {
                    long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out targetOffset);
                }
            }

            if (lineCount <= 0 || payloadBytes <= 0 || string.IsNullOrWhiteSpace(payloadHash))
            {
                return false;
            }

            transaction.LineCount = lineCount;
            transaction.PayloadBytes = payloadBytes;
            transaction.PayloadHash = payloadHash;
            transaction.TargetOffset = targetOffset;
            return true;
        }

        private static void WriteRescueTransaction(string path, int lineCount, int payloadBytes, string payloadHash, long targetOffset)
        {
            AtomicWriteAllLines(
                path,
                new string[]
                {
                    "version=1",
                    string.Format(CultureInfo.InvariantCulture, "lineCount={0}", lineCount),
                    string.Format(CultureInfo.InvariantCulture, "payloadBytes={0}", payloadBytes),
                    "payloadSha256=" + payloadHash,
                    string.Format(CultureInfo.InvariantCulture, "targetOffset={0}", targetOffset)
                });
        }

        private struct RescueTransaction
        {
            public int LineCount;
            public int PayloadBytes;
            public string PayloadHash;
            public long TargetOffset;
        }

        private static List<string> ReadAllTrimmedUsageLines(string path)
        {
            List<string> lines = new List<string>();

            using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (StreamReader reader = new StreamReader(stream, new UTF8Encoding(false), true))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    string trimmedLine = line.Trim();
                    if (trimmedLine.Length > 0)
                    {
                        lines.Add(trimmedLine);
                    }
                }
            }

            return lines;
        }

        public bool ClearAll()
        {
            lock (this.operationGate)
            {
                return this.ClearAllLocked();
            }
        }

        private bool ClearAllLocked()
        {
            List<string> pendingBackup;
            lock (this.syncRoot)
            {
                pendingBackup = new List<string>(this.pendingLines);
                this.pendingLines.Clear();
            }

            try
            {
                string activePath = GetUsageFilePath();
                string archivePath = GetUsageArchiveFilePath();
                List<DeleteBackupEntry> deleteBackups = new List<DeleteBackupEntry>();

                try
                {
                    MoveToDeleteBackupIfExists(activePath, deleteBackups);
                    MoveToDeleteBackupIfExists(archivePath, deleteBackups);

                    foreach (string rescueFilePath in EnumerateRescueFilePaths())
                    {
                        MoveToDeleteBackupIfExists(rescueFilePath, deleteBackups);
                        MoveToDeleteBackupIfExists(rescueFilePath + UsageRescueTransactionSuffix, deleteBackups);
                    }

                    foreach (string compressedArchivePath in EnumerateCompressedArchiveFilePaths())
                    {
                        MoveToDeleteBackupIfExists(compressedArchivePath, deleteBackups);
                    }
                }
                catch
                {
                    RestoreDeleteBackups(deleteBackups);
                    throw;
                }

                try
                {
                    DeleteDeleteBackups(deleteBackups);
                }
                catch
                {
                    RestoreDeleteBackups(deleteBackups);
                    throw;
                }

                return true;
            }
            catch (Exception ex)
            {
                lock (this.syncRoot)
                {
                    this.pendingLines.InsertRange(0, pendingBackup);
                }

                AppLog.WarnOnce(
                    "traffic-usage-clear-failed",
                    string.Format(
                        "Verbrauchsdaten konnten nicht aus '{0}' bzw. '{1}' geloescht werden.",
                        GetUsageFilePath(),
                        GetUsageArchiveFilePath()),
                    ex);
                return false;
            }
        }

        public TrafficUsageSummaries GetSummaries(MonitorSettings settings)
        {
            lock (this.operationGate)
            {
                return this.GetSummariesLocked(settings);
            }
        }

        private TrafficUsageSummaries GetSummariesLocked(MonitorSettings settings)
        {
            this.RunMaintenanceIfNeeded();

            string adapterKey = GetAdapterKey(settings);
            TrafficUsageSummaries summaries = new TrafficUsageSummaries();
            DateTime nowLocal = DateTime.Now;
            DateTime currentWeekStart = GetStartOfWeek(nowLocal);

            try
            {
                AppendSummariesFromCompressedArchives(adapterKey, nowLocal, currentWeekStart, summaries);
            }
            catch (Exception ex)
            {
                summaries.IsIncomplete = true;
                AppLog.WarnOnce(
                    "traffic-usage-read-compressed-failed",
                    "Komprimierte Verbrauchsarchive konnten nicht gelesen werden; die Summen sind unvollstaendig.",
                    ex);
            }

            try
            {
                string archivePath = GetUsageArchiveFilePath();
                if (File.Exists(archivePath))
                {
                    AppendSummariesFromFile(archivePath, adapterKey, nowLocal, currentWeekStart, summaries);
                }
            }
            catch (Exception ex)
            {
                summaries.IsIncomplete = true;
                AppLog.WarnOnce(
                    "traffic-usage-read-archive-failed",
                    "Das Verbrauchsarchiv konnte nicht gelesen werden; die Summen sind unvollstaendig.",
                    ex);
            }

            try
            {
                string path = GetUsageFilePath();
                if (File.Exists(path))
                {
                    AppendSummariesFromFile(path, adapterKey, nowLocal, currentWeekStart, summaries);
                }
            }
            catch (Exception ex)
            {
                summaries.IsIncomplete = true;
                AppLog.WarnOnce(
                    "traffic-usage-read-failed",
                    "Verbrauch.txt konnte nicht gelesen werden; die Summen sind unvollstaendig.",
                    ex);
            }

            lock (this.syncRoot)
            {
                for (int i = 0; i < this.pendingLines.Count; i++)
                {
                    TrafficUsageRecord record;
                    if (!TryParseRecord(this.pendingLines[i], out record))
                    {
                        continue;
                    }

                    if (!string.Equals(record.AdapterKey, adapterKey, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    AccumulateSummaries(record, nowLocal, currentWeekStart, summaries);
                }
            }

            return summaries;
        }

        /// <summary>
        /// Exportiert die Verbrauchsdaten als CSV. Wird von den Regressionstests genutzt;
        /// der Fenster-Export auf demselben Schutz (Zielpruefung, atomares Schreiben).
        /// </summary>
        internal bool ExportCsv(MonitorSettings settings, string adapterDisplayName, string targetPath)
        {
            lock (this.operationGate)
            {
                return this.ExportCsvLocked(settings, adapterDisplayName, targetPath);
            }
        }

        private bool ExportCsvLocked(MonitorSettings settings, string adapterDisplayName, string targetPath)
        {
            if (string.IsNullOrWhiteSpace(targetPath))
            {
                return false;
            }

            if (IsInternalUsagePath(targetPath))
            {
                AppLog.WarnOnce(
                    "traffic-usage-export-target-conflicts-with-usage-storage",
                    string.Format(
                        "Verbrauchsdaten-Export nach '{0}' wurde blockiert, weil das Ziel mit einer internen Verbrauchsdatei kollidiert.",
                        targetPath));
                return false;
            }

            string adapterKey = GetAdapterKey(settings);
            List<string> lines = new List<string>();
            lines.Add("TimestampUtc;AdapterId;AdapterName;DownloadBytes;UploadBytes");

            try
            {
                this.RunMaintenanceIfNeeded();
                AppendCsvLinesFromCompressedArchives(adapterKey, adapterDisplayName, lines);
                AppendCsvLinesFromFile(GetUsageArchiveFilePath(), adapterKey, adapterDisplayName, lines);
                AppendCsvLinesFromFile(GetUsageFilePath(), adapterKey, adapterDisplayName, lines);

                lock (this.syncRoot)
                {
                    for (int i = 0; i < this.pendingLines.Count; i++)
                    {
                        TrafficUsageRecord record;
                        if (!TryParseRecord(this.pendingLines[i], out record))
                        {
                            continue;
                        }

                        if (!string.Equals(record.AdapterKey, adapterKey, StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        lines.Add(ToCsvLine(record, adapterDisplayName));
                    }
                }

                string directoryPath = Path.GetDirectoryName(targetPath);
                if (!string.IsNullOrWhiteSpace(directoryPath))
                {
                    Directory.CreateDirectory(directoryPath);
                }

                WriteLinesAtomically(targetPath, lines);

                return true;
            }
            catch (Exception ex)
            {
                AppLog.WarnOnce(
                    "traffic-usage-export-failed",
                    string.Format("Verbrauchsdaten konnten nicht nach '{0}' exportiert werden.", targetPath),
                    ex);
                return false;
            }
        }

        public static string GetUsageFilePath()
        {
            return Path.Combine(GetUsageBaseDirectory(), UsageFileName);
        }

        public static string GetUsageArchiveFilePath()
        {
            return Path.Combine(GetUsageBaseDirectory(), UsageArchiveFileName);
        }

        public static string GetUsageRescueFilePath()
        {
            return Path.Combine(GetUsageBaseDirectory(), UsageRescueFileName);
        }

        public static string GetUsageRescueTransactionFilePath()
        {
            return GetUsageRescueFilePath() + UsageRescueTransactionSuffix;
        }

        /// <summary>
        /// Liefert alle noch offenen Rettungsdateien (aeltere und neue Generationen).
        /// </summary>
        public static List<string> EnumerateRescueFilePaths()
        {
            List<string> rescuePaths = new List<string>();
            string directoryPath = GetUsageBaseDirectory();

            if (string.IsNullOrWhiteSpace(directoryPath) || !Directory.Exists(directoryPath))
            {
                return rescuePaths;
            }

            string[] foundPaths = Directory.GetFiles(
                directoryPath,
                UsageRescueFilePattern,
                SearchOption.TopDirectoryOnly);
            Array.Sort(foundPaths, StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < foundPaths.Length; i++)
            {
                if (!foundPaths[i].EndsWith(UsageRescueTransactionSuffix, StringComparison.OrdinalIgnoreCase))
                {
                    rescuePaths.Add(foundPaths[i]);
                }
            }

            return rescuePaths;
        }

        /// <summary>
        /// Beschreibt den Datenverlust, wenn beim Beenden nicht gespeichert werden konnte.
        /// </summary>
        public static string DescribeUnstoredUsage(int pendingRecords)
        {
            if (pendingRecords > 0)
            {
                return string.Format(
                    "{0} Verbrauchssaetze konnten beim Beenden nicht gespeichert werden und gehen verloren.",
                    pendingRecords);
            }

            return "Die Verbrauchsdaten konnten beim Beenden nicht sicher gespeichert werden.";
        }

        public static string GetAdapterKey(MonitorSettings settings)
        {
            string adapterKey = NetworkSnapshot.ResolveAdapterKey(settings);
            if (string.IsNullOrEmpty(adapterKey) || adapterKey.IndexOf('|') < 0)
            {
                return adapterKey;
            }

            // Das Datensatzformat ist '|'-getrennt; ein Trennzeichen im Schluessel wuerde
            // jede Zeile unlesbar machen.
            return adapterKey.Replace('|', '_');
        }

        private static bool TryParseRecord(string line, out TrafficUsageRecord record)
        {
            record = default(TrafficUsageRecord);

            if (string.IsNullOrWhiteSpace(line))
            {
                return false;
            }

            string[] parts = line.Split('|');
            if (parts.Length != 4)
            {
                return false;
            }

            DateTime timestampUtc;
            if (!DateTime.TryParse(
                parts[0].Trim(),
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out timestampUtc))
            {
                return false;
            }

            long downloadBytes;
            if (!long.TryParse(parts[2].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out downloadBytes))
            {
                return false;
            }

            long uploadBytes;
            if (!long.TryParse(parts[3].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out uploadBytes))
            {
                return false;
            }

            record = new TrafficUsageRecord(
                timestampUtc,
                parts[1].Trim(),
                Math.Max(0L, downloadBytes),
                Math.Max(0L, uploadBytes));
            return true;
        }

        private static bool IsActiveUsageFileTooLarge(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return false;
            }

            try
            {
                if (!File.Exists(path))
                {
                    return false;
                }

                FileInfo info = new FileInfo(path);
                return info.Length >= MaxActiveUsageFileBytes;
            }
            catch (Exception ex)
            {
                AppLog.WarnOnce(
                    "usage-size-check-failed",
                    "Usage file size check failed.",
                    ex);
                return false;
            }
        }

        /// <summary>
        /// Prueft mit guenstigen Zustandsabfragen, ob eine Rotation ueberhaupt etwas
        /// archivieren koennte. Nur dann wird die Datei vollstaendig gelesen.
        /// </summary>
        private bool NeedsActiveFileRotation()
        {
            string activePath = GetUsageFilePath();

            if (!File.Exists(activePath))
            {
                return false;
            }

            try
            {
                if (new FileInfo(activePath).Length <= 0L)
                {
                    return false;
                }
            }
            catch (Exception ex)
            {
                AppLog.WarnOnce(
                    "usage-size-check-failed",
                    "Usage file size check failed.",
                    ex);
            }

            if (this.rotationRequestedAfterImport != 0)
            {
                // Nach einer Uebernahme koennen aeltere Zeilen am Dateiende stehen.
                return true;
            }

            DateTime retentionStartLocal = GetRetentionStartLocal(DateTime.Now);
            DateTime? firstTimestampUtc = TryReadFirstUsageTimestampUtc(activePath);

            if (firstTimestampUtc.HasValue)
            {
                // Die Datei wird fortlaufend angehaengt; die erste Zeile ist die aelteste.
                if (firstTimestampUtc.Value.ToLocalTime() < retentionStartLocal)
                {
                    return true;
                }

                // Uebergrosse Dateien werden weiterhin im 12-h-Takt geprueft, damit
                // nachtraeglich angehaengte aeltere Zeilen nicht liegen bleiben.
                return IsActiveUsageFileTooLarge(activePath);
            }

            // Leere oder nicht lesbare erste Zeile: konservativ pruefen.
            return true;
        }

        private bool NeedsArchiveCompression()
        {
            try
            {
                string archivePath = GetUsageArchiveFilePath();
                if (!File.Exists(archivePath))
                {
                    return false;
                }

                return new FileInfo(archivePath).Length > 0L;
            }
            catch (Exception ex)
            {
                AppLog.WarnOnce(
                    "usage-archive-size-check-failed",
                    "Usage archive size check failed.",
                    ex);
                return true;
            }
        }

        private static DateTime? TryReadFirstUsageTimestampUtc(string path)
        {
            try
            {
                using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (StreamReader reader = new StreamReader(stream, new UTF8Encoding(false), true))
                {
                    string line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        string trimmedLine = line.Trim();
                        if (trimmedLine.Length == 0)
                        {
                            continue;
                        }

                        TrafficUsageRecord record;
                        if (TryParseRecord(trimmedLine, out record))
                        {
                            return record.TimestampUtc;
                        }

                        return null;
                    }
                }
            }
            catch (Exception ex)
            {
                AppLog.WarnOnce(
                    "usage-first-line-check-failed",
                    "Die erste Zeile der Verbrauchsdatei konnte nicht gelesen werden.",
                    ex);
            }

            return null;
        }

        private void RunMaintenanceIfNeeded()
        {
            // Eine offene Uebernahme-Transaktion darf nicht durch Rotation verschoben werden:
            // der Nachweis arbeitet mit einer absoluten Byteposition in der Verbrauchsdatei.
            if (File.Exists(GetUsageRescueTransactionFilePath()))
            {
                if (IsActiveUsageFileTooLarge(GetUsageFilePath()))
                {
                    AppLog.WarnOnce(
                        "traffic-usage-maintenance-blocked-by-rescue",
                        "Die Wartung der Verbrauchsdatei ist wegen einer offenen Rettungstransaktion ausgesetzt; die aktive Datei waechst bis zum Abschluss der Uebernahme weiter.");
                }

                // Die Verdichtung des Archivs beruehrt die aktive Datei nicht und ist daher
                // auch bei offener Transaktion zulaessig. Ohne diese Ausnahme bliebe das
                // Archiv dauerhaft unverdichtet, wenn eine Uebernahme haengt.
                DateTime nowBlockedUtc = DateTime.UtcNow;
                if (nowBlockedUtc >= this.nextBlockedCompressionUtc)
                {
                    this.nextBlockedCompressionUtc = nowBlockedUtc.AddMinutes(BlockedMaintenanceRetryMinutes);
                    if (this.NeedsArchiveCompression())
                    {
                        this.CompressArchiveUsageFiles();
                    }
                }

                return;
            }

            bool rotationRequired = this.rotationRequestedAfterImport != 0;
            DateTime nowUtc = DateTime.UtcNow;
            if (!rotationRequired &&
                this.lastMaintenanceUtc != DateTime.MinValue &&
                (nowUtc - this.lastMaintenanceUtc).TotalHours < 12D)
            {
                return;
            }

            bool rotationSucceeded = true;
            if (this.NeedsActiveFileRotation())
            {
                rotationSucceeded = this.RotateActiveUsageFile();
            }

            bool compressionSucceeded = true;
            if (rotationSucceeded && this.NeedsArchiveCompression())
            {
                compressionSucceeded = this.CompressArchiveUsageFiles();
            }

            if (rotationSucceeded && compressionSucceeded)
            {
                this.lastMaintenanceUtc = nowUtc;
                this.rotationRequestedAfterImport = 0;
            }
        }

        private void RequestRotationIfImportedRecordsAreOld(List<string> lines)
        {
            if (this.ContainsRecordsOlderThanRetention(lines))
            {
                this.rotationRequestedAfterImport = 1;
            }
        }

        private bool ContainsRecordsOlderThanRetention(List<string> lines)
        {
            if (lines == null || lines.Count == 0)
            {
                return false;
            }

            DateTime retentionStartLocal = GetRetentionStartLocal(DateTime.Now);

            for (int i = 0; i < lines.Count; i++)
            {
                TrafficUsageRecord record;
                if (TryParseRecord(lines[i], out record) &&
                    record.TimestampUtc.ToLocalTime() < retentionStartLocal)
                {
                    return true;
                }
            }

            return false;
        }

        private bool RotateActiveUsageFile()
        {
            string activePath = GetUsageFilePath();
            if (!File.Exists(activePath))
            {
                return true;
            }

            Interlocked.Increment(ref this.rotationScanCount);
            try
            {
                Interlocked.Add(ref this.rotationScanBytes, new FileInfo(activePath).Length);
            }
            catch (Exception ex)
            {
                AppLog.WarnOnce(
                    "usage-rotation-scan-size-failed",
                    "Die Groesse der Verbrauchsdatei konnte nicht ermittelt werden.",
                    ex);
            }

            DateTime retentionStartLocal = GetRetentionStartLocal(DateTime.Now);
            List<string> retainedLines = new List<string>();
            List<string> archivedLines = new List<string>();
            int invalidLineCount = 0;

            try
            {
                foreach (string line in File.ReadLines(activePath))
                {
                    TrafficUsageRecord record;
                    if (!TryParseRecord(line, out record))
                    {
                        // Unlesbare Zeilen wandern wie alte Datensaetze ins Archiv: Sie bleiben
                        // als Rohdaten erhalten, blockieren aber nicht dauerhaft die aktive Datei.
                        archivedLines.Add(line);
                        invalidLineCount++;
                        continue;
                    }

                    if (record.TimestampUtc.ToLocalTime() < retentionStartLocal)
                    {
                        archivedLines.Add(line);
                    }
                    else
                    {
                        retainedLines.Add(line);
                    }
                }

                if (archivedLines.Count == 0)
                {
                    return true;
                }

                EnsureUsageDirectoryExists();
                string archivePath = GetUsageArchiveFilePath();
                string activeBackupPath = CreateDeleteBackupPath(activePath);
                string archiveBackupPath = CreateDeleteBackupPath(archivePath);
                bool archiveExisted = File.Exists(archivePath);

                File.Copy(activePath, activeBackupPath, true);
                if (archiveExisted)
                {
                    File.Copy(archivePath, archiveBackupPath, true);
                }

                try
                {
                    AtomicAppendAllLines(archivePath, archivedLines);
                    AtomicWriteAllLines(activePath, retainedLines);

                    if (invalidLineCount > 0)
                    {
                        AppLog.Warn(
                            string.Format(
                                CultureInfo.InvariantCulture,
                                "{0} unlesbare Zeile(n) wurden aus der aktiven Verbrauchsdatei ins Archiv verschoben. Datei='{1}'.",
                                invalidLineCount,
                                archivePath));
                    }

                    return true;
                }
                catch
                {
                    File.Copy(activeBackupPath, activePath, true);

                    if (archiveExisted)
                    {
                        File.Copy(archiveBackupPath, archivePath, true);
                    }
                    else
                    {
                        DeleteIfExists(archivePath);
                    }

                    throw;
                }
                finally
                {
                    DeleteIfExists(activeBackupPath);
                    DeleteIfExists(archiveBackupPath);
                }
            }
            catch (Exception ex)
            {
                AppLog.WarnOnce(
                    "traffic-usage-maintenance-failed",
                    string.Format("Verbrauchslog konnte nicht rotiert werden. Datei='{0}'.", activePath),
                    ex);
                return false;
            }
        }

        private bool CompressArchiveUsageFiles()
        {
            string archivePath = GetUsageArchiveFilePath();
            if (!File.Exists(archivePath))
            {
                return true;
            }

            Dictionary<string, List<string>> monthlyLinesByTargetPath = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            List<string> retainedArchiveLines = new List<string>();

            try
            {
                foreach (string line in File.ReadLines(archivePath))
                {
                    TrafficUsageRecord record;
                    if (!TryParseRecord(line, out record))
                    {
                        retainedArchiveLines.Add(line);
                        continue;
                    }

                    string targetPath = GetCompressedArchiveFilePath(record.TimestampUtc.ToLocalTime());
                    List<string> targetLines;
                    if (!monthlyLinesByTargetPath.TryGetValue(targetPath, out targetLines))
                    {
                        targetLines = new List<string>();
                        monthlyLinesByTargetPath[targetPath] = targetLines;
                    }

                    targetLines.Add(line);
                }

                if (monthlyLinesByTargetPath.Count == 0)
                {
                    return true;
                }

                EnsureUsageDirectoryExists();

                Dictionary<string, string> backupPathsByTargetPath = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                Dictionary<string, bool> targetExistedByPath = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
                string archiveBackupPath = CreateDeleteBackupPath(archivePath);

                try
                {
                    File.Copy(archivePath, archiveBackupPath, true);

                    foreach (KeyValuePair<string, List<string>> entry in monthlyLinesByTargetPath)
                    {
                        string targetPath = entry.Key;
                        bool targetExists = File.Exists(targetPath);
                        targetExistedByPath[targetPath] = targetExists;

                        string backupPath = CreateDeleteBackupPath(targetPath);
                        backupPathsByTargetPath[targetPath] = backupPath;

                        if (targetExists)
                        {
                            File.Copy(targetPath, backupPath, true);
                        }
                    }

                    foreach (KeyValuePair<string, List<string>> entry in monthlyLinesByTargetPath)
                    {
                        List<string> existingLines = ReadCompressedArchiveLines(entry.Key);
                        List<string> mergedLines = MergeUniqueLines(existingLines, entry.Value);
                        WriteCompressedArchiveLines(entry.Key, mergedLines);
                    }

                    if (retainedArchiveLines.Count > 0)
                    {
                        AtomicWriteAllLines(archivePath, retainedArchiveLines);
                    }
                    else
                    {
                        DeleteIfExists(archivePath);
                    }

                    return true;
                }
                catch
                {
                    if (File.Exists(archiveBackupPath))
                    {
                        File.Copy(archiveBackupPath, archivePath, true);
                    }

                    foreach (KeyValuePair<string, string> entry in backupPathsByTargetPath)
                    {
                        bool targetExisted;
                        if (targetExistedByPath.TryGetValue(entry.Key, out targetExisted) && targetExisted)
                        {
                            if (File.Exists(entry.Value))
                            {
                                File.Copy(entry.Value, entry.Key, true);
                            }
                        }
                        else
                        {
                            DeleteIfExists(entry.Key);
                        }
                    }

                    throw;
                }
                finally
                {
                    DeleteIfExists(archiveBackupPath);

                    foreach (string backupPath in backupPathsByTargetPath.Values)
                    {
                        DeleteIfExists(backupPath);
                    }
                }
            }
            catch (Exception ex)
            {
                AppLog.WarnOnce(
                    "traffic-usage-archive-compress-failed",
                    string.Format("Verbrauchsarchiv konnte nicht komprimiert werden. Datei='{0}'.", archivePath),
                    ex);
                return false;
            }
        }

        private static void AppendCsvLinesFromFile(
            string path,
            string adapterKey,
            string adapterDisplayName,
            List<string> lines)
        {
            if (lines == null || !File.Exists(path))
            {
                return;
            }

            int invalidLineCount = 0;
            foreach (string line in File.ReadLines(path))
            {
                TrafficUsageRecord record;
                if (!TryParseRecord(line, out record))
                {
                    invalidLineCount++;
                    continue;
                }

                if (!string.Equals(record.AdapterKey, adapterKey, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                lines.Add(ToCsvLine(record, adapterDisplayName));
            }

            WarnIfUsageFileContainsInvalidRecords(path, invalidLineCount);
        }

        private static void AppendCsvLinesFromCompressedArchives(
            string adapterKey,
            string adapterDisplayName,
            List<string> lines)
        {
            foreach (string path in EnumerateCompressedArchiveFilePaths())
            {
                foreach (string line in ReadCompressedArchiveLines(path))
                {
                    TrafficUsageRecord record;
                    if (!TryParseRecord(line, out record))
                    {
                        continue;
                    }

                    if (!string.Equals(record.AdapterKey, adapterKey, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    lines.Add(ToCsvLine(record, adapterDisplayName));
                }
            }
        }

        private static void AppendSummariesFromFile(
            string path,
            string adapterKey,
            DateTime nowLocal,
            DateTime currentWeekStart,
            TrafficUsageSummaries summaries)
        {
            int invalidLineCount = 0;
            foreach (string line in File.ReadLines(path))
            {
                TrafficUsageRecord record;
                if (!TryParseRecord(line, out record))
                {
                    invalidLineCount++;
                    continue;
                }

                if (!string.Equals(record.AdapterKey, adapterKey, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                AccumulateSummaries(record, nowLocal, currentWeekStart, summaries);
            }

            WarnIfUsageFileContainsInvalidRecords(path, invalidLineCount);
        }

        private static void WarnIfUsageFileContainsInvalidRecords(string path, int invalidLineCount)
        {
            if (string.IsNullOrWhiteSpace(path) || invalidLineCount <= 0)
            {
                return;
            }

            AppLog.WarnOnce(
                "traffic-usage-invalid-lines-" + path,
                string.Format(
                    CultureInfo.InvariantCulture,
                    "Verbrauchsdatei enthaelt {0} ungueltige Zeile(n), gueltige Zeilen werden weiter verwendet. Datei='{1}'.",
                    invalidLineCount,
                    path));
        }

        private static void AppendSummariesFromCompressedArchives(
            string adapterKey,
            DateTime nowLocal,
            DateTime currentWeekStart,
            TrafficUsageSummaries summaries)
        {
            foreach (string path in EnumerateCompressedArchiveFilePaths())
            {
                List<string> archiveLines;
                try
                {
                    archiveLines = ReadCompressedArchiveLines(path);
                }
                catch (Exception ex)
                {
                    // Ein defektes Archiv darf die uebrigen Quellen nicht mit ausblenden.
                    summaries.IsIncomplete = true;
                    AppLog.WarnOnce(
                        "traffic-usage-read-compressed-file-failed-" + path,
                        string.Format(
                            CultureInfo.InvariantCulture,
                            "Das komprimierte Verbrauchsarchiv '{0}' konnte nicht gelesen werden; die Summen sind unvollstaendig.",
                            path),
                        ex);
                    continue;
                }

                foreach (string line in archiveLines)
                {
                    TrafficUsageRecord record;
                    if (!TryParseRecord(line, out record))
                    {
                        continue;
                    }

                    if (!string.Equals(record.AdapterKey, adapterKey, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    AccumulateSummaries(record, nowLocal, currentWeekStart, summaries);
                }
            }
        }

        private static void AccumulateSummaries(
            TrafficUsageRecord record,
            DateTime nowLocal,
            DateTime currentWeekStart,
            TrafficUsageSummaries summaries)
        {
            if (summaries == null)
            {
                return;
            }

            DateTime localTimestamp = record.TimestampUtc.ToLocalTime();

            if (localTimestamp.Date == nowLocal.Date)
            {
                summaries.Daily.DownloadBytes = SafeAdd(summaries.Daily.DownloadBytes, record.DownloadBytes);
                summaries.Daily.UploadBytes = SafeAdd(summaries.Daily.UploadBytes, record.UploadBytes);
            }

            if (GetStartOfWeek(localTimestamp) == currentWeekStart)
            {
                summaries.Weekly.DownloadBytes = SafeAdd(summaries.Weekly.DownloadBytes, record.DownloadBytes);
                summaries.Weekly.UploadBytes = SafeAdd(summaries.Weekly.UploadBytes, record.UploadBytes);
            }

            if (localTimestamp.Year == nowLocal.Year && localTimestamp.Month == nowLocal.Month)
            {
                summaries.Monthly.DownloadBytes = SafeAdd(summaries.Monthly.DownloadBytes, record.DownloadBytes);
                summaries.Monthly.UploadBytes = SafeAdd(summaries.Monthly.UploadBytes, record.UploadBytes);
            }
        }

        private static string ToCsvLine(TrafficUsageRecord record, string adapterDisplayName)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "{0};{1};{2};{3};{4}",
                EscapeCsvValue(record.TimestampUtc.ToString("o", CultureInfo.InvariantCulture)),
                EscapeCsvValue(record.AdapterKey),
                EscapeCsvValue(adapterDisplayName ?? string.Empty),
                record.DownloadBytes,
                record.UploadBytes);
        }

        private static string EscapeCsvValue(string value)
        {
            // Eine Implementierung fuer alle Exporte (M-26/N-64).
            return TrafficUsageFormatter.EscapeCsvValue(value);
        }

        private static DateTime GetRetentionStartLocal(DateTime nowLocal)
        {
            DateTime currentMonthStart = new DateTime(nowLocal.Year, nowLocal.Month, 1);
            return currentMonthStart.AddDays(-7);
        }

        private static string GetCompressedArchiveFilePath(DateTime localTimestamp)
        {
            string fileName = string.Format(
                CultureInfo.InvariantCulture,
                "{0}{1:yyyy-MM}{2}",
                CompressedArchiveFileNamePrefix,
                localTimestamp,
                CompressedArchiveFileNameSuffix);
            return Path.Combine(GetUsageBaseDirectory(), fileName);
        }

        private static IEnumerable<string> EnumerateCompressedArchiveFilePaths()
        {
            string directoryPath = GetUsageBaseDirectory();
            if (string.IsNullOrWhiteSpace(directoryPath) || !Directory.Exists(directoryPath))
            {
                yield break;
            }

            string[] paths = Directory.GetFiles(
                directoryPath,
                CompressedArchiveFileNamePrefix + "*" + CompressedArchiveFileNameSuffix,
                SearchOption.TopDirectoryOnly);
            Array.Sort(paths, StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < paths.Length; i++)
            {
                yield return paths[i];
            }
        }

        private static bool ConflictsWithCompressedUsageArchive(string targetPath)
        {
            if (string.IsNullOrWhiteSpace(targetPath))
            {
                return false;
            }

            foreach (string compressedArchivePath in EnumerateCompressedArchiveFilePaths())
            {
                if (ArePathsEqual(targetPath, compressedArchivePath))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Prueft, ob ein Pfad eine interne Verbrauchsdatei ist, die ein Export nicht
        /// ueberschreiben darf (aktive Datei, Archiv, Rettungsdateien, Transaktionen).
        /// </summary>
        public static bool IsInternalUsagePath(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return false;
            }

            if (ArePathsEqual(path, GetUsageFilePath()) ||
                ArePathsEqual(path, GetUsageArchiveFilePath()) ||
                ArePathsEqual(path, GetUsageRescueFilePath()) ||
                ArePathsEqual(path, GetUsageRescueTransactionFilePath()) ||
                ConflictsWithCompressedUsageArchive(path))
            {
                return true;
            }

            foreach (string rescuePath in EnumerateRescueFilePaths())
            {
                if (ArePathsEqual(path, rescuePath) ||
                    ArePathsEqual(path, rescuePath + UsageRescueTransactionSuffix))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Schreibt eine Textdatei ueber eine temporaere Datei und ersetzt das Ziel erst,
        /// wenn der Inhalt vollstaendig geschrieben ist.
        /// </summary>
        public static void WriteLinesAtomically(string targetPath, List<string> lines)
        {
            if (string.IsNullOrWhiteSpace(targetPath))
            {
                throw new ArgumentException("Zielpfad fehlt.", "targetPath");
            }

            if (lines == null)
            {
                throw new ArgumentNullException("lines");
            }

            string directoryPath = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrWhiteSpace(directoryPath))
            {
                Directory.CreateDirectory(directoryPath);
            }

            string tempPath = string.Format(
                CultureInfo.InvariantCulture,
                "{0}.tmp-{1}",
                targetPath,
                Guid.NewGuid().ToString("N"));

            try
            {
                using (StreamWriter writer = new StreamWriter(tempPath, false, new UTF8Encoding(true)))
                {
                    for (int i = 0; i < lines.Count; i++)
                    {
                        writer.WriteLine(lines[i]);
                    }
                }

                if (File.Exists(targetPath))
                {
                    try
                    {
                        File.Replace(tempPath, targetPath, null);
                    }
                    catch (PlatformNotSupportedException)
                    {
                        File.Copy(tempPath, targetPath, true);
                    }
                    catch (IOException)
                    {
                        // Manche Dateisysteme (z. B. FAT) unterstuetzen File.Replace nicht.
                        File.Copy(tempPath, targetPath, true);
                    }
                }
                else
                {
                    File.Move(tempPath, targetPath);
                }
            }
            finally
            {
                TryDeleteFile(tempPath);
            }
        }

        private static List<string> ReadCompressedArchiveLines(string path)
        {
            List<string> lines = new List<string>();
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                return lines;
            }

            using (FileStream fileStream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (GZipStream gzipStream = new GZipStream(fileStream, CompressionMode.Decompress))
            using (StreamReader reader = new StreamReader(gzipStream, Encoding.UTF8, true))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    lines.Add(line);
                }
            }

            return lines;
        }

        private static void WriteCompressedArchiveLines(string path, List<string> lines)
        {
            EnsurePortablePathAllowed(path, "Komprimiertes Verbrauchsarchiv");

            string tempPath = string.Format(
                CultureInfo.InvariantCulture,
                "{0}.{1}.tmp",
                path,
                Guid.NewGuid().ToString("N"));

            try
            {
                FileRetry.Execute("usage-write-compressed-temp", delegate
                {
                    using (FileStream fileStream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
                    using (GZipStream gzipStream = new GZipStream(fileStream, CompressionMode.Compress))
                    using (StreamWriter writer = new StreamWriter(gzipStream, new UTF8Encoding(false)))
                    {
                        for (int i = 0; i < lines.Count; i++)
                        {
                            writer.WriteLine(lines[i]);
                        }
                    }
                });

                AtomicReplaceFile(tempPath, path);
            }
            finally
            {
                DeleteIfExists(tempPath);
            }
        }

        private static void AppendAllLinesDirect(string path, IEnumerable<string> lines)
        {
            if (string.IsNullOrWhiteSpace(path) || lines == null)
            {
                return;
            }

            string directoryPath = Path.GetDirectoryName(path);
            if (!string.IsNullOrWhiteSpace(directoryPath))
            {
                Directory.CreateDirectory(directoryPath);
            }

            FileRetry.Execute("usage-append-direct", delegate
            {
                bool needsLeadingLineBreak = false;

                try
                {
                    if (File.Exists(path))
                    {
                        using (FileStream checkStream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                        {
                            needsLeadingLineBreak = DoesStreamNeedTrailingLineBreak(checkStream);
                        }
                    }
                }
                catch (Exception ex)
                {
                    AppLog.WarnOnce(
                        "usage-append-direct-check-failed",
                        "Usage append line-break check failed.",
                        ex);
                }

                using (FileStream stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.Read))
                using (StreamWriter writer = new StreamWriter(stream, new UTF8Encoding(false)))
                {
                    if (needsLeadingLineBreak)
                    {
                        writer.WriteLine();
                    }

                    foreach (string line in lines)
                    {
                        writer.WriteLine(line ?? string.Empty);
                    }

                    writer.Flush();

                    // Gemessen 0,49 ms je Datensatz (gegenueber 0,08 ms ohne FlushToDisk).
                    // Bei einem Datensatz pro Sekunde ist das vertretbar und begrenzt auch
                    // einen Stromausfall auf den zuletzt erfassten Datensatz.
                    stream.Flush(true);
                }
            });
        }

        private static void AtomicAppendAllLines(string path, IEnumerable<string> appendedLines)
        {
            if (string.IsNullOrWhiteSpace(path) || appendedLines == null)
            {
                return;
            }

            EnsurePortablePathAllowed(path, "Verbrauchsdatei");

            string directoryPath = Path.GetDirectoryName(path);
            if (!string.IsNullOrWhiteSpace(directoryPath))
            {
                Directory.CreateDirectory(directoryPath);
            }

            string tempPath = string.Format(
                CultureInfo.InvariantCulture,
                "{0}.{1}.tmp",
                path,
                Guid.NewGuid().ToString("N"));

            try
            {
                FileRetry.Execute("usage-write-append-temp", delegate
                {
                    using (FileStream tempStream = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        bool appendLineBreakBeforeNewLines = false;

                        if (File.Exists(path))
                        {
                            using (FileStream sourceStream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                            {
                                appendLineBreakBeforeNewLines = DoesStreamNeedTrailingLineBreak(sourceStream);
                                sourceStream.CopyTo(tempStream);
                            }
                        }

                        using (StreamWriter writer = new StreamWriter(tempStream, new UTF8Encoding(false)))
                        {
                            if (appendLineBreakBeforeNewLines)
                            {
                                writer.WriteLine();
                            }

                            foreach (string line in appendedLines)
                            {
                                writer.WriteLine(line ?? string.Empty);
                            }
                        }
                    }
                });

                AtomicReplaceFile(tempPath, path);
            }
            finally
            {
                DeleteIfExists(tempPath);
            }
        }

        private static bool DoesStreamNeedTrailingLineBreak(FileStream stream)
        {
            if (stream == null || stream.Length == 0L)
            {
                return false;
            }

            long originalPosition = stream.Position;
            try
            {
                stream.Seek(-1L, SeekOrigin.End);
                int lastByte = stream.ReadByte();
                return lastByte != '\n' && lastByte != '\r';
            }
            finally
            {
                stream.Seek(originalPosition, SeekOrigin.Begin);
            }
        }

        private static void AtomicWriteAllLines(string path, IEnumerable<string> lines)
        {
            if (string.IsNullOrWhiteSpace(path) || lines == null)
            {
                return;
            }

            EnsurePortablePathAllowed(path, "Verbrauchsdatei");

            string directoryPath = Path.GetDirectoryName(path);
            if (!string.IsNullOrWhiteSpace(directoryPath))
            {
                Directory.CreateDirectory(directoryPath);
            }

            string tempPath = string.Format(
                CultureInfo.InvariantCulture,
                "{0}.{1}.tmp",
                path,
                Guid.NewGuid().ToString("N"));

            try
            {
                FileRetry.Execute("usage-write-temp", delegate
                {
                    using (FileStream fileStream = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    using (StreamWriter writer = new StreamWriter(fileStream, new UTF8Encoding(false)))
                    {
                        foreach (string line in lines)
                        {
                            writer.WriteLine(line ?? string.Empty);
                        }
                    }
                });

                AtomicReplaceFile(tempPath, path);
            }
            finally
            {
                DeleteIfExists(tempPath);
            }
        }

        private static void AtomicReplaceFile(string tempPath, string targetPath)
        {
            if (string.IsNullOrWhiteSpace(tempPath) || string.IsNullOrWhiteSpace(targetPath))
            {
                return;
            }

            EnsurePortablePathAllowed(targetPath, "Verbrauchsdatei");
            EnsurePortablePathAllowed(tempPath, "Temporaere Verbrauchsdatei");

            FileRetry.Execute("usage-atomic-replace", delegate
            {
                if (File.Exists(targetPath))
                {
                    File.Replace(tempPath, targetPath, null, true);
                }
                else
                {
                    File.Move(tempPath, targetPath);
                }
            });
        }

        private static List<string> MergeUniqueLines(List<string> existingLines, List<string> newLines)
        {
            List<string> mergedLines = new List<string>();
            HashSet<string> seenLines = new HashSet<string>(StringComparer.Ordinal);

            if (existingLines != null)
            {
                for (int i = 0; i < existingLines.Count; i++)
                {
                    string line = existingLines[i];
                    if (seenLines.Add(line))
                    {
                        mergedLines.Add(line);
                    }
                }
            }

            if (newLines != null)
            {
                for (int i = 0; i < newLines.Count; i++)
                {
                    string line = newLines[i];
                    if (seenLines.Add(line))
                    {
                        mergedLines.Add(line);
                    }
                }
            }

            return mergedLines;
        }

        private static string GetUsageBaseDirectory()
        {
            string path = AppStorage.GetSettingsDirectoryPath();
            if (string.IsNullOrWhiteSpace(path))
            {
                return AppStorage.BaseDirectory;
            }

            return path;
        }

        private static void EnsureUsageDirectoryExists()
        {
            string directoryPath = GetUsageBaseDirectory();
            if (string.IsNullOrWhiteSpace(directoryPath))
            {
                return;
            }

            EnsurePortablePathAllowed(directoryPath, "Verbrauchsverzeichnis");

            Directory.CreateDirectory(directoryPath);
        }

        private static void DeleteIfExists(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }

            try
            {
                FileRetry.Execute("usage-delete", delegate
                {
                    if (!File.Exists(path))
                    {
                        return;
                    }

                    File.Delete(path);
                });
            }
            catch (Exception ex)
            {
                AppLog.WarnOnce(
                    "traffic-usage-delete-if-exists-failed-" + path,
                    string.Format("Datei konnte nicht entfernt werden: '{0}'.", path),
                    ex);
            }
        }

        private static string CreateDeleteBackupPath(string originalPath)
        {
            EnsurePortablePathAllowed(originalPath, "Verbrauchsdatei");

            return string.Format(
                CultureInfo.InvariantCulture,
                "{0}.{1}.delete",
                originalPath,
                Guid.NewGuid().ToString("N"));
        }

        private static void MoveToDeleteBackupIfExists(string originalPath, List<DeleteBackupEntry> deleteBackups)
        {
            if (string.IsNullOrWhiteSpace(originalPath) || !File.Exists(originalPath))
            {
                return;
            }

            string backupPath = CreateDeleteBackupPath(originalPath);
            File.Move(originalPath, backupPath);
            deleteBackups.Add(new DeleteBackupEntry(originalPath, backupPath));
        }

        private static void DeleteDeleteBackups(List<DeleteBackupEntry> deleteBackups)
        {
            if (deleteBackups == null)
            {
                return;
            }

            for (int i = 0; i < deleteBackups.Count; i++)
            {
                // Bewusst File.Delete statt eines schluckenden Helfers: Der Aufrufer soll
                // einen Fehlschlag melden und die Sicherungen zurueckspielen koennen.
                File.Delete(deleteBackups[i].BackupPath);
            }
        }

        private static void RestoreDeleteBackups(List<DeleteBackupEntry> deleteBackups)
        {
            if (deleteBackups == null)
            {
                return;
            }

            for (int i = deleteBackups.Count - 1; i >= 0; i--)
            {
                RestoreDeleteBackup(deleteBackups[i].BackupPath, deleteBackups[i].OriginalPath, true);
            }
        }

        private static void EnsurePortablePathAllowed(string path, string pathLabel)
        {
            if (!AppStorage.IsPortableMode)
            {
                return;
            }

            if (AppStorage.IsPathWithinBaseDirectory(path))
            {
                return;
            }

            throw new InvalidOperationException(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "{0} liegt ausserhalb des Portable-Verzeichnisses: '{1}'.",
                    string.IsNullOrWhiteSpace(pathLabel) ? "Pfad" : pathLabel,
                    path ?? string.Empty));
        }

        private static bool ArePathsEqual(string left, string right)
        {
            string normalizedLeft = NormalizePathForComparison(left);
            string normalizedRight = NormalizePathForComparison(right);

            if (normalizedLeft == null || normalizedRight == null)
            {
                return string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
            }

            return string.Equals(normalizedLeft, normalizedRight, StringComparison.OrdinalIgnoreCase);
        }

        private static string NormalizePathForComparison(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return null;
            }

            try
            {
                return Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            }
            catch (ArgumentException)
            {
                return null;
            }
            catch (NotSupportedException)
            {
                return null;
            }
            catch (PathTooLongException)
            {
                return null;
            }
        }

        private static void RestoreDeleteBackup(string backupPath, string originalPath, bool wasMoved)
        {
            if (!wasMoved || string.IsNullOrWhiteSpace(backupPath) || string.IsNullOrWhiteSpace(originalPath))
            {
                return;
            }

            try
            {
                if (!File.Exists(backupPath))
                {
                    return;
                }

                if (File.Exists(originalPath))
                {
                    return;
                }

                File.Move(backupPath, originalPath);
            }
            catch (Exception ex)
            {
                AppLog.WarnOnce(
                    "traffic-usage-restore-delete-backup-failed-" + originalPath,
                    string.Format(
                        "Loesch-Backup konnte nicht nach '{0}' wiederhergestellt werden.",
                        originalPath),
                    ex);
            }
        }

        private static DateTime GetStartOfWeek(DateTime dateTime)
        {
            // Fester Wochenbeginn (Montag), unabhaengig von der Systemregion: sonst
            // verschiebt ein Regionswechsel die Wochensumme.
            int offset = ((int)dateTime.DayOfWeek + 6) % 7;
            return dateTime.Date.AddDays(-offset);
        }

        private static long SafeAdd(long left, long right)
        {
            if (left > long.MaxValue - right)
            {
                return long.MaxValue;
            }

            return Math.Max(0L, left) + Math.Max(0L, right);
        }

        private struct TrafficUsageRecord
        {
            public readonly DateTime TimestampUtc;
            public readonly string AdapterKey;
            public readonly long DownloadBytes;
            public readonly long UploadBytes;

            public TrafficUsageRecord(DateTime timestampUtc, string adapterKey, long downloadBytes, long uploadBytes)
            {
                this.TimestampUtc = timestampUtc;
                this.AdapterKey = adapterKey ?? string.Empty;
                this.DownloadBytes = downloadBytes;
                this.UploadBytes = uploadBytes;
            }
        }

        private struct DeleteBackupEntry
        {
            public DeleteBackupEntry(string originalPath, string backupPath)
            {
                this.OriginalPath = originalPath;
                this.BackupPath = backupPath;
            }

            public readonly string OriginalPath;
            public readonly string BackupPath;
        }

        internal TrafficUsageLogDiagnostics CreateDiagnostics()
        {
            int pendingCount;
            DateTime lastMaintenance;

            lock (this.operationGate)
            {
                lock (this.syncRoot)
                {
                    pendingCount = this.pendingLines.Count;
                    lastMaintenance = this.lastMaintenanceUtc;
                }
            }

            bool exists = false;
            long size = 0L;
            int openRescueFileCount = 0;
            long openRescueFileBytes = 0L;
            bool rescueStorageWarning = false;
            bool maintenanceBlockedByRescue = false;
            long openRescueTransactionAgeMinutes = 0L;

            try
            {
                string path = GetUsageFilePath();
                if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
                {
                    FileInfo info = new FileInfo(path);
                    exists = true;
                    size = info.Length;
                }
            }
            catch (Exception ex)
            {
                AppLog.WarnOnce(
                    "usage-diagnostics-file-size-failed",
                    "Usage diagnostics file size check failed.",
                    ex);
            }

            try
            {
                List<string> rescuePaths = EnumerateRescueFilePaths();
                openRescueFileCount = rescuePaths.Count;

                for (int i = 0; i < rescuePaths.Count; i++)
                {
                    try
                    {
                        openRescueFileBytes += new FileInfo(rescuePaths[i]).Length;
                    }
                    catch (Exception ex)
                    {
                        AppLog.WarnOnce(
                            "usage-diagnostics-rescue-size-failed",
                            "Usage diagnostics rescue file size check failed.",
                            ex);
                    }
                }

                rescueStorageWarning =
                    openRescueFileCount >= RescueStorageWarningFileCount ||
                    openRescueFileBytes >= RescueStorageWarningBytes;

                if (rescueStorageWarning)
                {
                    AppLog.WarnOnce(
                        "traffic-usage-rescue-storage-warning",
                        string.Format(
                            CultureInfo.InvariantCulture,
                            "{0} Rettungsdatei(en) belegen {1} Byte; das Archivieren der Verbrauchsdatei ist gesperrt. Die Daten bleiben erhalten, bis die Uebernahme gelingt.",
                            openRescueFileCount,
                            openRescueFileBytes));
                }

                string transactionPath = GetUsageRescueTransactionFilePath();
                maintenanceBlockedByRescue = File.Exists(transactionPath);
                if (maintenanceBlockedByRescue)
                {
                    TimeSpan transactionAge = DateTime.UtcNow - File.GetLastWriteTimeUtc(transactionPath);
                    openRescueTransactionAgeMinutes = Math.Max(0L, (long)transactionAge.TotalMinutes);
                }
            }
            catch (Exception ex)
            {
                AppLog.WarnOnce(
                    "usage-diagnostics-rescue-failed",
                    "Usage diagnostics rescue file check failed.",
                    ex);
            }

            return new TrafficUsageLogDiagnostics(
                pendingCount,
                lastMaintenance,
                exists,
                size,
                MaxActiveUsageFileBytes,
                openRescueFileCount,
                maintenanceBlockedByRescue,
                openRescueTransactionAgeMinutes,
                openRescueFileBytes,
                rescueStorageWarning);
        }
    }

    internal sealed class TrafficUsageLogDiagnostics
    {
        public TrafficUsageLogDiagnostics(
            int pendingRecordCount,
            DateTime lastMaintenanceUtc,
            bool activeFileExists,
            long activeFileBytes,
            long maxActiveFileBytes,
            int openRescueFileCount,
            bool maintenanceBlockedByRescue,
            long openRescueTransactionAgeMinutes,
            long openRescueFileBytes,
            bool rescueStorageWarning)
        {
            this.PendingRecordCount = pendingRecordCount;
            this.LastMaintenanceUtc = lastMaintenanceUtc;
            this.ActiveFileExists = activeFileExists;
            this.ActiveFileBytes = activeFileBytes;
            this.MaxActiveFileBytes = maxActiveFileBytes;
            this.OpenRescueFileCount = openRescueFileCount;
            this.MaintenanceBlockedByRescue = maintenanceBlockedByRescue;
            this.OpenRescueTransactionAgeMinutes = openRescueTransactionAgeMinutes;
            this.OpenRescueFileBytes = openRescueFileBytes;
            this.RescueStorageWarning = rescueStorageWarning;
        }

        public int PendingRecordCount { get; private set; }
        public DateTime LastMaintenanceUtc { get; private set; }
        public bool ActiveFileExists { get; private set; }
        public long ActiveFileBytes { get; private set; }
        public long MaxActiveFileBytes { get; private set; }
        public int OpenRescueFileCount { get; private set; }
        public bool MaintenanceBlockedByRescue { get; private set; }
        public long OpenRescueTransactionAgeMinutes { get; private set; }
        public long OpenRescueFileBytes { get; private set; }
        public bool RescueStorageWarning { get; private set; }
    }
}
