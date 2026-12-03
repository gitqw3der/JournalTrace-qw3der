using JournalTrace.Language;
using JournalTrace.Native;
using JournalTrace.Entry;
using JournalTrace.View;
using JournalTrace.View.Layout;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using JournalTrace.View.Util;
using System.Diagnostics;
using JournalTrace.View.Info;

namespace JournalTrace
{
    public partial class FormMain : Form
    {
        private readonly Timer oldestEntryTimer;
        private readonly ToolStripMenuItem viewSuspicious;
        private readonly Image horseArtwork;
        private DateTime? oldestEntryUtc;

        public FormMain()
        {
            InitializeComponent();
            horseArtwork = Properties.Resources.HorseArtwork;
            DoubleBuffered = true;
            oldestEntryTimer = new Timer(components) { Interval = 1000 };
            oldestEntryTimer.Tick += (sender, args) => RefreshOldestEntryColor(DateTime.UtcNow);
            var viewPrefetch = new ToolStripMenuItem("View File");
            viewPrefetch.Click += (sender, args) =>
            {
                using (var form = new FormPrefetch())
                {
                    AppTheme.Register(form);
                    form.ShowDialog(this);
                }
            };
            menuForm.Items.Insert(1, viewPrefetch);
            viewSuspicious = new ToolStripMenuItem("View Suspicious") { Enabled = false };
            viewSuspicious.Click += (sender, args) =>
            {
                using (var form = new FormSuspicious(entryManager))
                {
                    AppTheme.Register(form);
                    form.ShowDialog(this);
                }
            };
            menuForm.Items.Insert(2, viewSuspicious);
            AddThemeMenu();

            entryManager.NextStatusUpdate += EntryManager_NextStatusUpdate;
            entryManager.WorkEnded += EntryManager_WorkEnded;
            progbarStatus.Maximum = statusLenght * 10;
            AppTheme.Register(this);
        }

        private void AddThemeMenu()
        {
            var theme = new ToolStripMenuItem("Theme") { Tag = "thememenu" };
            var light = new ToolStripMenuItem("Light") { Tag = "themelight", Checked = !AppTheme.IsDark };
            var dark = new ToolStripMenuItem("Dark") { Tag = "themedark", Checked = AppTheme.IsDark };
            light.Click += (sender, args) => ChangeTheme(false, light, dark);
            dark.Click += (sender, args) => ChangeTheme(true, light, dark);
            theme.DropDownItems.AddRange(new ToolStripItem[] { light, dark });
            menuForm.Items.Insert(menuForm.Items.Count - 1, theme);
        }

        private void ChangeTheme(bool dark, ToolStripMenuItem lightItem, ToolStripMenuItem darkItem)
        {
            if (dark != AppTheme.IsDark)
                AppTheme.Select(dark);
            lightItem.Checked = !dark;
            darkItem.Checked = dark;
            RefreshOldestEntryColor(DateTime.UtcNow);
        }

        #region entrymanager status update
        private void EntryManager_WorkEnded(object sender, EventArgs e)
        {
            if (IsDisposed || Disposing || !IsHandleCreated)
                return;
            if (InvokeRequired)
            {
                BeginInvoke(new Action(() => EntryManager_WorkEnded(sender, e)));
                return;
            }

            ShowLayoutOption(true);
            ShowJournalInfo(true);
        }

        private void EntryManager_NextStatusUpdate(object sender, bool e)
        {
            if (IsDisposed || Disposing || !IsHandleCreated)
                return;
            if (InvokeRequired)
            {
                BeginInvoke(new Action(() => EntryManager_NextStatusUpdate(sender, e)));
                return;
            }

            if (e)
            {
                statusPhase++;
            }
            else
            {
                statusPhase = -statusPhase;
            }
            NextStatus();
        }

        const int statusLenght = 6;
        int statusPhase = 1;

