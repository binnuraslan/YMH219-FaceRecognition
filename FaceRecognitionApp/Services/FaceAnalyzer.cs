using FaceRecognitionApp.Models;
using OpenCvSharp;

namespace FaceRecognitionApp.Services;

/// <summary>
/// Algılama ve tanımayı birleştirir: bir karedeki yüzleri bulur, model varsa her yüzü etiketler.
/// Kamera iş parçacığı ve arayüz aynı anda çağırabildiği için işlemler kilitle sırayla yapılır.
/// </summary>
public sealed class FaceAnalyzer
{
    public const string UnknownLabel = "Bilinmiyor";
    public const string UnrecognizedLabel = "Yüz";

    private readonly object _lock = new();
    private readonly FaceDetector? _detector;
    private readonly FaceIdentifier _identifier;

    public FaceAnalyzer(FaceDetector? detector, FaceIdentifier identifier)
    {
        _detector = detector;
        _identifier = identifier;
    }

    /// <summary>Algılama modeli yüklenemediyse false; görüntü yine gösterilir.</summary>
    public bool CanDetect => _detector is not null;

    public IReadOnlyList<FaceResult> Analyze(Mat bgr)
    {
        if (_detector is null)
            return Array.Empty<FaceResult>();

        lock (_lock)
        {
            using Mat gray = ToGray(bgr);
            var results = new List<FaceResult>();

            foreach (Rect bounds in _detector.Detect(gray))
            {
                if (!_identifier.IsTrained)
                {
                    results.Add(new FaceResult(bounds, UnrecognizedLabel, null, false));
                    continue;
                }

                using Mat face = FaceIdentifier.PrepareFace(gray, bounds);
                Identification id = _identifier.Identify(face);
                results.Add(new FaceResult(bounds, id.IsKnown ? id.ClosestName : UnknownLabel, id.Distance, id.IsKnown));
            }

            return results;
        }
    }

    /// <summary>
    /// Örnek eklemek için karedeki tek yüzü hazırlar.
    /// </summary>
    /// <exception cref="FaceAppException">Yüz yoksa veya birden fazla yüz varsa.</exception>
    public Mat ExtractSingleFace(Mat bgr)
    {
        if (_detector is null)
            throw new FaceAppException("Yüz algılama modeli yüklenemediği için örnek eklenemiyor.");

        lock (_lock)
        {
            using Mat gray = ToGray(bgr);
            Rect[] faces = _detector.Detect(gray);

            return faces.Length switch
            {
                0 => throw new FaceAppException("Karede yüz bulunamadı. Kameraya önden bakın."),
                > 1 => throw new FaceAppException("Örnek eklerken karede yalnızca bir yüz olmalı."),
                _ => FaceIdentifier.PrepareFace(gray, faces[0])
            };
        }
    }

    /// <summary>
    /// Modeli eğitir ve dosyaya kaydeder. Bu sırada kamera karelerinin tanınması bekler.
    /// </summary>
    public void TrainAndSave(TrainingData data, AppPaths paths)
    {
        lock (_lock)
        {
            _identifier.Train(data);
            _identifier.Save(paths.ModelFile, paths.LabelsFile);
        }
    }

    public void Reset(AppPaths paths)
    {
        lock (_lock)
            _identifier.Reset(paths.ModelFile, paths.LabelsFile);
    }

    private static Mat ToGray(Mat bgr)
    {
        var gray = new Mat();
        Cv2.CvtColor(bgr, gray, ColorConversionCodes.BGR2GRAY);
        return gray;
    }
}
