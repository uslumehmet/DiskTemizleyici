using System.Diagnostics;

namespace DiskTemizleyici.Tests;

/// <summary>Test için geçici bir klasör; test bitince içindekilerle birlikte silinir.</summary>
internal sealed class TempDir : IDisposable
{
    public TempDir()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "DiskTemizleyiciTest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }

    /// <summary>Verilen boyutta bir dosya oluşturur ve tam yolunu döner.</summary>
    public string File(string relative, int bytes, DateTime? lastWriteUtc = null)
    {
        string full = System.IO.Path.Combine(Path, relative);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(full)!);
        System.IO.File.WriteAllBytes(full, new byte[bytes]);
        if (lastWriteUtc is { } time)
        {
            System.IO.File.SetLastWriteTimeUtc(full, time);
        }

        return full;
    }

    public string Dir(string relative)
    {
        string full = System.IO.Path.Combine(Path, relative);
        Directory.CreateDirectory(full);
        return full;
    }

    /// <summary>Klasör bağlantısı (junction) oluşturur; yönetici izni gerekmez.</summary>
    public static void Junction(string link, string target)
    {
        var info = new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{target}\"")
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        using var process = Process.Start(info)!;
        process.WaitForExit();
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException("mklink başarısız: " + process.StandardError.ReadToEnd());
        }
    }

    /// <summary>Klasörün içeriğinin bu kullanıcı tarafından listelenmesini engeller ya da engeli kaldırır (icacls).</summary>
    public static void DenyList(string folder, bool deny)
    {
        string user = Environment.UserDomainName + "\\" + Environment.UserName;
        string arguments = deny ? $"\"{folder}\" /deny \"{user}\":(RD)" : $"\"{folder}\" /remove:d \"{user}\"";
        var info = new ProcessStartInfo("icacls.exe", arguments)
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        using var process = Process.Start(info)!;
        process.WaitForExit();
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException("icacls başarısız: " + process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd());
        }
    }

    public void Dispose()
    {
        try
        {
            RemoveJunctions(Path);
            foreach (var file in Directory.EnumerateFiles(Path, "*", SearchOption.AllDirectories))
            {
                System.IO.File.SetAttributes(file, FileAttributes.Normal);
            }

            Directory.Delete(Path, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    /// <summary>Silerken bağlantıların hedefine inilmesin diye önce bağlantıları kaldırır.</summary>
    private static void RemoveJunctions(string folder)
    {
        foreach (var dir in new DirectoryInfo(folder).EnumerateDirectories())
        {
            if (dir.Attributes.HasFlag(FileAttributes.ReparsePoint))
            {
                dir.Delete();
            }
            else
            {
                RemoveJunctions(dir.FullName);
            }
        }
    }
}
