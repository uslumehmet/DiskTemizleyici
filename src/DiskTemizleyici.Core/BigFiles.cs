namespace DiskTemizleyici.Core;

/// <summary>Büyük bir dosyanın silinmesine izin verilip verilmediği.</summary>
public enum BigFileProtection
{
    /// <summary>Kullanıcının kendi dosyası; silinebilir.</summary>
    None,

    /// <summary>Bir programa ya da projeye ait; silinebilir ama uyarıyla gösterilir.</summary>
    Program,

    /// <summary>Windows'un ya da kurulu bir programın dosyası; buradan silinemez.</summary>
    Windows,
}

public sealed record BigFile(string Path, long Size, DateTime LastWriteTime, BigFileProtection Protection, string? Note)
{
    public string Name => System.IO.Path.GetFileName(Path);

    public string Folder => System.IO.Path.GetDirectoryName(Path) ?? "";
}

/// <summary>Büyük Dosyalar listesinde hangi dosyanın korunacağına karar verir.</summary>
public static class BigFileRules
{
    /// <summary>Sürücü kökündeki Windows klasörleri; içlerindeki dosyalar buradan silinemez.</summary>
    private static readonly string[] SystemFolders =
    [
        "Windows", "Program Files", "Program Files (x86)", "ProgramData", "$Recycle.Bin",
        "System Volume Information", "Recovery", "$WinREAgent", "$Windows.~BT", "$Windows.~WS",
    ];

    /// <summary>Program ve proje klasörleri: içlerindeki dosyalar o programın parçasıdır.</summary>
    private static readonly string[] ProgramFolders =
    [
        "node_modules", ".git", ".svn", ".hg", "bin", "obj", ".vs", ".vscode", ".idea",
        "__pycache__", ".venv", "venv", "site-packages", ".gradle", ".nuget", ".next", "AppData",
    ];

    /// <summary>Sanal makine diskleri ve durum dosyaları.</summary>
    private static readonly string[] VirtualMachineExtensions =
    [
        ".vmdk", ".vhd", ".vhdx", ".avhd", ".avhdx", ".vdi", ".qcow2", ".hdd", ".vmem", ".vmsn", ".vmss", ".nvram",
    ];

    public static (BigFileProtection Protection, string? Note) Classify(string path)
    {
        string root = Path.GetPathRoot(path) ?? "";
        string relative = path[root.Length..];
        string[] parts = relative.Split(['\\', '/'], StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
        {
            return (BigFileProtection.None, null);
        }

        if (parts.Length == 1)
        {
            switch (parts[0].ToLowerInvariant())
            {
                case "pagefile.sys":
                case "swapfile.sys":
                    return (BigFileProtection.Windows, Lang.T(
                        "Sanal bellek dosyası; Windows yönetir, buradan silinemez.",
                        "Virtual memory file; Windows manages it and it cannot be deleted here."));
                case "hiberfil.sys":
                    return (BigFileProtection.Windows, Lang.T(
                        "Hazırda bekletme dosyası; buradan silinemez. Öneriler sekmesinden hazırda bekletmeyi kapatarak kaldırabilirsiniz.",
                        "Hibernation file; it cannot be deleted here. You can remove it by turning off hibernation on the Suggestions tab."));
                case "dumpstack.log":
                case "dumpstack.log.tmp":
                    return (BigFileProtection.Windows, Lang.T(
                        "Windows'un kendi kayıt dosyası; buradan silinemez.",
                        "A log file Windows itself uses; it cannot be deleted here."));
            }
        }

        if (parts.Length > 1 && SystemFolders.Contains(parts[0], StringComparer.OrdinalIgnoreCase))
        {
            return (BigFileProtection.Windows, Lang.T(
                "Windows'un ya da kurulu bir programın dosyası; buradan silinemez.",
                "A file of Windows or an installed program; it cannot be deleted here."));
        }

        bool inProgramFolder = parts[..^1].Any(p =>
            ProgramFolders.Contains(p, StringComparer.OrdinalIgnoreCase) || p.EndsWith(".vmwarevm", StringComparison.OrdinalIgnoreCase));
        if (inProgramFolder || VirtualMachineExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase))
        {
            return (BigFileProtection.Program, Lang.T(
                "Bir programa ya da projeye ait; silerseniz o program bozulabilir.",
                "Belongs to a program or project; deleting it may break that program."));
        }

        return (BigFileProtection.None, null);
    }
}

/// <summary>Bir klasörün (ya da sürücünün) altındaki en büyük dosyaları bulur.</summary>
public static class BigFileScanner
{
    /// <param name="scannedFiles">Şu ana kadar bakılan dosya sayısı; arada bir bildirilir.</param>
    /// <returns>Büyükten küçüğe en fazla <paramref name="count"/> dosya.</returns>
    public static IReadOnlyList<BigFile> FindLargest(string root, int count, IProgress<long>? scannedFiles = null, CancellationToken ct = default)
    {
        count = Math.Max(1, count);

        // En küçüğü başta tutan öncelik kuyruğu: yeni dosya en küçükten büyükse onun yerini alır.
        var top = new PriorityQueue<FileInfo, long>(count + 1);
        long seen = 0;
        foreach (var file in FileWalker.Enumerate(root, "*", recursive: true, ct))
        {
            long size;
            try
            {
                size = file.Length;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            if (top.Count < count)
            {
                top.Enqueue(file, size);
            }
            else if (top.TryPeek(out _, out long smallest) && size > smallest)
            {
                top.EnqueueDequeue(file, size);
            }

            if (++seen % 2000 == 0)
            {
                scannedFiles?.Report(seen);
            }
        }

        scannedFiles?.Report(seen);
        var result = new List<BigFile>(top.Count);
        while (top.TryDequeue(out var file, out long size))
        {
            var (protection, note) = BigFileRules.Classify(file.FullName);
            result.Add(new BigFile(file.FullName, size, file.LastWriteTime, protection, note));
        }

        result.Reverse();
        return result;
    }
}
