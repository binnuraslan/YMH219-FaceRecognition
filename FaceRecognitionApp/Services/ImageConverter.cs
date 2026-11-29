using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using OpenCvSharp;
using Rect = OpenCvSharp.Rect;

namespace FaceRecognitionApp.Services;

/// <summary>Ekrana çizilecek bir karenin piksel verisi (BGRA, satır satır).</summary>
public record FrameData(byte[] Pixels, int Width, int Height);

/// <summary>OpenCV görüntüsü (Mat) ile Avalonia bitmap'i arasında dönüşüm ve dosya işlemleri.</summary>
public static class ImageConverter
{
    /// <summary>BGR renkli Mat'ı BGRA piksel dizisine çevirir (arka plan iş parçacığında çağrılabilir).</summary>
    public static FrameData ToFrameData(Mat bgr)
    {
        using var bgra = new Mat();
        Cv2.CvtColor(bgr, bgra, ColorConversionCodes.BGR2BGRA);

        int width = bgra.Width, height = bgra.Height;
        int rowBytes = width * 4;
        var pixels = new byte[rowBytes * height];
        for (int y = 0; y < height; y++)
            Marshal.Copy(bgra.Ptr(y), pixels, y * rowBytes, rowBytes);

        return new FrameData(pixels, width, height);
    }

    /// <summary>
    /// Kareyi bitmap'e yazar. Boyut aynıysa aynı bitmap tekrar kullanılır; her karede yeni bitmap
    /// oluşturulmadığı için bellek kullanımı sabit kalır.
    /// </summary>
    public static WriteableBitmap CopyToBitmap(FrameData frame, WriteableBitmap? reuse)
    {
        WriteableBitmap bitmap = reuse is not null &&
                                 reuse.PixelSize.Width == frame.Width && reuse.PixelSize.Height == frame.Height
            ? reuse
            : new WriteableBitmap(new PixelSize(frame.Width, frame.Height), new Vector(96, 96),
                PixelFormat.Bgra8888, AlphaFormat.Opaque);

        int rowBytes = frame.Width * 4;
        using ILockedFramebuffer buffer = bitmap.Lock();
        for (int y = 0; y < frame.Height; y++)
            Marshal.Copy(frame.Pixels, y * rowBytes, buffer.Address + y * buffer.RowBytes, rowBytes);

        return bitmap;
    }

    /// <summary>
    /// Resim dosyasını okur; çok büyük resimleri en fazla <paramref name="maxSide"/> piksele küçültür.
    /// </summary>
    /// <exception cref="FaceAppException">Dosya yoksa veya resim değilse.</exception>
    public static Mat LoadImage(string path, int maxSide = 1600)
    {
        byte[] bytes;
        try
        {
            bytes = File.ReadAllBytes(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new FaceAppException($"Görüntü dosyası okunamadı: {ex.Message}", ex);
        }

        Mat image = bytes.Length == 0 ? new Mat() : Cv2.ImDecode(bytes, ImreadModes.Color);
        if (image.Empty())
        {
            image.Dispose();
            throw new FaceAppException($"\"{Path.GetFileName(path)}\" desteklenen bir resim dosyası değil.");
        }

        int longest = Math.Max(image.Width, image.Height);
        if (longest > maxSide)
        {
            double scale = (double)maxSide / longest;
            Cv2.Resize(image, image, new OpenCvSharp.Size(), scale, scale, InterpolationFlags.Area);
        }

        return image;
    }

    /// <summary>Görüntüden bir bölgeyi renkli PNG olarak kaydeder.</summary>
    public static void SaveRegion(Mat bgr, Rect region, string path)
    {
        Rect safe = region.Intersect(new Rect(0, 0, bgr.Width, bgr.Height));
        using var roi = new Mat(bgr, safe);
        Cv2.ImEncode(".png", roi, out byte[] bytes);
        File.WriteAllBytes(path, bytes);
    }
}
