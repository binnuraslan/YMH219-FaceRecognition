using OpenCvSharp;

namespace FaceRecognitionApp.Models;

/// <summary>Görüntüde bulunan tek bir yüz ve tanıma sonucu.</summary>
/// <param name="Bounds">Yüz bölgesi (piksel).</param>
/// <param name="Label">Ekranda gösterilecek ad: kişi adı, "Bilinmiyor" ya da model yoksa "Yüz".</param>
/// <param name="Distance">LBPH uzaklığı; küçük değer daha benzer demektir. Model yoksa null.</param>
/// <param name="IsKnown">Uzaklık eşiğin altında mı (kişi tanındı mı)?</param>
public record FaceResult(Rect Bounds, string Label, double? Distance, bool IsKnown)
{
    /// <summary>
    /// Uzaklıktan hesaplanan 0–100 arası güven skoru. Uzaklık 0 ise %100, 100 ve üstü ise %0.
    /// </summary>
    public int? Confidence => Distance is null ? null : (int)Math.Round(Math.Clamp(100 - Distance.Value, 0, 100));

    public string Description => Distance is null
        ? Label
        : $"{Label} – güven %{Confidence} (uzaklık {Distance:0.0})";
}
