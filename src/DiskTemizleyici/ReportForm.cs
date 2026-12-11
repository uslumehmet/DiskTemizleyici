using DiskTemizleyici.Core;

namespace DiskTemizleyici;

/// <summary>Temizliğin sonucu: kaç dosya silindi, ne kadar yer açıldı, hangileri neden atlandı.</summary>
internal sealed class ReportForm : Form
{
    /// <param name="hibernationOff">Hazırda bekletme bu temizlikte kapatıldıysa.</param>
    /// <param name="hibernationError">Hazırda bekletme kapatılamadıysa nedeni.</param>
    /// <param name="recycled">Dosyalar silinmeyip Geri Dönüşüm Kutusu'na gönderildiyse (Büyük Dosyalar sekmesi).</param>
    public ReportForm(DeleteResult result, bool hibernationOff, string? hibernationError, bool recycled = false)
    {
        Text = recycled
            ? Lang.T("Geri Dönüşüm Kutusu'na gönderildi", "Sent to the Recycle Bin")
            : Lang.T("Temizlik tamamlandı", "Cleanup finished");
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
            // Geri Dönüşüm Kutusu'ndaki dosyalar yer kaplamaya devam eder; "yer açıldı" demek yanlış olurdu.
            recycled
                ? Lang.T(
                    $"{SizeText.Count(result.Deleted)} dosya ({SizeText.Format(result.FreedBytes)}) Geri Dönüşüm Kutusu'na gönderildi. Bu yer, Geri Dönüşüm Kutusu boşaltılınca açılır; bunu Gereksiz Dosyalar sekmesinden yapabilirsiniz.",
                    $"{SizeText.Count(result.Deleted)} files ({SizeText.Format(result.FreedBytes)}) were sent to the Recycle Bin. The space is freed when the Recycle Bin is emptied, which you can do on the Junk Files tab.")
                : Lang.T(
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
                $"{SizeText.Count(result.Skipped.Count)} dosya atlandı (aşağıda nedenleriyle).",
                $"{SizeText.Count(result.Skipped.Count)} files were skipped (reasons below)."));
            if (!recycled)
            {
                lines.Add(Lang.T("Çoğu, o an açık bir programın kullandığı dosyalardır.", "Most are files an open program was using."));
            }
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
