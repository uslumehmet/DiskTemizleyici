namespace DiskTemizleyici.Core;

/// <summary>Kategorinin hangi sekmede durduğu.</summary>
public enum CleanupSection
{
    /// <summary>Gereksiz Dosyalar: silinmesi güvenli, geçici dosyalar.</summary>
    Junk,

    /// <summary>Öneriler: yer açar ama bir bedeli vardır.</summary>
    Suggestion,

    /// <summary>Artık Klasörler: kaldırılmış programlardan kalanlar.</summary>
    Leftover,
}

public enum CategoryKind
{
    /// <summary>Klasörlerdeki dosyalar silinir.</summary>
    Files,

    /// <summary>Geri Dönüşüm Kutusu'ndaki girdiler ($R ve $I çiftleri) silinir.</summary>
    RecycleBin,

    /// <summary>Dosya silinmez; hazırda bekletme powercfg ile kapatılır.</summary>
    Hibernation,

    /// <summary>Kaldırılmış bir programdan kalan klasörlerdeki dosyalar Geri Dönüşüm Kutusu'na gönderilir.</summary>
    Leftover,
}

/// <summary>Bir kategorinin taradığı klasör (ya da tek dosya).</summary>
/// <param name="Path">Klasörün ya da dosyanın tam yolu.</param>
/// <param name="IsFile">True ise kök tek bir dosyadır (ör. C:\Windows\MEMORY.DMP).</param>
/// <param name="Pattern">Klasörde aranan dosya adı deseni (ör. <c>*.pf</c>).</param>
/// <param name="Recursive">Alt klasörlere de inilsin mi.</param>
public sealed record CategoryRoot(string Path, bool IsFile = false, string Pattern = "*", bool Recursive = true);

/// <param name="Id">Değişmeyen kısa ad (ör. <c>npm</c>).</param>
/// <param name="Name">Arayüzde görünen ad.</param>
/// <param name="WhatItDeletes">"Ne siler" açıklaması.</param>
/// <param name="WhatHappens">"Silersem ne olur" açıklaması.</param>
/// <param name="SavingsTemplate">"{0}" yerine boyutun yazıldığı cümle: "npm önbelleğini silerseniz {0} yer açılır."</param>
/// <param name="IncludedByDefault">Uygulama açıldığında kategorinin kutusu işaretli mi.</param>
/// <param name="UncheckRecentFiles">Son 24 saatte değişmiş dosyalar baştan işaretsiz mi.</param>
public sealed record CleanupCategory(
    string Id,
    CleanupSection Section,
    CategoryKind Kind,
    string Name,
    string WhatItDeletes,
    string WhatHappens,
    string SavingsTemplate,
    IReadOnlyList<CategoryRoot> Roots,
    bool IncludedByDefault,
    bool UncheckRecentFiles)
{
    public string Savings(long bytes) => string.Format(SavingsTemplate, SizeText.Format(bytes));
}
