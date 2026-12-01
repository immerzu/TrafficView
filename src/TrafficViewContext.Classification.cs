using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows.Forms;

namespace TrafficView
{
    internal sealed partial class TrafficViewContext
    {
        private TrafficClassificationClient classificationClient;
        private ClassifiedUsageLog classifiedUsageLog;
        private bool classificationFailureShown;
        private int classificationStartAttempts;
        private System.Threading.Timer classificationRetryTimer;
        private long classificationLastIntranetDownload;
        private long classificationLastIntranetUpload;
        private long classificationLastInternetDownload;
        private long classificationLastInternetUpload;
        private DateTime classificationLastSampleUtc = DateTime.MinValue;
        private bool classificationFirstSnapshotLogged;
        private volatile bool classificationShuttingDown;
        private TrafficClassificationSnapshot classificationLatestSnapshot;
        private readonly Dictionary<DateTime, long[]> classificationBookedDays = new Dictionary<DateTime, long[]>();

        private void InitializeTrafficClassification()
        {
            // Klassifizierte Messung ist eine Grundfunktion und startet immer automatisch.
            // Eine frueher gespeicherte Deaktivierung wird bewusst ignoriert.
            this.classifiedUsageLog = new ClassifiedUsageLog();
            this.classificationStartAttempts = 0;
            ThreadPool.QueueUserWorkItem(delegate { this.StartTrafficClassification(); });
        }

        private void StartTrafficClassification()
        {
            if (this.classificationShuttingDown) { return; }
            if (this.classificationClient != null && this.classificationClient.IsRunning)
            {
                return;
            }

            TrafficClassificationClient previous = this.classificationClient;
            if (previous != null)
            {
                try
                {
                    previous.SnapshotReceived -= this.ClassificationSnapshotReceived;
                    previous.StateChanged -= this.ClassificationStateChanged;
                    previous.Dispose();
                }
                catch (Exception)
                {
                }
            }

            this.classificationStartAttempts++;
            TrafficClassificationClient client = new TrafficClassificationClient();
            client.SnapshotReceived += this.ClassificationSnapshotReceived;
            client.StateChanged += this.ClassificationStateChanged;
            this.classificationClient = client;
            this.classificationLastSampleUtc = DateTime.MinValue;
            this.classificationBookedDays.Clear();
            this.classificationLatestSnapshot = null;
            client.Start();
        }

        private void StopTrafficClassification()
        {
            TrafficClassificationClient client = this.classificationClient;
            if (client != null)
            {
                try
                {
                    client.Dispose();
                    client.SnapshotReceived -= this.ClassificationSnapshotReceived;
                    client.StateChanged -= this.ClassificationStateChanged;
                }
                catch (Exception)
                {
                }
            }
            this.classificationClient = null;

            this.classificationLastSampleUtc = DateTime.MinValue;
            this.RunClassificationOnUi(delegate
            {
                if (this.popupForm != null && !this.popupForm.IsDisposed)
                {
                    this.popupForm.SetClassifiedDisplayAvailable(false);
                }
            });
        }

        private void ScheduleClassificationRetry()
        {
            if (this.classificationShuttingDown) { return; }
            if (this.classificationRetryTimer != null)
            {
                return;
            }

            this.classificationRetryTimer = new System.Threading.Timer(delegate(object state)
            {
                System.Threading.Timer timer = this.classificationRetryTimer;
                this.classificationRetryTimer = null;
                if (timer != null)
                {
                    timer.Dispose();
                }

                ThreadPool.QueueUserWorkItem(delegate { this.StartTrafficClassification(); });
            }, null, 20000, Timeout.Infinite);
        }

        private void ShutdownTrafficClassification()
        {
            this.classificationShuttingDown = true;
            if (this.classificationRetryTimer != null)
            {
                this.classificationRetryTimer.Dispose();
                this.classificationRetryTimer = null;
            }

            this.StopTrafficClassification();
            if (this.classifiedUsageLog != null)
            {
                try
                {
                    this.classifiedUsageLog.Dispose();
                }
                catch (Exception)
                {
                }

                this.classifiedUsageLog = null;
            }
        }

