using D_Common.Helpers;

namespace Infrastructure.Helpers;

public class GetKorlistaFromKommun
{
    private const string FileName = "RestavfallMatavfallKarl_Ready.csv";    // ÄNDRA HÄR
    private static readonly string RelativePath = $"A_Infrastructure/Files/KorlistaFromKommun/{FileName}";

    /// <summary>
    /// Hämtar hela sökvägen till vägnätsfilen.
    /// </summary>
    public static string GetFullPath()
    {
        return FilePathHelper.GetPathFromProjectRoot(RelativePath);
    }

    /// <summary>
    /// Kollar om filen finns på rätt plats.
    /// </summary>
    public static bool Exists()
    {
        return File.Exists(GetFullPath());
    }

    /// <summary>
    /// Hämtar filen som en byte-array (om du behöver läsa den direkt i minnet).
    /// </summary>
    public static byte[] ReadFile()
    {
        if (!Exists())
            throw new FileNotFoundException($"Filen {FileName} saknas på {GetFullPath()}");

        return File.ReadAllBytes(GetFullPath());
    }

    /// <summary>
    /// Kopierar filen till en annan plats.
    /// </summary>
    public static void CopyTo(string destinationPath, bool overwrite = false)
    {
        if (!Exists())
            throw new FileNotFoundException($"Filen {FileName} saknas på {GetFullPath()}");

        File.Copy(GetFullPath(), destinationPath, overwrite);
    }
}