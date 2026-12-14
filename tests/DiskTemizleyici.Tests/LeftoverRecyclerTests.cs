using DiskTemizleyici.Core;

namespace DiskTemizleyici.Tests;

public class LeftoverRecyclerTests
{
    private static HashSet<string> Marked(params string[] paths) => new(paths, StringComparer.OrdinalIgnoreCase);

    /// <summary>Geri Dönüşüm Kutusu yerine: parçayı siler ve yolunu kaydeder.</summary>
    private static Func<RecycleBatch, string?> Deleting(List<RecycleBatch> sent, Action<RecycleBatch>? before = null) => batch =>
    {
        before?.Invoke(batch);
        if (batch.IsDirectory)
        {
            Directory.Delete(batch.Path, recursive: true);
        }
        else
        {
            File.Delete(batch.Path);
        }

        sent.Add(batch);
        return null;
    };

    [Fact]
    public void Sends_whole_folder_and_removes_empty_root()
    {
        using var dir = new TempDir();
        string g = dir.Dir("g");
        var files = new[] { dir.File(@"g\a.bin", 10), dir.File(@"g\sub\b.bin", 20) };
        var sent = new List<RecycleBatch>();

        var result = LeftoverRecycler.Send([new LeftoverSelection([g], Marked(files))], Deleting(sent), null, default);

        Assert.Equal([g], sent.Select(b => b.Path));
        Assert.Equal(2, result.Deleted);
        Assert.Equal(30, result.FreedBytes);
        Assert.False(result.Cancelled);
        Assert.False(Directory.Exists(g));
    }

    [Fact]
    public void Stop_before_sending_touches_nothing()
    {
        using var dir = new TempDir();
        string g = dir.Dir("g");
        string a = dir.File(@"g\a.bin", 10);
        string empty = dir.Dir(@"g\empty");
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var sent = new List<RecycleBatch>();

        var result = LeftoverRecycler.Send([new LeftoverSelection([g], Marked(a))], Deleting(sent), null, cts.Token);

        Assert.True(result.Cancelled);
        Assert.Empty(sent);
        Assert.True(File.Exists(a));
        Assert.True(Directory.Exists(empty));
    }

    [Fact]
    public void File_created_while_sending_keeps_its_folder()
    {
        using var dir = new TempDir();
        string g1 = dir.Dir("g1");
        string g2 = dir.Dir("g2");
        string a = dir.File(@"g1\a.bin", 10);
        string b = dir.File(@"g2\b.bin", 10);
        var sent = new List<RecycleBatch>();
        bool first = true;
        string? created = null;

        // İlk parça gönderilirken öbür klasörde kullanıcının görmediği yeni bir dosya oluşur.
        var send = Deleting(sent, batch =>
        {
            if (first)
            {
                first = false;
                string other = batch.Path.StartsWith(g1, StringComparison.OrdinalIgnoreCase) ? g2 : g1;
                created = Path.Combine(other, "new.bin");
                File.WriteAllBytes(created, new byte[5]);
            }
        });

        LeftoverRecycler.Send([new LeftoverSelection([g1, g2], Marked(a, b))], send, null, default);

        Assert.True(File.Exists(created));
        Assert.DoesNotContain(sent, s => s.IsDirectory && PathGuard.IsInside(created!, s.Path));
        Assert.False(File.Exists(a));
        Assert.False(File.Exists(b));
    }

    [Fact]
    public void Send_errors_are_reported_not_thrown()
    {
        using var dir = new TempDir();
        string g1 = dir.Dir("g1");
        string g2 = dir.Dir("g2");
        string a = dir.File(@"g1\a.bin", 10);
        string b = dir.File(@"g2\b.bin", 10);

        var result = LeftoverRecycler.Send(
            [new LeftoverSelection([g1], Marked(a)), new LeftoverSelection([g2], Marked(b))],
            batch => batch.Path.StartsWith(g1, StringComparison.OrdinalIgnoreCase) ? throw new IOException("kilitli") : "Vazgeçildi.",
            null,
            default);

        Assert.Equal(0, result.Deleted);
        Assert.Equal(2, result.Skipped.Count);
        Assert.Contains(result.Skipped, s => s.Reason.Contains("kilitli"));
        Assert.Contains(result.Skipped, s => s.Reason == "Vazgeçildi.");
        Assert.True(File.Exists(a));
    }

    [Fact]
    public void Plan_survives_a_root_that_is_gone() =>
        Assert.Empty(RecycleBatches.Plan([@"Z:\yok\klasör"], Marked()));
}
