using System;
using System.ComponentModel;
using System.Configuration;
using System.Drawing;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace JournalTrace.View.Util
{
    internal static class AppTheme
    {
        private static readonly Color Canvas = Color.FromArgb(29, 31, 37);
        private static readonly Color Surface = Color.FromArgb(37, 40, 48);
        private static readonly Color Input = Color.FromArgb(24, 27, 33);
        private static readonly Color Line = Color.FromArgb(75, 81, 95);
        private static readonly Color Muted = Color.FromArgb(177, 187, 202);
        private static readonly Color Selection = Color.FromArgb(47, 73, 117);
        private static readonly Color Accent = Color.FromArgb(129, 180, 249);
        internal static readonly Color Text = Color.FromArgb(232, 237, 244);
        internal static readonly Color Warning = Color.FromArgb(255, 110, 121);

        private static readonly ConditionalWeakTable<Control, Action> Restore = new ConditionalWeakTable<Control, Action>();
        private static readonly ToolStripManagerRenderMode OriginalMenuMode = ToolStripManager.RenderMode;
        private static readonly ToolStripRenderer OriginalMenuRenderer = ToolStripManager.Renderer;
        private static readonly ToolStripRenderer DarkMenuRenderer = new DarkMenu();

        public static bool IsDark { get; private set; } = ReadPreference();

        public static void Register(Form form)
        {
            if (IsDark)
                ToolStripManager.Renderer = DarkMenuRenderer;
            form.HandleCreated += (sender, args) => ApplyCaption(form);
            Apply(form);
        }

        public static void Select(bool dark)
        {
            IsDark = dark;
            if (dark)
                ToolStripManager.Renderer = DarkMenuRenderer;
            else if (OriginalMenuMode == ToolStripManagerRenderMode.Custom)
                ToolStripManager.Renderer = OriginalMenuRenderer;
            else
                ToolStripManager.RenderMode = OriginalMenuMode;

            foreach (Form form in Application.OpenForms)
                Apply(form);
            try
            {
                Properties.Settings.Default.DarkTheme = dark;
                Properties.Settings.Default.Save();
            }
            catch (Exception ex) when (ex is ConfigurationErrorsException || ex is UnauthorizedAccessException || ex is IOException)
            {
                // Keep the selected theme active if user preferences cannot be saved.
            }
        }

        public static void Apply(Control control)
        {
            if (control is DataGridView grid)
            {
                ApplyGridPalette(grid);
            }
            else if (IsDark)
            {
                Restore.GetValue(control, Capture);
                ApplyDark(control);
            }
            else if (Restore.TryGetValue(control, out Action restore))
            {
                restore();
                Restore.Remove(control);
            }

            if (control is Form form && form.IsHandleCreated)
                ApplyCaption(form);
            if (control is TreeView tree)
                ApplyTreeNodes(tree.Nodes);
            foreach (Control child in control.Controls)
                Apply(child);
            control.Invalidate();
        }

        public static void ApplyTreeNodes(TreeNodeCollection nodes)
        {
            foreach (TreeNode node in nodes)
            {
                if (node.ForeColor == Color.Gray || node.ForeColor == Muted)
                    node.ForeColor = IsDark ? Muted : Color.Gray;
                ApplyTreeNodes(node.Nodes);
            }
        }

        private static bool ReadPreference()
        {
            try { return Properties.Settings.Default.DarkTheme; }
            catch (ConfigurationErrorsException) { return false; }
        }

        private static Action Capture(Control control)
        {
            var properties = TypeDescriptor.GetProperties(control);
            Color background = properties[nameof(Control.BackColor)].ShouldSerializeValue(control) ? control.BackColor : Color.Empty;
            Color foreground = properties[nameof(Control.ForeColor)].ShouldSerializeValue(control) ? control.ForeColor : Color.Empty;
            Action restoreOptions = () => { };

            if (control is Button button)
            {
                FlatStyle flatStyle = button.FlatStyle;
                bool visualStyles = button.UseVisualStyleBackColor;
                Color border = button.FlatAppearance.BorderColor;
                Color hover = button.FlatAppearance.MouseOverBackColor;
                Color pressed = button.FlatAppearance.MouseDownBackColor;
                restoreOptions = () =>
                {
                    button.FlatStyle = flatStyle;
                    button.UseVisualStyleBackColor = visualStyles;
                    button.FlatAppearance.BorderColor = border;
                    button.FlatAppearance.MouseOverBackColor = hover;
                    button.FlatAppearance.MouseDownBackColor = pressed;
                };
            }
            else if (control is ComboBox combo)
            {
                FlatStyle flatStyle = combo.FlatStyle;
                restoreOptions = () => combo.FlatStyle = flatStyle;
            }
            else if (control is ThemeProgressBar progress)
            {
                restoreOptions = () => progress.SetDark(false);
            }

            return () =>
            {
                control.BackColor = background;
                control.ForeColor = foreground;
                restoreOptions();
            };
        }

        private static void ApplyDark(Control control)
        {
            Color originalText = control.ForeColor;
            control.ForeColor = originalText == Color.Blue || originalText == Accent ? Accent :
                originalText == SystemColors.GrayText || originalText == SystemColors.ControlDarkDark || originalText == Muted ? Muted : Text;

            switch (control)
            {
                case Button button:
                    button.FlatStyle = FlatStyle.Flat;
                    button.UseVisualStyleBackColor = false;
                    button.BackColor = Surface;
                    button.FlatAppearance.BorderColor = Line;
                    button.FlatAppearance.MouseOverBackColor = Selection;
                    button.FlatAppearance.MouseDownBackColor = Line;
                    break;
                case ComboBox combo:
                    combo.FlatStyle = FlatStyle.Flat;
                    combo.BackColor = Input;
                    break;
                case TextBoxBase _:
                case ListBox _:
                case TreeView _:
                    control.BackColor = Input;
                    break;
                case ThemeProgressBar progress:
                    progress.SetDark(true);
                    break;
                case ToolStrip _:
                    control.BackColor = Surface;
                    break;
                case Panel panel when panel.BackColor == SystemColors.ControlDark || panel.BackColor == Line:
                    panel.BackColor = Line;
                    break;
                case Form _:
                case Panel _:
                case UserControl _:
                case GroupBox _:
                    control.BackColor = Canvas;
                    break;
            }
        }

        private static void ApplyGridPalette(DataGridView grid)
        {
            grid.EnableHeadersVisualStyles = !IsDark;
            // A grid can inherit the dark text color before its own styles have been initialized.
            // Use the system palette as the source for light-mode colors.
            if (IsDark)
            {
                grid.BackgroundColor = Input;
                grid.GridColor = Line;
                SetGridColors(grid.DefaultCellStyle, Input, Text, Selection, Text);
                SetGridColors(grid.AlternatingRowsDefaultCellStyle, Canvas, Text, Selection, Text);
                SetGridColors(grid.ColumnHeadersDefaultCellStyle, Surface, Text, Selection, Text);
                SetGridColors(grid.RowHeadersDefaultCellStyle, Surface, Text, Selection, Text);
            }
            else
            {
                grid.BackgroundColor = SystemColors.AppWorkspace;
                grid.GridColor = SystemColors.ControlDark;
                SetGridColors(grid.DefaultCellStyle, SystemColors.Window, SystemColors.ControlText,
                    SystemColors.Highlight, SystemColors.HighlightText);
                SetGridColors(grid.AlternatingRowsDefaultCellStyle, Color.Empty, Color.Empty, Color.Empty, Color.Empty);
                SetGridColors(grid.ColumnHeadersDefaultCellStyle, SystemColors.Control, SystemColors.WindowText,
                    SystemColors.Highlight, SystemColors.HighlightText);
                SetGridColors(grid.RowHeadersDefaultCellStyle, SystemColors.Control, SystemColors.WindowText,
                    SystemColors.Highlight, SystemColors.HighlightText);
            }
        }

        private static void SetGridColors(DataGridViewCellStyle style, Color background, Color foreground,
            Color selectionBackground, Color selectionForeground)
        {
            style.BackColor = background;
            style.ForeColor = foreground;
            style.SelectionBackColor = selectionBackground;
            style.SelectionForeColor = selectionForeground;
        }

        private static void ApplyCaption(Form form)
        {
            const int immersiveDarkMode = 20;
            const int captionColor = 35;
            const int captionText = 36;
            int preferredFrame = IsDark ? 1 : 0;
            int background = IsDark ? ColorTranslator.ToWin32(Canvas) : -1;
            int foreground = IsDark ? ColorTranslator.ToWin32(Text) : -1;
            DwmSetWindowAttribute(form.Handle, immersiveDarkMode, ref preferredFrame, sizeof(int));
            DwmSetWindowAttribute(form.Handle, captionColor, ref background, sizeof(int));
            DwmSetWindowAttribute(form.Handle, captionText, ref foreground, sizeof(int));
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        private sealed class DarkMenu : ToolStripProfessionalRenderer
        {
            public DarkMenu() : base(new DarkMenuColors()) { }

            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
            {
                e.TextColor = e.Item.Enabled ? Text : Muted;
                base.OnRenderItemText(e);
            }
        }

        private sealed class DarkMenuColors : ProfessionalColorTable
        {
            public override Color MenuStripGradientBegin => Surface;
            public override Color MenuStripGradientEnd => Surface;
            public override Color ToolStripDropDownBackground => Surface;
            public override Color ImageMarginGradientBegin => Surface;
            public override Color ImageMarginGradientMiddle => Surface;
            public override Color ImageMarginGradientEnd => Surface;
            public override Color MenuItemSelected => Selection;
            public override Color MenuItemSelectedGradientBegin => Selection;
            public override Color MenuItemSelectedGradientEnd => Selection;
            public override Color MenuItemPressedGradientBegin => Surface;
            public override Color MenuItemPressedGradientMiddle => Surface;
            public override Color MenuItemPressedGradientEnd => Surface;
            public override Color MenuBorder => Line;
            public override Color MenuItemBorder => Line;
            public override Color SeparatorDark => Line;
            public override Color SeparatorLight => Surface;
            public override Color CheckBackground => Accent;
            public override Color CheckSelectedBackground => Accent;
            public override Color CheckPressedBackground => Accent;
        }
    }
}
