using System.Drawing;
using System.Windows.Forms;

namespace CodeWindowTabs
{
    internal sealed class HelpDialog : Form
    {
        internal const string UserGuideText =
@"Code Window Tabs gives your open Visual Studio Code project windows one shared tab strip.

COMMON CONTROLS

Select a project
  Click its tab. A normal tab click exits side-by-side mode and leaves only that
  project selected.

Reorder projects
  Drag a visible tab until the blue insertion line appears. A short click still
  selects the tab.

Move and resize
  Drag the dotted grip or blank strip space to move the group. Resize the visible
  VS Code window in single-window mode to change the shared size. A group move
  moves both side-by-side panes together.

Maximize or restore
  Double-click the dotted grip, or use the three-dot group menu. A side-by-side
  pair maximizes and restores as one shared group.

OPEN SIDE BY SIDE

Right-click a non-active project tab and choose Open side by side. The active
project is placed on the left, the captured tab on the right, and the tab strip
spans both equal panes. Both member tabs are checked; other managed projects stay
minimized.

The shared body must be at least 600 pixels wide and 180 pixels tall so each pane
receives at least 300 pixels of width. The layout has exactly two fixed panes with
no divider, ratio, persistence, or detach. Clicking any managed tab exits split.
Closing, releasing, or externally minimizing, maximizing, or moving either member
also returns to a valid single-project state.

OPEN ANOTHER PROJECT

Click the + button, choose a Visual Studio Code edition, and select:

  - New Window
  - Open Folder...

Use Choose custom VS Code executable... for a portable or nonstandard install.

RELEASE A PROJECT

Right-click a project tab and choose Release this window. The window becomes
independent. To bring released projects back, open the three-dot group menu and
choose Include released windows again.

The three-dot menu contains actions for the whole group. A tab's right-click menu
contains actions for that individual project.

RECOVERY

Close projects with VS Code's normal close button. VS Code continues to handle
its save prompts.

If Code Window Tabs exits unexpectedly, restore each VS Code window from the
Windows taskbar. The projects and VS Code processes remain independent.

When the utility exits normally, it attempts to restore each managed window to
its original position and state. If Windows cannot confirm restoration, use the
affected window's taskbar menu, or press Alt+Space and choose Move or Restore.

TROUBLESHOOTING

- If no tabs appear, open project folders in separate VS Code windows and wait a
  few seconds. Code Window Tabs manages windows for the current user and visible
  desktop.
- If a tab behaves independently, use Include released windows again.
- If focus or placement is rejected, activate or move that VS Code window once,
  then retry.
- If Open side by side is disabled, choose a different non-active valid tab or
  leave an existing split. If its size warning appears, resize the group to at
  least 600 usable pixels wide and 180 pixels tall. After a pane placement warning,
  restore the affected window from the taskbar and retry.
- If a custom launch fails, confirm the executable still exists or choose it again.
- If Windows displays an unknown-publisher warning, the executable is currently
  unsigned. Use only a binary whose origin you trust.

Code Window Tabs does not request administrator access, install hooks, inject
into VS Code, change VS Code settings, collect telemetry, or use the network.";

        internal HelpDialog()
        {
            Text = "Code Window Tabs Help";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(620, 520);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = SystemFonts.MessageBoxFont;

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Padding = new Padding(12)
            };
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44F));

            var heading = new Label
            {
                AutoSize = true,
                Dock = DockStyle.Fill,
                Font = new Font(Font, FontStyle.Bold),
                Padding = new Padding(0, 0, 0, 8),
                Text = "Controls, recovery, and troubleshooting"
            };
            var guide = new TextBox
            {
                AccessibleName = "Code Window Tabs user guide",
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                Text = UserGuideText,
                WordWrap = true
            };
            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(0, 8, 0, 0)
            };
            var close = new Button
            {
                DialogResult = DialogResult.OK,
                Name = "helpCloseButton",
                Text = "Close",
                Width = 90
            };
            close.Click += delegate { Close(); };
            buttons.Controls.Add(close);
            layout.Controls.Add(heading, 0, 0);
            layout.Controls.Add(guide, 0, 1);
            layout.Controls.Add(buttons, 0, 2);
            Controls.Add(layout);
            AcceptButton = close;
            CancelButton = close;
            KeyPreview = true;
            KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode != Keys.Escape) return;
                Close();
                e.SuppressKeyPress = true;
            };
        }
    }
}
