using JournalTrace.Language;
using System;
using System.Data;
using System.Linq;
using System.Windows.Forms;

namespace JournalTrace.View.Util
{
    internal static class GridFind
    {
        public static TableLayoutPanel CreateBar(TextBox text, Label status, Action findNext, ComboBox field = null)
        {
            var bar = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = field == null ? 3 : 4,
                RowCount = 1,
                Margin = Padding.Empty
            };
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int i = 1; i < bar.ColumnCount; i++)
                bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var button = new Button { Text = LanguageManager.INSTANCE.GetString("find"), Tag = "find", AutoSize = true };
            button.Click += (sender, args) => findNext();
            text.TextChanged += (sender, args) => status.Hide();
            text.KeyDown += (sender, args) =>
            {
                if (args.KeyCode == Keys.Enter)
                {
                    args.SuppressKeyPress = true;
                    findNext();
                }
            };
            bar.Controls.Add(text, 0, 0);
            int buttonColumn = bar.ColumnCount - 2;
            if (field != null)
                bar.Controls.Add(field, 1, 0);
            bar.Controls.Add(button, buttonColumn, 0);
            bar.Controls.Add(status, buttonColumn + 1, 0);
            return bar;
        }

        public static bool SelectNext(DataGridView grid, DataView view, string query, ref string lastQuery, string[] fields = null)
        {
            int count = view.Count;
            int currentRow = grid.CurrentCell?.RowIndex ?? -1;
            bool repeat = string.Equals(query, lastQuery, StringComparison.CurrentCultureIgnoreCase);
            int start = currentRow < 0 ? 0 : currentRow + (repeat ? 1 : 0);
            lastQuery = query;
            var columns = grid.Columns.Cast<DataGridViewColumn>()
                .Where(column => column.Visible && (fields == null || fields.Contains(column.DataPropertyName)))
                .ToArray();

            for (int offset = 0; offset < count; offset++)
            {
                int rowIndex = (start + offset) % count;
                DataRowView row = view[rowIndex];
                foreach (DataGridViewColumn column in columns)
                {
                    object value = row[column.DataPropertyName];
                    DataGridViewCellStyle style = column.DefaultCellStyle;
                    string text = value is IFormattable formatted && !string.IsNullOrEmpty(style.Format)
                        ? formatted.ToString(style.Format, style.FormatProvider)
                        : Convert.ToString(value);
                    if (text.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) < 0)
                        continue;

                    DataGridViewRow match = grid.Rows[rowIndex];
                    grid.CurrentCell = match.Cells[column.Index];
                    grid.ClearSelection();
                    match.Selected = true;
                    return true;
                }
            }
            return false;
        }
    }
}
