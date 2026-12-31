using System;
using System.Drawing;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Akis {
// Gives the Windows controls the colours of the current theme. LangForms walks every window and calls Apply for each control.
static class ThemeForms {
    static readonly ConditionalWeakTable<Control, object> hooked = new(), standard = new();

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr window, string app, string ids);

    public static void Menus() => ToolStripManager.Renderer = ThemeColors.Dark ? new DarkMenus() : new ToolStripProfessionalRenderer();

    public static void Apply(Control c) {
        if (!hooked.TryGetValue(c, out _)) { hooked.Add(c, null); c.HandleCreated += (_, _) => Native(c); }
        Color back = ThemeColors.Back(c.BackColor), fore = ThemeColors.Fore(c.ForeColor);
        if (back != c.BackColor) c.BackColor = back;
        if (fore != c.ForeColor) c.ForeColor = fore;
        if (c is Button b) {
            // the system draws a standard button light whatever its colours are
            if (b.FlatStyle == FlatStyle.Standard && !standard.TryGetValue(b, out _)) standard.Add(b, null);
            if (standard.TryGetValue(b, out _)) {
                b.FlatStyle = ThemeColors.Dark ? FlatStyle.Flat : FlatStyle.Standard;
                if (!ThemeColors.Dark) b.UseVisualStyleBackColor = true;
            } else if (b.FlatStyle == FlatStyle.Flat) {
                b.FlatAppearance.BorderColor = b.BackColor;
                b.FlatAppearance.MouseOverBackColor = ControlPaint.Light(b.BackColor, 0.12f);
                b.FlatAppearance.MouseDownBackColor = ControlPaint.Dark(b.BackColor, 0.08f);
            }
        }
        if (c is ComboBox box) box.FlatStyle = ThemeColors.Dark ? FlatStyle.Flat : FlatStyle.Standard;
        if (c.IsHandleCreated) Native(c);
    }
    // the title bar and the scroll bars are drawn by Windows
    static void Native(Control c) {
        if (c is Form) { int on = ThemeColors.Dark ? 1 : 0; DwmSetWindowAttribute(c.Handle, 20, ref on, sizeof(int)); }
        else if (c is ComboBox) SetWindowTheme(c.Handle, ThemeColors.Dark ? "DarkMode_CFD" : "CFD", null);
        else if (c is ListBox || c is TextBoxBase || c is ScrollableControl { AutoScroll: true }) SetWindowTheme(c.Handle, ThemeColors.Dark ? "DarkMode_Explorer" : "Explorer", null);
    }

    class DarkMenus : ToolStripProfessionalRenderer {
        public DarkMenus() : base(new DarkColors()) { RoundedEdges = false; }
        static Color Text(ToolStripItem item) => item.Enabled ? ThemeColors.Ink(true) : Color.FromArgb(120, 134, 134);
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) { e.TextColor = Text(e.Item); base.OnRenderItemText(e); }
        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e) { e.ArrowColor = Text(e.Item); base.OnRenderArrow(e); }
    }
    class DarkColors : ProfessionalColorTable {
        static readonly Color panel = Color.FromArgb(33, 48, 49), hover = Color.FromArgb(52, 78, 78), border = Color.FromArgb(58, 80, 80);
        public override Color ToolStripDropDownBackground => panel;
        public override Color ImageMarginGradientBegin => panel;
        public override Color ImageMarginGradientMiddle => panel;
        public override Color ImageMarginGradientEnd => panel;
        public override Color MenuBorder => border;
        public override Color MenuItemBorder => hover;
        public override Color MenuItemSelected => hover;
        public override Color SeparatorDark => border;
        public override Color SeparatorLight => panel;
        public override Color CheckBackground => hover;
        public override Color CheckSelectedBackground => hover;
        public override Color CheckPressedBackground => hover;
    }
}
}
