using System;
using System.Threading;
using System.Windows.Forms;

namespace TrafficView
{
    internal sealed partial class TrafficViewContext
    {
        private TrafficClassificationClient classificationClient;
        private ClassifiedUsageLog classifiedUsageLog;
        private bool classificationEnabled;
        private bool classificationFailureShown;
        private long classificationLastIntranetDownload;
        private long classificationLastIntranetUpload;
        private long classificationLastInternetDownload;
        private long classificationLastInternetUpload;
        private DateTime classificationLastSampleUtc = DateTime.MinValue;
        private bool classificationFirstSnapshotLogged;

        private void InitializeTrafficClassification()
        {
            this.classificationEnabled = TrafficClassificationSettings.LoadEnabled();
            this.classifiedUsageLog = new ClassifiedUsageLog();

            if (this.classificationEnabled)
            {
                ThreadPool.QueueUserWorkItem(delegate { this.StartTrafficClassification(); });
            }
        }

        private void StartTrafficClassification()
        {
            if (this.classificationClient != null && this.classificationClient.IsRunning)
            {
                return;
            }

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

        private void ShutdownTrafficClassification()
        {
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

        private void ClassificationItem_Click(object sender, EventArgs e)
        {
            if (this.classificationEnabled)
            {
                this.classificationEnabled = false;
                TrafficClassificationSettings.SaveEnabled(false);
                this.StopTrafficClassification();
                this.UpdateMenuState();
                return;
            }

            this.classificationEnabled = true;
            TrafficClassificationSettings.SaveEnabled(true);
            this.classificationFailureShown = false;
            ThreadPool.QueueUserWorkItem(delegate { this.StartTrafficClassification(); });
            this.UpdateMenuState();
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
                if (this.classificationEnabled && !this.classificationFailureShown)
                {
                    this.classificationFailureShown = true;
                    this.classificationEnabled = false;
                    TrafficClassificationSettings.SaveEnabled(false);
                    this.RunClassificationOnUi(delegate
                    {
                        this.UpdateMenuState();
                        this.ShowBalloonTip(
                            UiLanguage.Get("Classification.Unavailable", "Intranet/Internet-Messung nicht verfuegbar."),
                            ToolTipIcon.Warning,
                            8000);
                    });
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