        private void NextStatus()
        {
            LanguageManager.INSTANCE.UpdateLocalizableControlText(lbStatusMain, $"statustitle{statusPhase}");
            LanguageManager.INSTANCE.UpdateLocalizableControlText(lbStatusDesc, $"statusdesc{statusPhase}");

            if (statusPhase > 0)
            {
                progbarStatus.PerformStep();
            }
            else
            {
                ShowLayoutOption(true);
                progbarStatus.Value = 0;
            }
            progbarStatus.Invalidate();
        }
        #endregion

        private EntryManager entryManager = new EntryManager();

        public void ChangeVolume(DriveInfo newVolume)
        {
            entryManager.ChangeVolume(newVolume);
        }


        private void FormMain_Load(object sender, EventArgs e)
        {
            LanguageManager.INSTANCE.AddLocalizableControls(this);
            LanguageManager.INSTANCE.AddLocalizableControls(cmsEntryInfo);
            ContextMenuHelper.INSTANCE.SetDependencies(cmsEntryInfo, entryManager);
            RelocateStatusMessage();
        }


        #region drive (menu)
        FormDrive frmDrive;
        private void selectToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (frmDrive != null)
            {
                if (!frmDrive.IsDisposed) { return; }

            }
            frmDrive = new FormDrive(this);
            AppTheme.Register(frmDrive);
            frmDrive.Show();
        }

        private async void scanToolStripMenuItem_Click(object sender, EventArgs e)
        {
            progbarStatus.Value = 0;
            ShowLayoutOption(false);
            ShowJournalInfo(false);
            StatusVisibility(true);
            if (layoutType != null)
            {
                Controls.Remove(layoutType as UserControl);
            }

            statusPhase = 1;
            NextStatus();
            

            await Task.Run(() =>
            {
                entryManager.BeginScan();
            });
        }
        #endregion

        public void ShowLayoutOption(bool v)
        {
            driveToolStripMenuItem.Enabled = v;
            layoutToolStripMenuItem.Enabled = v;

        }

        public void ShowJournalInfo(bool v)
        {
            viewSuspicious.Enabled = v;
            oldestEntryUtc = null;
            if (v)
            {
                if (entryManager.USNEntries.TryGetValue(entryManager.OldestUSN, out USNEntry oldest))
                {
                    lbCountFirstV.Text = oldest.Time;
                    oldestEntryUtc = oldest.TimestampUtc;
                }
                else
                {
                    lbCountFirstV.Text = "—";
                }

                lbCountAllV.Text = entryManager.USNEntries.Count.ToString();
                lbCountFilesV.Text = entryManager.fileReferenceIndetifiersSize.ToString();
                lbCountDirectoriesV.Text = entryManager.parentFileReferenceIdentifiers.Count.ToString();
            }
            else
            {
                lbCountFirstV.Text = "...";
                lbCountAllV.Text = "...";
                lbCountFilesV.Text = "...";
                lbCountDirectoriesV.Text = "...";
            }
            oldestEntryTimer.Enabled = oldestEntryUtc.HasValue;
            RefreshOldestEntryColor(DateTime.UtcNow);
        }

        private void RefreshOldestEntryColor(DateTime utcNow)
        {
            TimeSpan? age = utcNow - oldestEntryUtc;
            bool recent = age >= TimeSpan.Zero && age < TimeSpan.FromHours(1);
            Color foreground = recent ? (AppTheme.IsDark ? AppTheme.Warning : Color.Red) : Color.Empty;
            lbCountFirst.ForeColor = lbCountFirstV.ForeColor = foreground;
        }

        bool lastVisibility = true;
        private void StatusVisibility(bool v)
        {
            lastVisibility = v;
            lbStatusMain.Visible = v;
            lbStatusDesc.Visible = v;
            progbarStatus.Visible = v;
            if (v)
                RelocateStatusMessage();
            else
                Invalidate();
        }