        private void ClassificationStateChanged(object sender, EventArgs e)
        {
            TrafficClassificationClient client = sender as TrafficClassificationClient;
            if (client == null || client != this.classificationClient)
            {
                return;
            }

            bool available = client.IsRunning;
            this.RunClassificationOnUi(delegate
            {
                if (this.popupForm != null && !this.popupForm.IsDisposed)
                {
                    this.popupForm.SetClassifiedDisplayAvailable(available);
                }
            });

            if (client.State == TrafficClassificationState.Failed)
            {
                AppLog.WarnOnce("classification-failed", "Klassifizierte Messung nicht verfuegbar: " + client.LastError);
                bool permissionDenied = client.LastError != null &&
                    client.LastError.IndexOf("Administratorfreigabe", StringComparison.OrdinalIgnoreCase) >= 0;
                if (!this.classificationFailureShown)
                {
                    this.classificationFailureShown = true;
                    this.RunClassificationOnUi(delegate
                    {
                        this.ShowBalloonTip(
                            UiLanguage.Get("Classification.Unavailable", "Intranet/Internet-Messung nicht verfuegbar.") + " " + client.LastError,
                            ToolTipIcon.Warning,
                            8000);
                    });
                }

                // Nur voruebergehende Ausfaelle automatisch erneut versuchen; eine
                // abgelehnte UAC-Freigabe wird nicht in einer Schleife wiederholt.
                if (!permissionDenied && !this.classificationShuttingDown)
                {
                    this.ScheduleClassificationRetry();
                }
            }
        }

        private void ClassificationSnapshotReceived(object sender, TrafficClassificationSnapshot snapshot)
        {
            if (snapshot == null || sender != this.classificationClient)
            {
                return;
            }

            this.classificationLatestSnapshot = snapshot;
            // Usage is booked independently of the unchanged live-rate baseline.
            // Cumulative per-packet calendar-day counters retain the first second,
            // survive delayed IPC and assign midnight traffic to its actual date.
            if (this.classifiedUsageLog != null && snapshot.InternetDays != null)
            {
                foreach (KeyValuePair<DateTime, long[]> day in snapshot.InternetDays)
                {
                    long[] booked;
                    bool hadDay = this.classificationBookedDays.TryGetValue(day.Key, out booked);
                    if (!hadDay) { booked = new long[2]; }
                    long down = day.Value[0] - booked[0];
                    long up = day.Value[1] - booked[1];
                    if (down < 0L || up < 0L) { continue; }
                    if (!hadDay || down > 0L || up > 0L)
                    {
                        DateTime localDay = DateTime.SpecifyKind(day.Key.Date, DateTimeKind.Local);
                        this.classifiedUsageLog.QueueUsageAt(localDay.ToUniversalTime(), "internet-physical",
                            0L, 0L, down, up);
                        this.classificationBookedDays[day.Key] = (long[])day.Value.Clone();
                    }
                }
                this.classifiedUsageLog.RequestFlush();
            }

            DateTime sampleUtc = snapshot.ReceivedUtc;
            bool reset = this.classificationLastSampleUtc == DateTime.MinValue;
            double elapsedSeconds = reset ? 0D : (sampleUtc - this.classificationLastSampleUtc).TotalSeconds;
            if (!reset && (elapsedSeconds <= 0D || elapsedSeconds > 5D))
            {
                reset = true;
            }

            if (reset ||
                snapshot.IntranetDownloadBytes < this.classificationLastIntranetDownload ||
                snapshot.IntranetUploadBytes < this.classificationLastIntranetUpload ||
                snapshot.InternetDownloadBytes < this.classificationLastInternetDownload ||
                snapshot.InternetUploadBytes < this.classificationLastInternetUpload)
            {
                this.classificationLastIntranetDownload = snapshot.IntranetDownloadBytes;
                this.classificationLastIntranetUpload = snapshot.IntranetUploadBytes;
                this.classificationLastInternetDownload = snapshot.InternetDownloadBytes;
                this.classificationLastInternetUpload = snapshot.InternetUploadBytes;
                this.classificationLastSampleUtc = sampleUtc;

                this.RunClassificationOnUi(delegate
                {
                    if (this.popupForm != null && !this.popupForm.IsDisposed)
                    {
                        this.popupForm.ApplyClassifiedRates(0D, 0D, 0D, 0D);
                    }
                });
                return;
            }

            if (!this.classificationFirstSnapshotLogged)
            {
                this.classificationFirstSnapshotLogged = true;
                AppLog.Info("Klassifizierte Messung: erster Messwert empfangen.");
            }

            long intranetDownloadDelta = snapshot.IntranetDownloadBytes - this.classificationLastIntranetDownload;
            long intranetUploadDelta = snapshot.IntranetUploadBytes - this.classificationLastIntranetUpload;
            long internetDownloadDelta = snapshot.InternetDownloadBytes - this.classificationLastInternetDownload;
            long internetUploadDelta = snapshot.InternetUploadBytes - this.classificationLastInternetUpload;

            this.classificationLastIntranetDownload = snapshot.IntranetDownloadBytes;
            this.classificationLastIntranetUpload = snapshot.IntranetUploadBytes;
            this.classificationLastInternetDownload = snapshot.InternetDownloadBytes;
            this.classificationLastInternetUpload = snapshot.InternetUploadBytes;
            this.classificationLastSampleUtc = sampleUtc;

            double rateFactor = elapsedSeconds > 0D ? 1D / elapsedSeconds : 0D;
            double intranetDownloadRate = intranetDownloadDelta * rateFactor;
            double intranetUploadRate = intranetUploadDelta * rateFactor;
            double internetDownloadRate = internetDownloadDelta * rateFactor;
            double internetUploadRate = internetUploadDelta * rateFactor;

            this.RunClassificationOnUi(delegate
            {
                if (this.popupForm != null && !this.popupForm.IsDisposed)
                {
                    this.popupForm.ApplyClassifiedRates(
                        intranetDownloadRate,
                        intranetUploadRate,
                        internetDownloadRate,
                        internetUploadRate);
                }
            });

        }

