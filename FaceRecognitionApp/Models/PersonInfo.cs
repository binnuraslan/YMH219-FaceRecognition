namespace FaceRecognitionApp.Models;

/// <summary>Örnek kümesindeki bir kişi (etiket) ve örnek sayısı.</summary>
public record PersonInfo(string Name, int SampleCount)
{
    public string Display => $"{Name} ({SampleCount} örnek)";
}
