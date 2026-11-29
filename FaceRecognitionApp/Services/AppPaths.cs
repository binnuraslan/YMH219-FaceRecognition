namespace FaceRecognitionApp.Services;

/// <summary>
/// Uygulamanın verilerini sakladığı klasörler. Yüz örnekleri proje klasöründe değil,
/// kullanıcının uygulama verisi klasöründe tutulur; böylece yanlışlıkla depoya yüklenmez.
/// </summary>
public class AppPaths
{
    public AppPaths(string root)
    {
        Root = root;
    }

    /// <summary>
    /// Windows: %APPDATA%\YMH219-FaceRecognition,
    /// macOS: ~/Library/Application Support/YMH219-FaceRecognition
    /// </summary>
    public static AppPaths Default => new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "YMH219-FaceRecognition"));

    public string Root { get; }

    /// <summary>Her kişi için bir alt klasör; içinde 200x200 gri yüz örnekleri.</summary>
    public string SamplesDirectory => Path.Combine(Root, "ornekler");

    public string ModelFile => Path.Combine(Root, "model", "lbph-model.yml");

    public string LabelsFile => Path.Combine(Root, "model", "etiketler.txt");

    public string SavedFacesDirectory => Path.Combine(Root, "kaydedilen-yuzler");
}
