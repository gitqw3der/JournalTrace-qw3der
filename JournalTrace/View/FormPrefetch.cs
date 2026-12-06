using JournalTrace.Entry;
using JournalTrace.Native;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace JournalTrace.View
{
    internal sealed class FormPrefetch : Form
    {
        private static readonly string SystemPrefetchFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Prefetch");

        private readonly Button scanButton = new Button { Text = "Scan", AutoSize = true };
        private readonly Label status = new Label { AutoSize = true, Dock = DockStyle.Fill, Visible = false };
        private readonly DataGridView results = new DataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect
        };

        public FormPrefetch()
        {
            Text = "View File";
            StartPosition = FormStartPosition.CenterParent;
            MinimumSize = new Size(620, 340);
            ClientSize = new Size(920, 500);
            Font = SystemFonts.MessageBoxFont;

            var actions = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
            actions.Controls.Add(scanButton);
            results.Columns.Add("image", "Имя программы");
            results.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "usnDate",
                HeaderText = "Дата события USN",
                ToolTipText = "Время изменения файла .pf по местному времени",
                ValueType = typeof(DateTime),
                SortMode = DataGridViewColumnSortMode.Automatic,
                MinimumWidth = 145,
                DefaultCellStyle = new DataGridViewCellStyle
                {
                    Format = "yyyy-MM-dd HH:mm:ss",
                    NullValue = "—"
                }
            });
            results.Columns.Add("usnAction", "Событие USN");
            results.MultiSelect = false;

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(10), ColumnCount = 1, RowCount = 3 };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            status.Padding = new Padding(0, 8, 0, 0);
            layout.Controls.Add(actions, 0, 0);
            layout.Controls.Add(results, 0, 1);
            layout.Controls.Add(status, 0, 2);
            Controls.Add(layout);

            scanButton.Click += async (sender, args) => await LoadResultsAsync();
        }

        private async Task LoadResultsAsync()
        {
            scanButton.Enabled = false;
            results.Rows.Clear();
            status.Hide();
            try
            {
                var rows = await Task.Run(ReadJournal);
                if (!IsDisposed)
                    foreach (PrefetchRow row in rows)
                        results.Rows.Add(row.Image, row.UsnDate, row.UsnAction);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is Win32Exception)
            {
                if (!IsDisposed)
                {
                    status.Text = "Не удалось прочитать журнал USN. " + ex.Message;
                    status.Show();
                }
            }
            finally
            {
                if (!IsDisposed)
                    scanButton.Enabled = true;
            }
        }

        private static List<PrefetchRow> ReadJournal()
        {
            ulong folderId = unchecked((ulong)FileID.GetFileSystemId(SystemPrefetchFolder));
            var drive = new DriveInfo(Path.GetPathRoot(SystemPrefetchFolder));
            using (var journal = new NtfsUsnJournal(drive))
            {
                var state = new Win32Api.USN_JOURNAL_DATA();
                var code = journal.GetUsnJournalState(ref state);
                if (code != NtfsUsnJournal.UsnJournalReturnCode.USN_JOURNAL_SUCCESS)
                    throw new Win32Exception((int)code);
                const uint mask = Win32Api.USN_REASON_FILE_CREATE | Win32Api.USN_REASON_FILE_DELETE |
                    Win32Api.USN_REASON_RENAME_OLD_NAME | Win32Api.USN_REASON_RENAME_NEW_NAME |
                    Win32Api.USN_REASON_DATA_OVERWRITE | Win32Api.USN_REASON_DATA_EXTEND |
                    Win32Api.USN_REASON_DATA_TRUNCATION | Win32Api.USN_REASON_BASIC_INFO_CHANGE;
                code = journal.GetUsnJournalEntries(state, mask, out var entries, out _,
                    entry => IsPrefetchJournalRecord(entry, folderId));
                if (code != NtfsUsnJournal.UsnJournalReturnCode.USN_JOURNAL_SUCCESS)
                    throw new Win32Exception((int)code);
                return ReadJournalRows(entries, folderId);
            }
        }

        private static bool IsPrefetchJournalRecord(Win32Api.UsnEntry entry, ulong folderId)
        {
            return entry.IsFile && entry.ParentFileReferenceNumber == folderId &&
                PrefetchFile.IsCandidateName(entry.Name) &&
                PrefetchFile.ImageNameFromArtifact(entry.Name).Length > 0;
        }

        private static List<PrefetchRow> ReadJournalRows(IEnumerable<Win32Api.UsnEntry> entries, ulong folderId)
        {
            var latest = new Dictionary<string, Win32Api.UsnEntry>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in entries)
            {
                if (IsPrefetchJournalRecord(entry, folderId) &&
                    (!latest.TryGetValue(entry.Name, out var previous) || entry.USN > previous.USN))
                    latest[entry.Name] = entry;
            }

            return latest.Values.OrderByDescending(entry => entry.USN)
                .Select(entry => new PrefetchRow(PrefetchFile.ImageNameFromArtifact(entry.Name),
                    DateTime.FromFileTimeUtc(entry.TimeStamp).ToLocalTime(), DescribeJournalEvent(entry.Reason)))
                .ToList();
        }

        private static string DescribeJournalEvent(uint reason)
        {
            if ((reason & Win32Api.USN_REASON_FILE_DELETE) != 0)
                return "Удаление";
            if ((reason & Win32Api.USN_REASON_RENAME_NEW_NAME) != 0)
                return "Переименование (новое имя)";
            if ((reason & Win32Api.USN_REASON_RENAME_OLD_NAME) != 0)
                return "Переименование (старое имя)";
            if ((reason & Win32Api.USN_REASON_FILE_CREATE) != 0)
                return "Создание";
            return "Изменение";
        }

        private sealed class PrefetchRow
        {
            public PrefetchRow(string image, DateTime usnDate, string usnAction)
            {
                Image = image;
                UsnDate = usnDate;
                UsnAction = usnAction;
            }

            public string Image { get; }
            public DateTime UsnDate { get; }
            public string UsnAction { get; }
        }
    }
}
