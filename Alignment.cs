using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

internal sealed class Alignment : Form
{
    sealed class Pair
    {
        public int A, B;
        public bool Side;
        public string Label, FileName;
        public override string ToString() { return Label; }
    }

    static string Key(Rectangle r)
    {
        return String.Join("_", r.X, r.Y, r.Width, r.Height);
    }

    static IEnumerable<Pair> Pairs(Rectangle[] s)
    {
        for (int i = 0; i < s.Length; i++)
        for (int j = 0; j < s.Length; j++)
        {
            Rectangle a = s[i], b = s[j];
            bool side = a.Right == b.Left && a.Top < b.Bottom && b.Top < a.Bottom;
            if (!side && !(a.Bottom == b.Top && a.Left < b.Right && b.Left < a.Right)) continue;
            int forward = 0, back = 0;
            foreach (Rectangle r in s)
            {
                if (side ? r.Left == a.Right && r.Top < a.Bottom && a.Top < r.Bottom
                         : r.Top == a.Bottom && r.Left < a.Right && a.Left < r.Right) forward++;
                if (side ? r.Right == b.Left && r.Top < b.Bottom && b.Top < r.Bottom
                         : r.Bottom == b.Top && r.Left < b.Right && b.Left < r.Right) back++;
            }
            if (forward != 1 || back != 1) continue;
            yield return new Pair {
                A = i, B = j, Side = side,
                Label = String.Format("{0}  {1} x {2}     /     {3}  {4} x {5}",
                    side ? "Left" : "Top", a.Width, a.Height, side ? "Right" : "Bottom", b.Width, b.Height),
                FileName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "SeamMouse", Key(a) + "--" + Key(b) + ".txt")
            };
        }
    }

    internal static int[,] LoadOffsets(Rectangle[] screens)
    {
        var values = new int[screens.Length,screens.Length];
        foreach (Pair p in Pairs(screens))
        {
            int value;
            try {
                if (File.Exists(p.FileName) && Int32.TryParse(File.ReadAllText(p.FileName), out value)
                    && value >= -50 && value <= 50)
                    values[p.B,p.A] = -(values[p.A,p.B] = value);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        return values;
    }

    readonly ComboBox pairs = new ComboBox();
    readonly NumericUpDown shift = new NumericUpDown();
    readonly Label caption = new Label();
    readonly Rectangle[] screens;
    readonly int[,] offsets;
    Pair pair;
    Rectangle first, second;
    int drag, anchor, initial;

    public Alignment(Rectangle[] layout, int[,] values)
    {
        screens = layout;
        offsets = values;
        Text = "SeamMouse  |  Physical alignment";
        Font = new Font("Segoe UI", 10);
        AutoScaleDimensions = new SizeF(96,96);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(620,486);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        DoubleBuffered = true;
        BackColor = Color.White;
        pairs.DropDownStyle = ComboBoxStyle.DropDownList;
        pairs.SetBounds(20,16,580,28);
        Controls.Add(pairs);
        foreach (Pair p in Pairs(layout)) pairs.Items.Add(p);
        caption.SetBounds(20,362,360,28);
        caption.TextAlign = ContentAlignment.MiddleLeft;
        Controls.Add(caption);
        if (pairs.Items.Count == 0) {
            caption.Width = 580;
            caption.Text = "No pair with a shared, unsplit edge was found.";
            return;
        }
        shift.Minimum = -50;
        shift.Maximum = 50;
        shift.SetBounds(390,364,70,28);
        Controls.Add(shift);
        shift.ValueChanged += delegate { Invalidate(); };
        pairs.SelectedIndexChanged += delegate {
            pair = (Pair)pairs.SelectedItem;
            shift.Value = offsets[pair.A,pair.B];
            caption.Text = pair.Side ? "Right screen offset (% height, positive down)"
                                     : "Bottom screen offset (% width, positive right)";
            Invalidate();
        };
        pairs.SelectedIndex = 0;
        Controls.Add(new Label { Left=20, Top=402, Width=590, Height=25,
            Text="Drag either screen. Use 0% for aligned edges. Windows settings stay unchanged." });
        Button reset = new Button { Text="Align edges", Left=478, Top=360, Width=122, Height=34 };
        reset.Click += delegate { shift.Value = 0; };
        Button save = new Button { Text="Save", Left=490, Top=436, Width=110, Height=34 };
        save.Click += SavePair;
        Button cancel = new Button { Text="Cancel", Left=370, Top=436, Width=110, Height=34 };
        cancel.Click += delegate { Close(); };
        Controls.AddRange(new Control[]{reset, save, cancel});
        AcceptButton = save;
        CancelButton = cancel;
    }

    void SavePair(object sender, EventArgs e)
    {
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(pair.FileName));
            File.WriteAllText(pair.FileName, ((int)shift.Value).ToString());
        }
        catch (Exception ex) {
            MessageBox.Show(this, ex.Message, "Could not save alignment");
            return;
        }
        offsets[pair.A,pair.B] = (int)shift.Value;
        offsets[pair.B,pair.A] = -(int)shift.Value;
        Close();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (pair == null) return;
        int cx = ClientSize.Width/2, cy = (pairs.Bottom + caption.Top)/2;
        int w = (pair.Side ? 264 : 224)*cx/310, h = w*9/16;
        int d = (int)Math.Round((double)shift.Value*(pair.Side ? h : w)/200);
        first = pair.Side ? new Rectangle(cx-w-2,cy-h/2-d,w,h) : new Rectangle(cx-w/2-d,cy-h-2,w,h);
        second = pair.Side ? new Rectangle(cx+2,cy-h/2+d,w,h) : new Rectangle(cx-w/2+d,cy+2,w,h);
        DrawScreen(e.Graphics, first, screens[pair.A], pair.Side ? "Left" : "Top", Color.FromArgb(39,58,82));
        DrawScreen(e.Graphics, second, screens[pair.B], pair.Side ? "Right" : "Bottom", Color.FromArgb(0,103,169));
    }

    void DrawScreen(Graphics g, Rectangle box, Rectangle r, string name, Color color)
    {
        using (var brush = new SolidBrush(color)) g.FillRectangle(brush, box);
        TextRenderer.DrawText(g, name + "\r\n" + r.Width + " x " + r.Height, Font, box,
            Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (pair == null || e.Button != MouseButtons.Left) return;
        drag = first.Contains(e.Location) ? -1 : second.Contains(e.Location) ? 1 : 0;
        anchor = pair.Side ? e.Y : e.X;
        initial = (int)shift.Value;
        Capture = drag != 0;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (pair == null) return;
        Cursor = first.Contains(e.Location) || second.Contains(e.Location)
            ? (pair.Side ? Cursors.SizeNS : Cursors.SizeWE) : Cursors.Default;
        if (!Capture || drag == 0 || e.Button != MouseButtons.Left) return;
        int delta = (pair.Side ? e.Y : e.X) - anchor;
        int value = initial + (int)Math.Round(drag*200.0*delta/(pair.Side ? first.Height : first.Width));
        shift.Value = Math.Max(-50,Math.Min(50,value));
    }
}
