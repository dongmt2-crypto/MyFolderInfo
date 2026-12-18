using System;
using System.Drawing;
using System.Globalization;
using System.Threading;
using System.Windows.Forms;
using MyFolderInfo.Model;

namespace MyFolderInfo.UI
{
    /// <summary>
    /// Modal progress dialog shown while the tree is being scanned.
    /// <para>
    /// The old version (<c>FrmWait</c>) polled a static counter from a
    /// <see cref="System.Windows.Forms.Timer"/> and was only ever shown from code that had
    /// been commented out, so scans ran on the UI thread with no feedback at all. This one is
    /// driven by real progress callbacks and can cancel a long scan.
    /// </para>
    /// </summary>
    internal partial class FrmProgress : ParentForm
    {
        private readonly string _title;

        public FrmProgress(string title = null)
        {
            InitializeComponent();
            _title = string.IsNullOrWhiteSpace(title) ? ClassData.PleaseWait : title;
        }

        /// <summary>Set to true to abort a scan or download in progress.</summary>
        public bool Cancelled { get; private set; }

        /// <summary>Raised when the user presses Cancel or closes the progress window.</summary>
        public event EventHandler CancelRequested;

        private void FrmProgress_Load(object sender, EventArgs e)
        {
            lblTitle.Text = _title;
        }

        /// <summary>Marshals a scan progress callback onto the UI thread.</summary>
        public void Report(int nodeCount, string currentFolder)
        {
            if (IsDisposed || Disposing)
            {
                return;
            }

            void Apply()
            {
                lblNodeCount.Text = nodeCount.ToString("N0");
                lblCurrentFolder.Text = currentFolder ?? string.Empty;
            }

            if (InvokeRequired)
            {
                try
                {
                    BeginInvoke((Action)Apply);
                }
                catch (ObjectDisposedException)
                {
                    // The dialog closed while the scan was posting progress.
                }
            }
            else
            {
                Apply();
            }
        }

        /// <summary>Reports download progress (bytes received / optional total).</summary>
        public void ReportDownload(long received, long? total)
        {
            if (IsDisposed || Disposing)
            {
                return;
            }

            void Apply()
            {
                if (total.HasValue && total.Value > 0)
                {
                    int percent = (int)Math.Min(100L, received * 100L / total.Value);

                    if (progressBar1.Style != ProgressBarStyle.Continuous)
                    {
                        progressBar1.Style = ProgressBarStyle.Continuous;
                        progressBar1.MarqueeAnimationSpeed = 0;
                    }

                    int value = Math.Max(progressBar1.Minimum, Math.Min(progressBar1.Maximum, percent));
                    if (progressBar1.Value != value)
                    {
                        progressBar1.Value = value;
                    }

                    lblNodeCount.Text = $"{percent}%  ({FormatBytes(received)} / {FormatBytes(total.Value)})";
                }
                else
                {
                    lblNodeCount.Text = FormatBytes(received);
                }

                lblCurrentFolder.Text = _title;
            }

            if (InvokeRequired)
            {
                try
                {
                    BeginInvoke((Action)Apply);
                }
                catch (ObjectDisposedException)
                {
                    // The dialog closed while the download was posting progress.
                }
            }
            else
            {
                Apply();
            }
        }

        private static string FormatBytes(long bytes)
        {
            const double megabyte = 1024.0 * 1024.0;
            if (bytes >= megabyte)
            {
                return (bytes / megabyte).ToString("0.0", CultureInfo.CurrentCulture) + " MB";
            }

            return (bytes / 1024.0).ToString("0", CultureInfo.CurrentCulture) + " KB";
        }

        private void RequestCancel()
        {
            if (Cancelled)
            {
                return;
            }

            Cancelled = true;
            lblTitle.Text = "Cancelling...";
            cmdCancel.Enabled = false;
            CancelRequested?.Invoke(this, EventArgs.Empty);
        }

        private void CmdCancel_Click(object sender, EventArgs e)
        {
            RequestCancel();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing)
            {
                RequestCancel();
            }

            base.OnFormClosing(e);
        }
    }
}
