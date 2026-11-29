namespace FaceRecognitionApp.Services;

/// <summary>Kullanıcıya gösterilecek açıklayıcı mesajı olan uygulama hatası.</summary>
public class FaceAppException : Exception
{
    public FaceAppException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}
