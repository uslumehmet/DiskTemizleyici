namespace DiskTemizleyici.Core;

/// <summary>Bir artık grubundan gönderilecekler: grubun klasörleri ve tikli dosyaları.</summary>
public sealed record LeftoverSelection(IReadOnlyList<string> Roots, ISet<string> Marked);

/// <summary>
/// Artık klasörlerdeki tikli dosyaları parça parça gönderir. Göndermenin kendisi dışarıdan verilir (uygulamada
/// Geri Dönüşüm Kutusu, testlerde silme); burada yalnızca sıra ve güvenlik kuralları var.
/// </summary>
public static class LeftoverRecycler
{
    /// <param name="send">Parçayı gönderir; başarılıysa null, değilse nedenini döner.</param>
    /// <param name="progress">Şimdiye kadar işlenen dosya sayısı.</param>
    public static DeleteResult Send(
        IReadOnlyList<LeftoverSelection> selections,
        Func<RecycleBatch, string?> send,
        IProgress<int>? progress,
        CancellationToken ct)
    {
        int sent = 0;
        long bytes = 0;
        int done = 0;
        var skipped = new List<SkippedFile>();
        var touchedRoots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool cancelled = false;

        try
        {
            foreach (var selection in selections)
            {
                // Parçalar ters sırayla yığına konur; böylece plandaki sırayla gönderilir.
                var pending = new Stack<RecycleBatch>(RecycleBatches.Plan(selection.Roots, selection.Marked, ct).Reverse());
                while (pending.Count > 0)
                {
                    ct.ThrowIfCancellationRequested();
                    var batch = pending.Pop();

                    // Plandan sonra klasöre görülmemiş bir dosya eklendiyse klasör tek parça gitmez; parçalarına bölünür.
                    var current = RecycleBatches.Recheck(batch, selection.Marked, ct);
                    if (current.Count != 1 || current[0].Path != batch.Path || current[0].IsDirectory != batch.IsDirectory)
                    {
                        foreach (var part in current.Reverse())
                        {
                            pending.Push(part);
                        }

                        continue;
                    }

                    batch = current[0];
                    string? error;
                    if (!RecycleBatches.IsStillSafe(batch))
                    {
                        error = Lang.T(
                            "Güvenlik: dosya izin verilen klasörün dışında ya da bir bağlantının arkasında, dokunulmadı.",
                            "Safety: the file is outside the allowed folder or behind a link, so it was left alone.");
                    }
                    else
                    {
                        try
                        {
                            error = send(batch);
                        }
                        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
                        {
                            error = ex.Message;
                        }
                    }

                    if (error is null)
                    {
                        sent += batch.FileCount;
                        bytes += batch.Size;
                        touchedRoots.Add(batch.Root);
                    }
                    else
                    {
                        skipped.Add(new SkippedFile(batch.Path, error));
                    }

                    done += batch.FileCount;
                    progress?.Report(done);
                }
            }
        }
        catch (OperationCanceledException)
        {
            cancelled = true;
        }

        // Yalnızca bir şey gönderilen klasörlerde boş kalanlar silinir; Durdur'a hemen basılırsa diske dokunulmaz.
        SafeDeleter.RemoveEmptyFolders(touchedRoots, includeRoots: true);
        return new DeleteResult(sent, bytes, skipped, cancelled);
    }
}
