namespace FaceRecognitionApp.Models;

/// <summary>Tanıyıcının bir yüz için tahmini.</summary>
/// <param name="ClosestName">Modelde en çok benzeyen kişi.</param>
/// <param name="Distance">LBPH uzaklığı (küçük = daha benzer).</param>
/// <param name="IsKnown">Uzaklık eşiğin altındaysa true.</param>
public record Identification(string ClosestName, double Distance, bool IsKnown);
