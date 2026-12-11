namespace DiskTemizleyici;

/// <summary>
/// Sürücünün doluluğunu gösteren hareketsiz çubuk. Windows'un ilerleme çubuğu sürekli parıldadığı için
/// bir şey taranıyormuş gibi görünüyordu; bu yüzden düz bir çubuk çiziliyor.
/// </summary>
internal sealed class DriveBar : Control
{
    private static readonly Color Track = Color.FromArgb(225, 228, 232);
    private static readonly Color Normal = Color.FromArgb(0, 120, 212);
    private static readonly Color Full = Color.FromArgb(196, 43, 28);

    private double _fraction;

    public DriveBar()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        SetStyle(ControlStyles.Selectable, false);
    }

    /// <summary>Dolu kısmın oranı (0–1). %90'ı geçince çubuk kırmızıya döner.</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public double Fraction
    {
        get => _fraction;
        set
        {
            _fraction = Math.Clamp(value, 0, 1);
            Invalidate();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? SystemColors.Control);
        var bounds = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var track = new SolidBrush(Track))
        {
            g.FillRectangle(track, bounds);
        }

        int filled = (int)Math.Round(bounds.Width * _fraction);
        if (filled > 0)
        {
            using var fill = new SolidBrush(_fraction >= 0.9 ? Full : Normal);
            g.FillRectangle(fill, new Rectangle(bounds.Left, bounds.Top, filled, bounds.Height + 1));
        }
    }
}
