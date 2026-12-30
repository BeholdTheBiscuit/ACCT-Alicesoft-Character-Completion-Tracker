using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace AliceSoftCharacterCompletionTracker
{
    public partial class Form1
    {
        private static readonly HttpClient UpdateHttpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
        private ToolStripMenuItem updateCheckMenuItem;
        private GitHubRelease availableUpdate;
        private bool checkingForUpdates, updateCheckRequested;

        private void InitializeUpdateCheck()
        {
            updateCheckMenuItem = new ToolStripMenuItem();
            HelpMenuItem.DropDownItems.Insert(HelpMenuItem.DropDownItems.IndexOf(AboutMenuItem), updateCheckMenuItem);
            UpdateCheckMenuText();
            updateCheckMenuItem.Click += async (sender, args) =>
            {
                if (availableUpdate != null) ShowAvailableUpdate();
                else await CheckForUpdatesAsync(requested: true);
            };
            Shown += async (sender, args) =>
            {
                // Let the first window paint finish before starting a background check.
                await Task.Yield();
                if (Disposing || IsDisposed) return;
                InstalledUpdateFiles.Hide(AppDomain.CurrentDomain.BaseDirectory);
                string restoredError = PortableUpdater.TakeInstallFailure();
                if (restoredError != null)
                {
                    ShowNoticeDialog(T("The update failed. The previous ACCT version was restored.") +
                        Environment.NewLine + Environment.NewLine + restoredError, T("Updates"));
                    return;
                }
                await CheckForUpdatesAsync(requested: false);
            };
        }

        private void UpdateCheckMenuText()
        {
            if (updateCheckMenuItem == null) return;
            updateCheckMenuItem.Text = availableUpdate != null
                ? string.Format(T("ACCT {0} is available…"), availableUpdate.Version)
                : T(checkingForUpdates ? "Checking for updates…" : "Check for updates…");
        }

        private async Task CheckForUpdatesAsync(bool requested)
        {
            updateCheckRequested |= requested;
            if (checkingForUpdates) return;
            checkingForUpdates = true;
            UpdateCheckMenuText();
            var latest = await GitHubRelease.CheckAsync(UpdateHttpClient);
            checkingForUpdates = false;
            bool reportResult = updateCheckRequested;
            updateCheckRequested = false;
            if (Disposing || IsDisposed) return;

            availableUpdate = latest != null && latest.Version > GitHubRelease.InstalledVersion ? latest : null;
            UpdateCheckMenuText();
            if (availableUpdate != null)
            {
                if (reportResult || (ActiveForm == this && WindowState != FormWindowState.Minimized && GetOpenTopMenu() == null))
                    ShowAvailableUpdate();
            }
            else if (reportResult)
            {
                string message = latest == null ? T("Could not check for updates. Please try again later.")
                    : string.Format(T("ACCT {0} is up to date."), GitHubRelease.InstalledVersion);
                ShowNoticeDialog(message, T("Updates"));
            }
        }

        private void ShowAvailableUpdate()
        {
            var release = availableUpdate;
            string message = string.Format(T(release.PackageName == null
                ? "ACCT {0} is available. You have {1}. Open GitHub to read the release notes and download the update."
                : "ACCT {0} is available. You have {1}. Download the update?"), release.Version, GitHubRelease.InstalledVersion);
            using (var dialog = CreateNoticeDialog(message, T("Updates"), T("Download")))
                if (ShowWithAnchorOwner(owner => dialog.ShowDialog(owner)) != DialogResult.OK) return;

            if (release.PackageName == null)
            {
                try { Process.Start(new ProcessStartInfo(release.PageUrl) { UseShellExecute = true }); }
                catch (Win32Exception) { ShowNoticeDialog(T("Could not open the release page.") + Environment.NewLine + release.PageUrl, T("Updates")); }
                return;
            }
            InstallPortableUpdate(release);
        }

        private void InstallPortableUpdate(GitHubRelease release)
        {
            updateCheckMenuItem.Enabled = false;
            updateCheckMenuItem.Text = T("Downloading update…");
            string staged = null;
            try
            {
                staged = DownloadPortableUpdate(release);
                if (staged == null || IsDisposed || Disposing) return;
                using (var dialog = CreateNoticeDialog(T("The download is verified. Install it now? ACCT will close and reopen."), T("Updates"), T("Continue")))
                    if (ShowWithAnchorOwner(owner => dialog.ShowDialog(owner)) != DialogResult.OK) return;

                PortableUpdater.StartInstaller(staged, release);
                staged = null;
                if (isAnchorModeActive) CloseAnchoredApplication();
                else Close();
            }
            catch (Exception ex)
            {
                if (!IsDisposed && !Disposing)
                    ShowNoticeDialog(T("Could not prepare the update.") + Environment.NewLine + ex.Message, T("Updates"));
            }
            finally
            {
                if (staged != null) PortableUpdater.CleanStage(staged);
                if (!IsDisposed && !Disposing)
                {
                    updateCheckMenuItem.Enabled = true;
                    UpdateCheckMenuText();
                }
            }
        }

        private string DownloadPortableUpdate(GitHubRelease release)
        {
            using (var cancellation = new CancellationTokenSource())
            using (var dialog = CreateNoticeDialog(T("Downloading update…"), T("Updates")))
            {
                string stage = null;
                Exception failure = null;
                bool downloading = true;
                var cancel = (Button)dialog.CancelButton;
                cancel.Text = T("Cancel");
                cancel.DialogResult = DialogResult.Cancel;
                dialog.FormClosing += (sender, args) =>
                {
                    if (!downloading) return;
                    // Finish cancellation and remove the partial file before dismissing the dialog.
                    args.Cancel = true;
                    cancel.Enabled = false;
                    cancellation.Cancel();
                };
                dialog.Shown += async (sender, args) =>
                {
                    try { stage = await PortableUpdater.StageAsync(release, cancellation.Token); }
                    catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
                    catch (Exception ex) { failure = ex; }
                    finally
                    {
                        downloading = false;
                        dialog.Close();
                    }
                };
                ShowWithAnchorOwner(owner => dialog.ShowDialog(owner));
                if (failure != null) throw failure;
                if (!cancellation.IsCancellationRequested) return stage;
                if (stage != null) PortableUpdater.CleanStage(stage);
                return null;
            }
        }
    }
}
