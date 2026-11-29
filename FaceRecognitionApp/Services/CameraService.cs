using OpenCvSharp;

namespace FaceRecognitionApp.Services;

/// <summary>
/// Kameradan arka plan iş parçacığında kare okur ve her kareyi olayla bildirir.
/// </summary>
public sealed class CameraService : IDisposable
{
    private const int MaxFailedReads = 60;

    private VideoCapture? _capture;
    private CancellationTokenSource? _cts;
    private Task? _loop;

    /// <summary>
    /// Yeni kare geldiğinde arka plan iş parçacığında tetiklenir.
    /// Kare yalnızca olay süresince geçerlidir; saklanacaksa kopyalanmalıdır.
    /// </summary>
    public event Action<Mat>? FrameCaptured;

    /// <summary>Kamera çalışırken kare alınamaz hale gelirse tetiklenir.</summary>
    public event Action<string>? Failed;

    public bool IsRunning => _loop is { IsCompleted: false };

    /// <exception cref="FaceAppException">Kamera açılamazsa.</exception>
    public void Start(int cameraIndex = 0)
    {
        if (IsRunning)
            return;

        var capture = new VideoCapture(cameraIndex);
        if (!capture.IsOpened())
        {
            capture.Dispose();
            throw new FaceAppException(
                "Kamera bulunamadı veya açılamadı. Kameranın bağlı olduğunu ve uygulamayı başlatan programa " +
                "(Rider/Terminal) kamera izni verildiğini kontrol edin. İzin istendiyse verdikten sonra tekrar deneyin.");
        }

        capture.Set(VideoCaptureProperties.FrameWidth, 1280);
        capture.Set(VideoCaptureProperties.FrameHeight, 720);

        _capture = capture;
        _cts = new CancellationTokenSource();
        CancellationToken token = _cts.Token;
        _loop = Task.Run(() => ReadLoop(capture, token), token);
    }

    public void Stop()
    {
        _cts?.Cancel();
        try
        {
            _loop?.Wait(TimeSpan.FromSeconds(3));
        }
        catch (AggregateException)
        {
            // İptal sırasında oluşan hata önemsizdir.
        }

        _capture?.Dispose();
        _capture = null;
        _cts?.Dispose();
        _cts = null;
        _loop = null;
    }

    private void ReadLoop(VideoCapture capture, CancellationToken token)
    {
        using var frame = new Mat();
        int failedReads = 0;
        int blackFrames = 0;
        bool blackWarningSent = false;

        while (!token.IsCancellationRequested)
        {
            if (!capture.Read(frame) || frame.Empty())
            {
                if (++failedReads >= MaxFailedReads)
                {
                    Failed?.Invoke("Kameradan görüntü alınamıyor. Kamera başka bir uygulama tarafından kullanılıyor olabilir.");
                    return;
                }

                Thread.Sleep(30);
                continue;
            }

            failedReads = 0;

            // İzin verilmediğinde macOS hata vermeden tamamen siyah kare gönderebilir.
            Scalar mean = Cv2.Mean(frame);
            if (!blackWarningSent && mean.Val0 < 1 && mean.Val1 < 1 && mean.Val2 < 1)
            {
                if (++blackFrames == 90)
                {
                    blackWarningSent = true;
                    Failed?.Invoke("Kamera görüntüsü tamamen siyah. Kamera izni verilmemiş veya kameranın önü kapalı olabilir.");
                }
            }
            else
            {
                blackFrames = 0;
            }

            // Ayna görüntüsü: kullanıcı kendini aynadaki gibi görsün.
            Cv2.Flip(frame, frame, FlipMode.Y);
            FrameCaptured?.Invoke(frame);
        }
    }

    public void Dispose() => Stop();
}
