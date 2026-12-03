using JournalTrace.Entry;
using JournalTrace.Language;
using JournalTrace.View.Util;
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace JournalTrace.View
{
    internal sealed class FormSuspicious : Form
    {
        private static readonly (string Label, string[] Columns)[] FindFields =
        {
            ("Имя", new[] { "Старое имя", "Новое имя" }),
            ("Старое имя", new[] { "Старое имя" }),
            ("Новое имя", new[] { "Новое имя" }),
            ("Дата", new[] { "Дата" }),
            ("Папка", new[] { "Папка" }),
            ("FRN", new[] { "FRN" }),
            ("Все столбцы", null)
        };

        private readonly USNEntry[] entries;
        private readonly Dictionary<ulong, ResolvableIdentifier> directories;
        private readonly Label status = new Label { AutoSize = true, Dock = DockStyle.Fill, Padding = new Padding(0, 4, 0, 8) };
        private readonly TextBox findText = new TextBox { Dock = DockStyle.Fill };
        private readonly ComboBox findField = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            AccessibleName = "Поле поиска",
            Width = 132
        };
        private readonly Label findStatus = new Label { AutoSize = true, Anchor = AnchorStyles.Left, Visible = false };
        private readonly DataGridView grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        };
        private DataTable results;
        private string lastFindQuery;

        public FormSuspicious(EntryManager manager)
        {
            entries = manager.USNEntries.Values.ToArray();
            directories = new Dictionary<ulong, ResolvableIdentifier>(manager.parentFileReferenceIdentifiers);
            Text = "View Suspicious";
            Font = SystemFonts.MessageBoxFont;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(1080, 500);
            MinimumSize = new Size(740, 320);
            status.Text = "Поиск переименований файлов внутри папок…";
            findText.AccessibleName = LanguageManager.INSTANCE.GetString("find");
            findStatus.Text = LanguageManager.INSTANCE.GetString("findnomatches");
            findField.Items.AddRange(FindFields.Select(field => field.Label).ToArray());
            findField.SelectedIndex = 0;
            findField.SelectedIndexChanged += (sender, args) =>
            {
                lastFindQuery = null;
                findStatus.Hide();
            };

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(10), ColumnCount = 1, RowCount = 3 };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 31));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.Controls.Add(status, 0, 0);
            layout.Controls.Add(GridFind.CreateBar(findText, findStatus, FindNext, findField), 0, 1);
            layout.Controls.Add(grid, 0, 2);
            Controls.Add(layout);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.F) && findText.Focus())
            {
                findText.SelectAll();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void FindNext()
        {
            string query = findText.Text;
            findStatus.Visible = results != null && query.Length > 0 &&
                !GridFind.SelectNext(grid, results.DefaultView, query, ref lastFindQuery,
                    FindFields[findField.SelectedIndex].Columns);
        }

        protected override async void OnShown(EventArgs e)
        {
            base.OnShown(e);
            DataTable table = await Task.Run(() => BuildResults(entries, directories));
            if (IsDisposed)
            {
                table.Dispose();
                return;
            }
            results = table;
            grid.DataSource = table;
            grid.Columns["Дата"].DefaultCellStyle.Format = "dd.MM.yyyy HH:mm:ss";
            grid.Columns["Дата"].MinimumWidth = 145;
            grid.Columns["Папка"].FillWeight = 155;
            status.Text = table.Rows.Count == 0
                ? "В загруженном журнале не найдено переименований файлов внутри одной папки."
                : $"Переименований файлов внутри одной папки — {table.Rows.Count}";
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                grid.DataSource = null;
                results?.Dispose();
            }
            base.Dispose(disposing);
        }

        private static DataTable BuildResults(IEnumerable<USNEntry> source, IDictionary<ulong, ResolvableIdentifier> directories)
        {
            var table = new DataTable();
            table.Columns.Add("Дата", typeof(DateTime));
            table.Columns.Add("Старое имя");
            table.Columns.Add("Новое имя");
            table.Columns.Add("Папка");
            table.Columns.Add("FRN", typeof(ulong));
            foreach (var rename in InPlaceRenames.Find(source).Reverse())
            {
                string path = DirectoryName(directories, rename.After.ParentFileReference);
                table.Rows.Add(rename.After.TimestampUtc.ToLocalTime(), rename.Before.Name, rename.After.Name,
                    path, rename.After.FileReference);
            }
            return table;
        }

        private static string DirectoryName(IDictionary<ulong, ResolvableIdentifier> directories, ulong id)
        {
            return directories.TryGetValue(id, out var directory) ? directory.ResolvedID : "FRN " + id;
        }
    }
}
