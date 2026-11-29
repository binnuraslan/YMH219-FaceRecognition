using FaceRecognitionApp.Models;
using OpenCvSharp;
using OpenCvSharp.Face;

namespace FaceRecognitionApp.Services;

/// <summary>
/// LBPH (Local Binary Patterns Histograms) yöntemiyle yüzleri tanır.
/// Model, kişilerin örnek yüzleriyle eğitilir; tahminde en yakın kişi ve uzaklık döner.
/// </summary>
public sealed class FaceIdentifier : IDisposable
{
    /// <summary>Eğitimde ve tahminde kullanılan yüz boyutu.</summary>
    public static readonly Size FaceSize = new(200, 200);

    public const int MinPeople = 2;

    private LBPHFaceRecognizer? _model;
    private List<string> _names = new();

    public bool IsTrained => _model is not null;

    public IReadOnlyList<string> Names => _names;

    /// <summary>Uzaklık bu değerden büyükse yüz "Bilinmiyor" sayılır.</summary>
    public double Threshold { get; set; } = 70;

    /// <summary>
    /// Gri görüntüden yüz bölgesini keser, sabit boyuta getirir ve ışık farkını azaltmak için
    /// histogramını eşitler. Eğitim ve tahmin aynı hazırlıktan geçer.
    /// </summary>
    public static Mat PrepareFace(Mat gray, Rect bounds)
    {
        Rect safe = bounds.Intersect(new Rect(0, 0, gray.Width, gray.Height));
        using var roi = new Mat(gray, safe);
        var face = new Mat();
        Cv2.Resize(roi, face, FaceSize, interpolation: InterpolationFlags.Area);
        Cv2.EqualizeHist(face, face);
        return face;
    }

    /// <exception cref="FaceAppException">En az iki kişinin örneği yoksa.</exception>
    public void Train(TrainingData data)
    {
        if (data.Names.Count < MinPeople)
        {
            throw new FaceAppException(
                $"Eğitim için en az {MinPeople} kişiye ait örnek gerekir. Şu an {data.Names.Count} kişi var.");
        }

        LBPHFaceRecognizer model = LBPHFaceRecognizer.Create(radius: 1, neighbors: 8, gridX: 8, gridY: 8);
        model.Train(data.Images, data.LabelIds);

        _model?.Dispose();
        _model = model;
        _names = data.Names.ToList();
    }

    public Identification Identify(Mat preparedFace)
    {
        if (_model is null)
            throw new InvalidOperationException("Model eğitilmedi.");

        _model.Predict(preparedFace, out int labelId, out double distance);
        string name = labelId >= 0 && labelId < _names.Count ? _names[labelId] : "?";
        return new Identification(name, distance, distance <= Threshold);
    }

    /// <exception cref="FaceAppException">Model dosyası yazılamazsa.</exception>
    public void Save(string modelPath, string labelsPath)
    {
        if (_model is null)
            throw new InvalidOperationException("Kaydedilecek model yok.");

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(modelPath)!);
            _model.Write(modelPath);
            File.WriteAllLines(labelsPath, _names);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OpenCVException)
        {
            throw new FaceAppException($"Model dosyası kaydedilemedi: {ex.Message}", ex);
        }
    }

    /// <summary>Daha önce kaydedilen modeli yükler.</summary>
    /// <exception cref="FaceAppException">Dosyalar yoksa veya bozuksa.</exception>
    public void Load(string modelPath, string labelsPath)
    {
        if (!File.Exists(modelPath) || !File.Exists(labelsPath))
            throw new FaceAppException("Tanıma modeli bulunamadı. Örnek ekleyip \"Modeli Eğit\"e basın.");

        try
        {
            List<string> names = File.ReadAllLines(labelsPath).Where(n => n.Length > 0).ToList();
            LBPHFaceRecognizer model = LBPHFaceRecognizer.Create();
            model.Read(modelPath);
            if (names.Count == 0)
                throw new FaceAppException("Etiket dosyası boş.");

            _model?.Dispose();
            _model = model;
            _names = names;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OpenCVException)
        {
            throw new FaceAppException($"Tanıma modeli okunamadı: {ex.Message}. Modeli yeniden eğitin.", ex);
        }
    }

    /// <summary>Eğitilmiş modeli bellekten ve diskten kaldırır (örneklerin hepsi silindiğinde).</summary>
    public void Reset(string modelPath, string labelsPath)
    {
        _model?.Dispose();
        _model = null;
        _names = new List<string>();
        File.Delete(modelPath);
        File.Delete(labelsPath);
    }

    public void Dispose() => _model?.Dispose();
}

/// <summary>Eğitim için yüz görüntüleri ve her görüntünün kişi numarası.</summary>
public sealed class TrainingData : IDisposable
{
    public List<Mat> Images { get; } = new();
    public List<int> LabelIds { get; } = new();
    public List<string> Names { get; } = new();

    public int SkippedFiles { get; set; }

    public void Dispose()
    {
        foreach (Mat image in Images)
            image.Dispose();
    }
}
