using Avalonia.Controls;
using FaceRecognitionApp.Views;

namespace FaceRecognitionApp.Services;

/// <summary>Kullanıcıya soru soran onay pencereleri.</summary>
public interface IDialogService
{
    /// <summary>
    /// Mesajı düğmelerle gösterir; basılan düğmenin yazısını döner.
    /// Pencere düğmeye basılmadan kapatılırsa null döner.
    /// </summary>
    Task<string?> AskAsync(Window owner, string title, string message, params string[] buttons);
}

public class DialogService : IDialogService
{
    public Task<string?> AskAsync(Window owner, string title, string message, params string[] buttons) =>
        new MessageDialog(title, message, buttons).ShowDialog<string?>(owner);
}
