using JournalTrace.Entry;
using JournalTrace.Native;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace JournalTrace.View
{
    internal sealed class FormPrefetch : Form
    {
        private static readonly string SystemPrefetchFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Prefetch");

        private readonly Button systemFolder = new Button { Text = "Папка Windows", AutoSize = true };
        private readonly Button openFolder = new Button { Text = "Выбрать папку…", AutoSize = true };
        private readonly Button openFiles = new Button { Text = "Открыть .pf…", AutoSize = true };
        private readonly Label status = new Label { AutoSize = true, Dock = DockStyle.Fill };
        private readonly ContextMenuStrip fileMenu = new ContextMenuStrip();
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
            actions.Controls.AddRange(new Control[] { systemFolder, openFolder, openFiles });
            results.Columns.Add("image", "Имя программы");
            results.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "date",
                HeaderText = "Date",
                ToolTipText = "Последний запуск по местному времени",
                ValueType = typeof(DateTime),
                SortMode = DataGridViewColumnSortMode.Automatic,
                MinimumWidth = 145,
                DefaultCellStyle = new DataGridViewCellStyle
                {
                    Format = "yyyy-MM-dd HH:mm:ss",
                    NullValue = "—"
                }
            });
            results.MultiSelect = false;
            results.ContextMenuStrip = fileMenu;
            results.CellMouseDown += SelectContextRow;
            fileMenu.Opening += (sender, args) =>
            {
                var entry = results.CurrentRow?.Tag as PrefetchRow;
                args.Cancel = entry == null;
                if (entry != null)
                    FillFileMenu(entry);
            };

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(10), ColumnCount = 1, RowCount = 3 };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            status.Padding = new Padding(0, 8, 0, 0);
            status.Text = "Выберите папку или файлы .pf.";
            layout.Controls.Add(actions, 0, 0);
            layout.Controls.Add(results, 0, 1);
            layout.Controls.Add(status, 0, 2);
            Controls.Add(layout);

            systemFolder.Click += async (sender, args) => await LoadAsync(() => Directory.EnumerateFiles(SystemPrefetchFolder));
            openFolder.Click += async (sender, args) =>
            {
                using (var dialog = new FolderBrowserDialog { ShowNewFolderButton = false })
                    if (dialog.ShowDialog(this) == DialogResult.OK)
                    {
                        string folder = dialog.SelectedPath;
                        await LoadAsync(() => Directory.EnumerateFiles(folder));
                    }
            };
            openFiles.Click += async (sender, args) =>
            {
                using (var dialog = new OpenFileDialog { Filter = "Windows Prefetch (*.pf)|*.pf", Multiselect = true })
                    if (dialog.ShowDialog(this) == DialogResult.OK)
                    {
                        string[] files = dialog.FileNames;
                        await LoadAsync(() => files);
                    }
            };
        }

        private async System.Threading.Tasks.Task LoadAsync(Func<IEnumerable<string>> getPaths)
        {
            openFolder.Enabled = openFiles.Enabled = systemFolder.Enabled = false;
            results.Rows.Clear();
            status.Hide();
            try
            {
                var scan = await System.Threading.Tasks.Task.Run(() => ReadFiles(getPaths()));
                if (IsDisposed)
                    return;
                foreach (PrefetchRow row in scan.Rows)
                {
                    int index = results.Rows.Add(row.Image, row.LastRun);
                    results.Rows[index].Tag = row;
                }
                status.Text = scan.HadReadErrors ? "Не удалось прочитать некоторые файлы .pf." : "";
                status.Visible = scan.HadReadErrors;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                if (!IsDisposed)
                {
                    status.Text = "Не удалось открыть папку. " + ex.Message;
                    status.Show();
                }
            }
            finally
            {
                if (!IsDisposed)
                    openFolder.Enabled = openFiles.Enabled = systemFolder.Enabled = true;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                fileMenu.Dispose();
            base.Dispose(disposing);
        }

        private void SelectContextRow(object sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right && e.RowIndex >= 0 && e.ColumnIndex >= 0)
                results.CurrentCell = results.Rows[e.RowIndex].Cells[e.ColumnIndex];
        }

        private void FillFileMenu(PrefetchRow row)
        {
            while (fileMenu.Items.Count > 0)
                fileMenu.Items[0].Dispose();

            var paths = row.ImagePaths
                .Select(recorded =>
                {
                    string local = PrefetchPath.ToExplorerPath(recorded);
                    return new { Display = local ?? recorded, Local = local };
                })
                .GroupBy(path => path.Display, StringComparer.OrdinalIgnoreCase)
                .Select(group => group.First())
                .ToArray();

            if (paths.Length == 0)
                fileMenu.Items.Add(new ToolStripMenuItem("В .pf нет пути к исходному файлу") { Enabled = false });
            else if (paths.Length == 1)
            {
                var path = paths[0];
                fileMenu.Items.Add(CopyPathItem(path.Display, path.Display));
                fileMenu.Items.Add(RevealItem("Показать файл в Проводнике", path.Local));
            }
            else
            {
                foreach (var path in paths)
                {
                    var item = new ToolStripMenuItem(path.Display.Replace("&", "&&")) { ToolTipText = path.Display };
                    item.DropDownItems.Add(RevealItem("Показать файл в Проводнике", path.Local));
                    item.DropDownItems.Add(CopyPathItem("Копировать путь", path.Display));
                    fileMenu.Items.Add(item);
                }
            }
        }

        private ToolStripMenuItem CopyPathItem(string label, string path)
        {
            var item = new ToolStripMenuItem(label.Replace("&", "&&")) { ToolTipText = "Скопировать путь" };
            item.Click += (sender, args) =>
            {
                try
                {
                    Clipboard.SetText(path);
                }
                catch (ExternalException)
                {
                    MessageBox.Show(this, "Не удалось скопировать путь.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            };
            return item;
        }

        private ToolStripMenuItem RevealItem(string label, string path)
        {
            var item = new ToolStripMenuItem(label) { Enabled = File.Exists(path) };
            if (!item.Enabled)
                item.Text += " (файл недоступен)";
            item.Click += (sender, args) =>
            {
                if (!PrefetchPath.TrySelectInExplorer(path))
                    MessageBox.Show(this, "Не удалось показать файл в Проводнике.", Text,
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
            };
            return item;
        }

        private static ScanResult ReadFiles(IEnumerable<string> paths)
        {
            var scan = new ScanResult();
            foreach (string path in paths)
            {
                if (!path.EndsWith(".pf", StringComparison.OrdinalIgnoreCase))
                    continue;
                try
                {
                    string image = PrefetchFile.ReadImageName(path, out DateTime? lastRun, out string[] imagePaths);
                    if (!PrefetchFile.HasExeExtension(image) && PrefetchFile.IsCandidateName(Path.GetFileName(path)))
                        scan.Rows.Add(new PrefetchRow(image, lastRun, imagePaths));
                }
                catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException)
                {
                    scan.HadReadErrors = true;
                }
            }
            return scan;
        }

        private sealed class ScanResult
        {
            public readonly List<PrefetchRow> Rows = new List<PrefetchRow>();
            public bool HadReadErrors;
        }

        private sealed class PrefetchRow
        {
            public PrefetchRow(string image, DateTime? lastRun, string[] imagePaths)
            {
                Image = image;
                LastRun = lastRun;
                ImagePaths = imagePaths;
            }

            public string Image { get; }
            public DateTime? LastRun { get; }
            public string[] ImagePaths { get; }
        }
    }
}