        private string GetInternetCaptureStatus()
        {
            TrafficClassificationClient client = this.classificationClient;
            if (client == null || client.State == TrafficClassificationState.Starting)
            {
                return UiLanguage.Get("UsageWindow.CaptureStarting", "Internetverbrauchserfassung wird gestartet.");
            }
            if (!client.IsRunning || client.LastSnapshotUtc == DateTime.MinValue ||
                (DateTime.UtcNow - client.LastSnapshotUtc).TotalSeconds > 30D)
            {
                return UiLanguage.Get("UsageWindow.CaptureUnavailable", "Erfassung unterbrochen; gespeicherte Messwerte bleiben erhalten.") +
                    (string.IsNullOrEmpty(client.LastError) ? string.Empty : " " + client.LastError);
            }
            TrafficClassificationSnapshot sample = this.classificationLatestSnapshot;
            if (sample == null || !sample.HasPhysicalAdapter)
            {
                return UiLanguage.Get("UsageWindow.CaptureNoAdapter", "Kein aktiver physischer Netzwerkadapter erkannt; keine Messung.");
            }
            if (sample.EventsLost > 0 || sample.OversizedFragments > 0 || sample.PayloadErrors > 0)
            {
                return UiLanguage.Get("UsageWindow.CaptureLoss", "Erfassung unvollstaendig: Paketverluste oder Dekodierfehler erkannt; erfasste Werte bleiben sichtbar.");
            }
            if (sample.InternetDays == null || sample.InternetDays.Count == 0)
            {
                return UiLanguage.Get("UsageWindow.CaptureWaiting", "Noch keine zuordenbaren Netzwerkpakete erfasst; Verbrauch derzeit unbekannt.");
            }
            return UiLanguage.Get("UsageWindow.CaptureRunning", "Internetverbrauchserfassung aktiv. Es zaehlen nur waehrend der Erfassung gemessene Pakete.");
        }

        private ClassifiedUsageSummaries GetClassifiedUsageSummaries()
        {
            if (this.classifiedUsageLog == null)
            {
                return new ClassifiedUsageSummaries();
            }

            return this.classifiedUsageLog.GetSummaries(null);
        }

        private void RunClassificationOnUi(Action action)
        {
            TrafficPopupForm form = this.popupForm;
            if (form == null || form.IsDisposed)
            {
                return;
            }

            try
            {
                if (form.InvokeRequired)
                {
                    form.BeginInvoke(action);
                }
                else
                {
                    action();
                }
            }
            catch (Exception)
            {
            }
        }
    }
}




