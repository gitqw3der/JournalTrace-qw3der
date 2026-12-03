using JournalTrace.Entry;
using JournalTrace.Language;
using JournalTrace.Native;
using JournalTrace.View.Util;
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace JournalTrace.View.Layout
{
    public partial class GridLayout : UserControl, ILayout
    {
        private static readonly (string Key, uint Flag)[] ReasonFilters =
        {
            ("reasondeleted", Win32Api.USN_REASON_FILE_DELETE),
            ("reasonrenamenew", Win32Api.USN_REASON_RENAME_NEW_NAME),
            ("reasonrenameold", Win32Api.USN_REASON_RENAME_OLD_NAME),
            ("reasonbasicinfo", Win32Api.USN_REASON_BASIC_INFO_CHANGE),
            ("reasonstream", Win32Api.USN_REASON_STREAM_CHANGE)
        };

        private enum FilterMode { Any, Include, Exclude }

        private readonly EntryManager entryManager;
        private readonly ComboBox[] reasonModes = new ComboBox[ReasonFilters.Length];
        private readonly TextBox findText = new TextBox { AccessibleName = "Find", Dock = DockStyle.Fill };
        private readonly Label findStatus = new Label
        {
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Tag = "findnomatches",
            Visible = false
        };
        private string searchCondition = "";
        private string lastFindQuery;

        public GridLayout(EntryManager manager)
        {
            entryManager = manager;
            InitializeComponent();

            comboSearch.SelectedIndex = 1;
            datagJournalEntries.Tag = new string[] { null, "name", "date", "reason", "directory" };
            comboSearch.Tag = new string[] { null, "name", "date", "reason", "directory" };
            SetUpGrid();
            datagJournalEntries.CellToolTipTextNeeded += ShowDirectoryToolTip;
        }

        private void SetUpGrid()
        {
            string[] columnNames = { "USN", "name", "date", "reason", "directory" };
            int[] widths = { 88, 200, 115, 300, 500 };
            datagJournalEntries.AutoGenerateColumns = false;
            datagJournalEntries.AllowUserToAddRows = false;
            for (int i = 0; i < columnNames.Length; i++)
            {
                datagJournalEntries.Columns.Add(new DataGridViewTextBoxColumn
                {
                    Name = columnNames[i],
                    DataPropertyName = columnNames[i],
                    HeaderText = columnNames[i],
                    Width = widths[i],
                    SortMode = DataGridViewColumnSortMode.Automatic
                });
            }

            var searchBar = new Panel { Margin = Padding.Empty, Size = new Size(Width, 33), Dock = DockStyle.Fill };
            searchBar.Controls.AddRange(new Control[] { txtSearch, comboSearch, btSearch, btSearchClear });

            var filters = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = Padding.Empty,
                Padding = new Padding(0, 0, 0, 4)
            };
            for (int i = 0; i < ReasonFilters.Length; i++)
            {
                string key = ReasonFilters[i].Key;
                string name = LanguageManager.INSTANCE.GetString(key);
                var label = new Label { AutoSize = true, Text = name, Tag = key };
                var mode = new ComboBox
                {
                    DropDownStyle = ComboBoxStyle.DropDownList,
                    Width = 123,
                    AccessibleName = name,
                    Tag = new[] { "reasonany", "reasoninclude", "reasonexclude" }
                };
                mode.Items.AddRange(new object[] { "Any", "Include", "Exclude" });
                mode.SelectedIndex = (int)FilterMode.Any;
                mode.SelectionChangeCommitted += (sender, args) => ApplyFilters();
                reasonModes[i] = mode;

                var choice = new FlowLayoutPanel
                {
                    AutoSize = true,
                    AutoSizeMode = AutoSizeMode.GrowAndShrink,
                    FlowDirection = FlowDirection.TopDown,
                    WrapContents = false,
                    Margin = Padding.Empty
                };
                choice.Controls.Add(label);
                choice.Controls.Add(mode);
                filters.Controls.Add(choice);
            }

            var findBar = GridFind.CreateBar(findText, findStatus, FindNext);

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4 };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 33));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 31));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.Controls.Add(searchBar, 0, 0);
            layout.Controls.Add(filters, 0, 1);
            layout.Controls.Add(findBar, 0, 2);
            datagJournalEntries.Dock = DockStyle.Fill;
            layout.Controls.Add(datagJournalEntries, 0, 3);
            Controls.Add(layout);
        }

        internal bool FocusFind()
        {
            if (!findText.Focus())
                return false;
            findText.SelectAll();
            return true;
        }

        private void FindNext()
        {
            string query = findText.Text;
            findStatus.Hide();
            if (query.Length == 0 || datagJournalEntries.DataSource == null)
                return;

            findStatus.Visible = !GridFind.SelectNext(datagJournalEntries, dataSourceEntries.DefaultView, query, ref lastFindQuery);
        }

        public void Clean()
        {
            datagJournalEntries.DataSource = null;
            dataSourceEntries?.Dispose();
            datagJournalEntries.Rows.Clear();
            datagJournalEntries.Dispose();
        }

        public Control GetControl() => this;

        public DataTable dataSourceEntries;

        public async void LoadData(FormMain form)
        {
            var table = new DataTable();
            table.Columns.Add("USN", typeof(long));
            table.Columns.Add("name", typeof(string));
            table.Columns.Add("date", typeof(string));
            table.Columns.Add("reason", typeof(string));
            table.Columns.Add("directory", typeof(string));
            foreach (var filter in ReasonFilters)
                table.Columns.Add(filter.Key, typeof(bool));

            await Task.Run(() =>
            {
                foreach (USNEntry entry in entryManager.USNEntries.Values)
                {
                    var values = new object[5 + ReasonFilters.Length];
                    values[0] = entry.USN;
                    values[1] = entry.Name;
                    values[2] = entry.Time;
                    values[3] = entry.Reason;
                    values[4] = entryManager.parentFileReferenceIdentifiers[entry.ParentFileReference].ResolvedID;
                    for (int i = 0; i < ReasonFilters.Length; i++)
                        values[5 + i] = (entry.ReasonFlags & ReasonFilters[i].Flag) != 0;
                    table.Rows.Add(values);
                }
            });

            if (IsDisposed)
            {
                table.Dispose();
                return;
            }

            dataSourceEntries = table;
            ApplyFilters();
            datagJournalEntries.DataSource = dataSourceEntries;
            LanguageManager.INSTANCE.UpdateControl(datagJournalEntries);
            form.ShowLayoutOption(true);
        }

        private void btSearch_Click(object sender, EventArgs e)
        {
            string field = datagJournalEntries.Columns[comboSearch.SelectedIndex].DataPropertyName;
            string expression = field == "USN" ? "Convert([USN], 'System.String')" : $"[{field}]";
            searchCondition = txtSearch.TextLength == 0 ? "" : $"{expression} LIKE '%{EscapeSearch(txtSearch.Text)}%'";
            ApplyFilters();
        }

        private static string EscapeSearch(string text)
        {
            var result = new StringBuilder();
            foreach (char character in text)
            {
                switch (character)
                {
                    case '\'':
                        result.Append("''");
                        break;
                    case '%':
                    case '*':
                    case '[':
                    case ']':
                        result.Append('[').Append(character).Append(']');
                        break;
                    default:
                        result.Append(character);
                        break;
                }
            }
            return result.ToString();
        }

        private void ApplyFilters()
        {
            if (dataSourceEntries == null)
                return;

            var conditions = new List<string>();
            var included = new List<string>();
            for (int i = 0; i < ReasonFilters.Length; i++)
            {
                string column = ReasonFilters[i].Key;
                switch ((FilterMode)reasonModes[i].SelectedIndex)
                {
                    case FilterMode.Include:
                        included.Add($"[{column}] = True");
                        break;
                    case FilterMode.Exclude:
                        conditions.Add($"[{column}] = False");
                        break;
                }
            }

            if (included.Count > 0)
                conditions.Add("(" + string.Join(" OR ", included) + ")");
            if (searchCondition.Length > 0)
                conditions.Add(searchCondition);
            dataSourceEntries.DefaultView.RowFilter = string.Join(" AND ", conditions);
            lastFindQuery = null;
            findStatus.Hide();
        }

        private void txtSearch_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
                btSearch_Click(this, null);
        }

        private void btSearchClear_Click(object sender, EventArgs e)
        {
            txtSearch.Clear();
            searchCondition = "";
            foreach (ComboBox mode in reasonModes)
                mode.SelectedIndex = (int)FilterMode.Any;
            ApplyFilters();
        }

        private void datagJournalEntries_CellMouseDown(object sender, DataGridViewCellMouseEventArgs e)
        {
            ContextMenuHelper.INSTANCE.ShowContext(datagJournalEntries, e);
        }

        private void ShowDirectoryToolTip(object sender, DataGridViewCellToolTipTextNeededEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0 ||
                datagJournalEntries.Columns[e.ColumnIndex].Name != "directory")
                return;

            if (!(datagJournalEntries.Rows[e.RowIndex].Cells[0].Value is long usn) ||
                !entryManager.USNEntries.TryGetValue(usn, out USNEntry entry) ||
                !entryManager.parentFileReferenceIdentifiers.TryGetValue(entry.ParentFileReference, out var directory))
                return;

            if (directory.IsHistorical)
                e.ToolTipText = LanguageManager.INSTANCE.GetString("directoryhistorical");
            else if (!directory.HasLivePath)
                e.ToolTipText = LanguageManager.INSTANCE.GetString("directoryunavailable");
        }
    }
}