        private void RelocateStatusMessage()
        {
            Rectangle horseBounds = GetHorseBounds();
            int textAreaWidth = horseBounds.IsEmpty ? ClientSize.Width : horseBounds.Left;
            int titleWidth = Math.Max(1, textAreaWidth - 24);
            int descriptionWidth = Math.Min(360, titleWidth);
            int contentHeight = lbStatusMain.Height + lbStatusDesc.Height + progbarStatus.Height;
            int top = menuForm.Bottom + Math.Max(0, (flowpInfo.Top - menuForm.Bottom - contentHeight) / 2);

            lbStatusMain.SetBounds(12, top, titleWidth, lbStatusMain.Height);
            lbStatusDesc.SetBounds((textAreaWidth - descriptionWidth) / 2, lbStatusMain.Bottom,
                descriptionWidth, lbStatusDesc.Height);
            progbarStatus.SetBounds(12, lbStatusDesc.Bottom, Math.Max(1, ClientSize.Width - 24), progbarStatus.Height);
            Invalidate();
        }

        private Rectangle GetHorseBounds()
        {
            if (horseArtwork == null || menuForm == null || flowpInfo == null)
                return Rectangle.Empty;

            int top = menuForm.Bottom + 6;
            int areaHeight = flowpInfo.Top - top - 6;
            int maxWidth = Math.Min(ClientSize.Width * 46 / 100, ClientSize.Width - 225);
            if (maxWidth < 105 || areaHeight < 105)
                return Rectangle.Empty;

            int width = Math.Min(maxWidth, areaHeight * horseArtwork.Width / horseArtwork.Height);
            int height = width * horseArtwork.Height / horseArtwork.Width;
            return new Rectangle(ClientSize.Width - width - 8, top + (areaHeight - height) / 2, width, height);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            base.OnPaintBackground(e);
            if (!lastVisibility)
                return;

            Rectangle bounds = GetHorseBounds();
            if (bounds.IsEmpty)
                return;

            GraphicsState state = e.Graphics.Save();
            try
            {
                e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                // Blend the monochrome drawing into the surface and crop the screenshot UI in its bottom-left corner.
                int cornerWidth = (int)Math.Ceiling(bounds.Width * 53d / horseArtwork.Width);
                int cornerHeight = (int)Math.Ceiling(bounds.Height * 34d / horseArtwork.Height);
                e.Graphics.ExcludeClip(new Rectangle(bounds.Left, bounds.Bottom - cornerHeight, cornerWidth, cornerHeight));
                using (var attributes = new ImageAttributes())
                {
                    float ink = AppTheme.IsDark ? 0.93f : 0f;
                    attributes.SetColorMatrix(new ColorMatrix(new[]
                    {
                        new[] { 0f, 0f, 0f, -0.315f, 0f },
                        new[] { 0f, 0f, 0f, -0.619f, 0f },
                        new[] { 0f, 0f, 0f, -0.121f, 0f },
                        new[] { 0f, 0f, 0f, 1f, 0f },
                        new[] { ink, ink, ink, 0f, 1f }
                    }));
                    e.Graphics.DrawImage(horseArtwork, bounds, 0, 0, horseArtwork.Width, horseArtwork.Height,
                        GraphicsUnit.Pixel, attributes);
                }
            }
            finally
            {
                e.Graphics.Restore(state);
            }
        }

        private void FormMain_Resize(object sender, EventArgs e)
        {
            if (lastVisibility)
            {
                RelocateStatusMessage();
            }
            
        }


        #region language (menu)
        bool ignoreLanguageChange = false;
        private void englishToolStripMenuItem_CheckStateChanged(object sender, EventArgs e)
        {
            if (ignoreLanguageChange)
            {
                ignoreLanguageChange = false;
                return;
            }
            ChangeLanguage("en");
            UncheckOtherLanguages(sender);
        }

        private void portuguêsToolStripMenuItem_CheckStateChanged(object sender, EventArgs e)
        {
            if (ignoreLanguageChange)
            {
                ignoreLanguageChange = false;
                return;
            }
            ChangeLanguage("pt");
            UncheckOtherLanguages(sender);
        }

        private void UncheckOtherLanguages(object sender)
        {
            ignoreLanguageChange = true;
            foreach (ToolStripMenuItem item in languageToolStripMenuItem.DropDownItems)
            {

                if (item == sender as ToolStripMenuItem)
                {
                    item.Checked = true;
                }
                else
                {
                    item.Checked = false;
                }
            }
        }

