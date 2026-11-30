using System;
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
            client.Start();
        }

        private void StopTrafficClassification()
        {
            TrafficClassificationClient client = this.classificationClient;
            this.classificationClient = null;
            if (client != null)
            {
                try
                {
                    client.SnapshotReceived -= this.ClassificationSnapshotReceived;
                    client.StateChanged -= this.ClassificationStateChanged;
                    client.Dispose();
                }
                catch (Exception)
                {
                }
            }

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
                if (!permissionDenied && this.classificationStartAttempts <= 3)
                {
                    this.ScheduleClassificationRetry();
                }
            }
        }

        private void ClassificationSnapshotReceived(object sender, TrafficClassificationSnapshot snapshot)
        {
            if (snapshot == null)
            {
                return;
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

            if (this.classifiedUsageLog != null)
            {
                this.classifiedUsageLog.QueueUsage(
                    TrafficUsageLog.GetAdapterKey(this.settings),
                    intranetDownloadDelta,
                    intranetUploadDelta,
                    internetDownloadDelta,
                    internetUploadDelta);
                this.classifiedUsageLog.RequestFlush();
            }
        }

        private ClassifiedUsageSummaries GetClassifiedUsageSummaries()
        {
            if (this.classifiedUsageLog == null)
            {
                return new ClassifiedUsageSummaries();
            }

            return this.classifiedUsageLog.GetSummaries(TrafficUsageLog.GetAdapterKey(this.settings));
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




