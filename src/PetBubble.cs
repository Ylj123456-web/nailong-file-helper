using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

internal sealed class PetBubble : Form
{
    private readonly Label heading = new Label(), filename = new Label(), detail = new Label();
    private readonly Button yes = new Button(), no = new Button(), stop = new Button();
    private readonly ToolTip hint = new ToolTip();
    private bool onLeft;
    internal Action Confirm, Cancel, Stop;
    internal PetBubble()
    {
        Text = "小龙就近确认"; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true;
        AutoScaleMode = AutoScaleMode.None; ClientSize = new Size(292, 148); BackColor = Color.FromArgb(255, 249, 246);
        Font = new Font("Microsoft YaHei UI", 9); KeyPreview = true;
        heading.SetBounds(17, 12, 225, 27); heading.Font = new Font(Font.FontFamily, 13, FontStyle.Bold); heading.ForeColor = Color.FromArgb(49, 46, 35);
        filename.SetBounds(17, 44, 251, 23); filename.AutoEllipsis = true; filename.UseMnemonic = false; filename.ForeColor = Color.FromArgb(120, 111, 109);
        detail.SetBounds(17, 69, 251, 18); detail.Font = new Font(Font.FontFamily, 8); detail.ForeColor = Color.FromArgb(133, 125, 116);
        yes.SetBounds(17, 101, 114, 31); no.SetBounds(139, 101, 132, 31); stop.SetBounds(244, 11, 27, 25);
        Style(yes, Color.FromArgb(112, 143, 65), Color.White); Style(no, Color.FromArgb(244, 236, 232), Color.FromArgb(129, 116, 114));
        Style(stop, BackColor, Color.FromArgb(130, 120, 110)); stop.Text = "×"; hint.SetToolTip(stop, "停止本批（Esc）");
        yes.Text = "是的就是它"; no.Text = "不对，搞错了";
        yes.Click += delegate { if (Confirm != null) Confirm(); };
        no.Click += delegate { if (Cancel != null) Cancel(); };
        stop.Click += delegate { if (Stop != null) Stop(); };
        KeyDown += delegate(object sender, KeyEventArgs e) { if (e.KeyCode == Keys.Escape && Stop != null) { e.Handled = true; Stop(); } };
        Controls.AddRange(new Control[] { heading, filename, detail, yes, no, stop });
        no.TabIndex = 0; yes.TabIndex = 1; stop.TabIndex = 2;
        FormClosing += delegate(object sender, FormClosingEventArgs e) { if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; if (Stop != null) Stop(); } };
        ScreenCoordinates.ScaleForm(this);
    }
    private static void Style(Button button, Color background, Color foreground)
    {
        button.FlatStyle = FlatStyle.Flat; button.FlatAppearance.BorderSize = 0; button.BackColor = background; button.ForeColor = foreground; button.Cursor = Cursors.Hand;
        Action round = delegate {
            using (var path = new GraphicsPath())
            {
                int r = Math.Min(14, button.Height - 1), w = button.Width - 1, h = button.Height - 1;
                path.AddArc(0, 0, r, r, 180, 90); path.AddArc(w-r, 0, r, r, 270, 90);
                path.AddArc(w-r, h-r, r, r, 0, 90); path.AddArc(0, h-r, r, r, 90, 90); path.CloseFigure();
                var old = button.Region; button.Region = new Region(path); if (old != null) old.Dispose();
            }
        };
        round(); button.SizeChanged += delegate { round(); };
    }
    internal void UpdateContent(string title, string name, string path, string status, bool confirm, bool permanent)
    {
        heading.Text = title; filename.Text = name; detail.Text = status;
        hint.SetToolTip(filename, path); hint.SetToolTip(detail, status); hint.SetToolTip(this, path);
        yes.Visible = confirm; yes.Text = permanent ? "确认永久删除" : "是的就是它";
        no.Text = confirm ? "不对，搞错了" : "知道啦";
        stop.Visible = confirm;
        // No implicit Enter confirmation: focus starts on the cancel choice.
        ActiveControl = no;
    }
    internal void AnchorTo(Rectangle pet)
    {
        Rectangle area = Screen.FromRectangle(pet).WorkingArea;
        onLeft = pet.Left - Width + ScreenCoordinates.Scale(10) >= area.Left;
        int x = onLeft ? pet.Left - Width + ScreenCoordinates.Scale(10) : pet.Right - ScreenCoordinates.Scale(10);
        int y = pet.Top + ScreenCoordinates.Scale(38);
        Location = new Point(Math.Max(area.Left, Math.Min(x, area.Right - Width)), Math.Max(area.Top, Math.Min(y, area.Bottom - Height)));
        using (var shape = new GraphicsPath())
        {
            var body = new Rectangle(onLeft ? 0 : 12, 0, Width - 13, Height - 1);
            const int r = 22;
            shape.AddArc(body.Left, body.Top, r, r, 180, 90); shape.AddArc(body.Right-r, body.Top, r, r, 270, 90);
            shape.AddArc(body.Right-r, body.Bottom-r, r, r, 0, 90); shape.AddArc(body.Left, body.Bottom-r, r, r, 90, 90); shape.CloseFigure();
            shape.AddPolygon(onLeft ? new[] { new Point(Width-14, 48), new Point(Width-1, 59), new Point(Width-14, 68) } :
                new[] { new Point(13, 48), new Point(0, 59), new Point(13, 68) });
            var old = Region; Region = new Region(shape); if (old != null) old.Dispose();
        }
    }
    protected override void Dispose(bool disposing) { if (disposing) hint.Dispose(); base.Dispose(disposing); }
}
