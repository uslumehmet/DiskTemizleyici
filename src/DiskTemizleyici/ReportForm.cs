using DiskTemizleyici.Core;

namespace DiskTemizleyici;

/// <summary>Temizliğin sonucu: kaç dosya silindi, ne kadar yer açıldı, hangileri neden atlandı.</summary>
internal sealed class ReportForm : Form
{
    /// <param name="hibernationOff">Hazırda bekletme bu temizlikte kapatıldıysa.</param>
    /// <param name="hibernationError">Hazırda bekletme kapatılamadıysa nedeni.</param>
    public ReportForm(DeleteResult result, bool hibernationOff, string? hibernationError, string? title = null)
    {
        Text = title ?? Lang.T("Temizlik tamamlandı", "Cleanup finished");
        AutoScaleMode = AutoScaleMode.Font;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        ShowIcon = false;
        MinimizeBox = false;
        MaximizeBox = false;
        Padding = new Padding(12);
        ClientSize = new Size(640, result.Skipped.Count > 0 ? 420 : 170);
        MinimumSize = new Size(420, 200);

        var lines = new List<string>
        {
            Lang.T(
                $"{SizeText.Count(result.Deleted)} dosya silindi, {SizeText.Format(result.FreedBytes)} yer açıldı.",
                $"{SizeText.Count(result.Deleted)} files deleted, {SizeText.Format(result.FreedBytes)} freed."),
        };
        if (result.Cancelled)
        {
            lines.Add(Lang.T("İşlem yarıda durduruldu.", "The operation was stopped part way."));
        }

        if (hibernationOff)
        {
            lines.Add(Lang.T("Hazırda bekletme kapatıldı.", "Hibernation was turned off."));
        }

        if (hibernationError is not null)
        {
            lines.Add(Lang.T("Hazırda bekletme kapatılamadı: ", "Hibernation could not be turned off: ") + hibernationError);
        }

        if (result.Skipped.Count > 0)
        {
            lines.Add(Lang.T(
                $"{SizeText.Count(result.Skipped.Count)} dosya atlandı (aşağıda nedenleriyle). Çoğu, o an açık bir programın kullandığı dosyalardır.",
                $"{SizeText.Count(result.Skipped.Count)} files were skipped (reasons below). Most are files an open program was using."));
        }

        var summary = new Label
        {
            AutoSize = true,
            Dock = DockStyle.Top,
            Text = string.Join("\n", lines),
            Font = new Font(Font.FontFamily, 9.75f, FontStyle.Bold),
            Padding = new Padding(0, 0, 0, 10),
            MaximumSize = new Size(600, 0),
        };

        var ok = new Button { Text = Lang.T("Tamam", "OK"), AutoSize = true, MinimumSize = new Size(90, 30), DialogResult = DialogResult.OK, Anchor = AnchorStyles.Right };
        AcceptButton = ok;
        CancelButton = ok;
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(0, 8, 0, 0) };
        buttons.Controls.Add(ok);

        if (result.Skipped.Count > 0)
        {
            var list = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, ShowItemToolTips = true };
            list.Columns.Add(Lang.T("Dosya", "File"), 330);
            list.Columns.Add(Lang.T("Neden", "Reason"), 270);
            list.Items.AddRange(result.Skipped
                .Take(5000)
                .Select(s => new ListViewItem([s.Path, s.Reason]) { ToolTipText = s.Path + "\n" + s.Reason })
                .ToArray());
            Controls.Add(list);
        }

        Controls.Add(buttons);
        Controls.Add(summary);
    }
}
