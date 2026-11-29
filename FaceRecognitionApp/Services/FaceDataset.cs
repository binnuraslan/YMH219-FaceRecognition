using FaceRecognitionApp.Models;
using OpenCvSharp;

namespace FaceRecognitionApp.Services;

/// <summary>
/// Yerel örnek kümesi: her kişi için bir klasör, içinde PNG yüz örnekleri.
/// </summary>
public class FaceDataset
{
    public const int MaxNameLength = 30;
    public const int MinSamplesPerPerson = 5;

    private static readonly char[] InvalidNameChars = Path.GetInvalidFileNameChars()
        .Concat("<>:\"/\\|?*").Distinct().ToArray();

    public FaceDataset(string directory)
    {
        Directory = directory;
    }

    public string Directory { get; }

    /// <summary>Kural dışı bir ad için hata mesajı, uygunsa null döner.</summary>
    public static string? ValidateName(string name)
    {
        name = name.Trim();
        if (name.Length == 0)
            return "Kişi adı (etiket) boş olamaz.";
        if (name.Length > MaxNameLength)
            return $"Kişi adı en fazla {MaxNameLength} karakter olabilir.";
        if (name.IndexOfAny(InvalidNameChars) >= 0 || name.Trim('.').Length == 0)
            return "Kişi adında / \\ : * ? \" < > | karakterleri kullanılamaz.";
        return null;
    }

    public IReadOnlyList<PersonInfo> GetPeople()
    {
        if (!System.IO.Directory.Exists(Directory))
            return Array.Empty<PersonInfo>();

        return System.IO.Directory.GetDirectories(Directory)
            .Select(dir => new PersonInfo(Path.GetFileName(dir), System.IO.Directory.GetFiles(dir, "*.png").Length))
            .Where(person => person.SampleCount > 0)
            .OrderBy(person => person.Name, StringComparer.Create(System.Globalization.CultureInfo.GetCultureInfo("tr-TR"), true))
            .ToList();
    }

    /// <summary>Hazırlanmış (200x200 gri) yüzü kişinin klasörüne PNG olarak kaydeder.</summary>
    /// <exception cref="FaceAppException">Ad geçersizse veya dosya yazılamazsa.</exception>
    public int AddSample(string name, Mat preparedFace)
    {
        string? error = ValidateName(name);
        if (error is not null)
            throw new FaceAppException(error);

        string personDir = Path.Combine(Directory, name.Trim());
        try
        {
            System.IO.Directory.CreateDirectory(personDir);
            string file = Path.Combine(personDir, $"{DateTime.Now:yyyyMMdd-HHmmss-fff}.png");
            // ImEncode + File.WriteAllBytes: Türkçe karakterli klasör adlarında da sorunsuz yazar.
            Cv2.ImEncode(".png", preparedFace, out byte[] bytes);
            File.WriteAllBytes(file, bytes);
            return System.IO.Directory.GetFiles(personDir, "*.png").Length;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new FaceAppException($"Örnek kaydedilemedi: {ex.Message}", ex);
        }
    }

    public void DeletePerson(string name)
    {
        string personDir = Path.Combine(Directory, name);
        if (System.IO.Directory.Exists(personDir))
            System.IO.Directory.Delete(personDir, recursive: true);
    }

    /// <summary>Tüm örnekleri eğitim için yükler. Okunamayan dosyalar atlanır.</summary>
    /// <exception cref="FaceAppException">Bir kişinin yeterli örneği yoksa.</exception>
    public TrainingData LoadTrainingData()
    {
        var data = new TrainingData();
        try
        {
            foreach (PersonInfo person in GetPeople())
            {
                if (person.SampleCount < MinSamplesPerPerson)
                {
                    throw new FaceAppException(
                        $"\"{person.Name}\" için en az {MinSamplesPerPerson} örnek gerekir (şu an {person.SampleCount}).");
                }

                int labelId = data.Names.Count;
                data.Names.Add(person.Name);

                foreach (string file in System.IO.Directory.GetFiles(Path.Combine(Directory, person.Name), "*.png"))
                {
                    Mat image = Cv2.ImDecode(File.ReadAllBytes(file), ImreadModes.Grayscale);
                    if (image.Empty())
                    {
                        image.Dispose();
                        data.SkippedFiles++;
                        continue;
                    }

                    if (image.Size() != FaceIdentifier.FaceSize)
                        Cv2.Resize(image, image, FaceIdentifier.FaceSize);

                    data.Images.Add(image);
                    data.LabelIds.Add(labelId);
                }
            }

            return data;
        }
        catch
        {
            data.Dispose();
            throw;
        }
    }
}
