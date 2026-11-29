using OpenCvSharp;

namespace FaceRecognitionApp.Services;

/// <summary>
/// OpenCV'nin Haar cascade sınıflandırıcısı ile görüntüdeki yüzleri bulur.
/// </summary>
public sealed class FaceDetector : IDisposable
{
    public const string CascadeFileName = "haarcascade_frontalface_default.xml";

    private readonly CascadeClassifier _cascade;

    /// <exception cref="FaceAppException">Model dosyası yoksa veya okunamıyorsa.</exception>
    public FaceDetector(string cascadePath)
    {
        if (!File.Exists(cascadePath))
        {
            throw new FaceAppException(
                $"Yüz algılama modeli bulunamadı: Cascades/{Path.GetFileName(cascadePath)}. " +
                "Dosyayı uygulamanın Cascades klasörüne koyun.");
        }

        try
        {
            _cascade = new CascadeClassifier(cascadePath);
        }
        catch (OpenCVException ex)
        {
            throw new FaceAppException("Yüz algılama modeli okunamadı; dosya bozuk olabilir.", ex);
        }

        if (_cascade.Empty())
        {
            _cascade.Dispose();
            throw new FaceAppException("Yüz algılama modeli okunamadı; dosya bozuk olabilir.");
        }
    }

    /// <summary>Uygulamanın yanındaki Cascades klasöründeki model dosyası.</summary>
    public static string DefaultCascadePath => Path.Combine(AppContext.BaseDirectory, "Cascades", CascadeFileName);

    /// <summary>
    /// Gri görüntüdeki yüzleri soldan sağa sıralı döner.
    /// Büyük görüntüler hız için küçültülerek taranır; sonuçlar asıl boyuta çevrilir.
    /// </summary>
    public Rect[] Detect(Mat gray)
    {
        double scale = gray.Width > 800 ? 800.0 / gray.Width : 1.0;

        using var small = new Mat();
        if (scale < 1.0)
            Cv2.Resize(gray, small, new Size(), scale, scale, InterpolationFlags.Area);
        else
            gray.CopyTo(small);

        int minSize = Math.Max(40, Math.Min(small.Width, small.Height) / 10);
        Rect[] faces = _cascade.DetectMultiScale(small, scaleFactor: 1.1, minNeighbors: 6,
            HaarDetectionTypes.ScaleImage, new Size(minSize, minSize));

        return faces
            .Select(r => new Rect((int)(r.X / scale), (int)(r.Y / scale), (int)(r.Width / scale), (int)(r.Height / scale)))
            .Select(r => r.Intersect(new Rect(0, 0, gray.Width, gray.Height)))
            .Where(r => r.Width > 0 && r.Height > 0)
            .OrderBy(r => r.X)
            .ToArray();
    }

    public void Dispose() => _cascade.Dispose();
}