        private void ChangeLanguage(string name)
        {
            LanguageManager.INSTANCE.SwitchLanguage(name);
            LanguageManager.INSTANCE.UpdateControls();
        }
        #endregion language

        #region layout (menu)
        bool ignoreLayoutChange = false;
        private void directoryTreeToolStripMenuItem_CheckStateChanged(object sender, EventArgs e)
        {
            if (ignoreLayoutChange)
            {
                ignoreLayoutChange = false;
                return;
            }
            UncheckOtherLayouts(sender);
        }

        private void dataGridToolStripMenuItem_CheckStateChanged(object sender, EventArgs e)
        {
            if (ignoreLayoutChange)
            {
                ignoreLayoutChange = false;
                return;
            }
            UncheckOtherLayouts(sender);
        }

        private void UncheckOtherLayouts(object sender)
        {
            ignoreLayoutChange = true;
            foreach (ToolStripMenuItem item in layoutToolStripMenuItem.DropDownItems)
            {
                if (item == sender as ToolStripMenuItem)
                {
                    if (OnlyOneLayoutChecked())
                    {
                        ignoreLayoutChange = false;
                    }
                    else
                    {
                        item.Checked = true;
                    }

                }
                else
                {
                    item.Checked = false;
                }
            }
            ShowLayoutOption(false);
            LoadLayout();
            layoutType.LoadData(this);

        }

        private bool OnlyOneLayoutChecked()
        {
            int i = 0;
            foreach (ToolStripMenuItem item in layoutToolStripMenuItem.DropDownItems)
            {
                if (item.Checked) i++;
            }
            return i == 1;
        }


        ILayout layoutType;

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.F) && layoutType is GridLayout grid &&
                grid.Parent == this && grid.FocusFind())
                return true;

            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void LoadLayout()
        {
            if (layoutType != null)
            {
                layoutType.Clean();
                (layoutType as UserControl).Dispose();
            }
            foreach (ToolStripMenuItem item in layoutToolStripMenuItem.DropDownItems)
            {
                if (item.Checked)
                {
                    if (item == dataGridToolStripMenuItem)
                    {
                        layoutType = new GridLayout(entryManager);
                    }
                    if (item == directoryTreeToolStripMenuItem)
                    {
                        layoutType = new TreeLayout(entryManager);
                    }

                    break;
                }
            }

            UserControl layoutControl = layoutType as UserControl;

            LanguageManager.INSTANCE.AddLocalizableControls(layoutControl);

            layoutControl.Location = new Point(0, 24);
            layoutControl.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            layoutControl.Size = new Size(Width - 16, Height - 80);

            StatusVisibility(false);
            Controls.Add(layoutControl);
            AppTheme.Apply(layoutControl);

        }

        #endregion

        #region grid contextmenu
        private void entryInfoToolStripMenuItem_Click(object sender, EventArgs e)
        {
            FormEntryInfo frmInfo = new FormEntryInfo(entryManager, ContextMenuHelper.INSTANCE.GetCellUSN());
            LanguageManager.INSTANCE.AddLocalizableControls(frmInfo);
            AppTheme.Register(frmInfo);
            frmInfo.Show();
            frmInfo.LoadData();
        }

        private void copyValueToolStripMenuItem_Click(object sender, EventArgs e)
        {
            Clipboard.SetText(ContextMenuHelper.INSTANCE.GetCellValue());
        }

        private void enterDirToolStripMenuItem_Click(object sender, EventArgs e)
        {
            string directory = ContextMenuHelper.INSTANCE.GetCellDirectory();
            if (Directory.Exists(directory))
                Process.Start(new ProcessStartInfo { FileName = directory, UseShellExecute = true });
        }
        #endregion

        #region information (menu)
        FormInfo frmInfo;
        private void infoToolStripMenuItem_Click(object sender, EventArgs e)
        {

            if (frmInfo != null)
            {
                if (!frmInfo.IsDisposed) { return; }

            }
            frmInfo = new FormInfo();
            LanguageManager.INSTANCE.AddLocalizableControls(frmInfo);
            AppTheme.Register(frmInfo);
            frmInfo.Show();
        }
        #endregion
    }
}
