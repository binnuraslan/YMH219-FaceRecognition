using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace FaceRecognitionApp.Views;

/// <summary>
/// Mesaj ve düğmelerden oluşan küçük onay penceresi.
/// Avalonia'da hazır MessageBox olmadığı için kodla oluşturulur.
/// </summary>
public class MessageDialog : Window
{
    public MessageDialog(string title, string message, IReadOnlyList<string> buttons)
    {
        Title = title;
        Width = 420;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var buttonRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right
        };

        for (int i = 0; i < buttons.Count; i++)
        {
            string label = buttons[i];
            var button = new Button
            {
                Content = label,
                MinWidth = 90,
                HorizontalContentAlignment = HorizontalAlignment.Center
            };

            // İlk düğme önerilen seçenektir.
            if (i == 0)
                button.Classes.Add("accent");

            button.Click += (_, _) => Close(label);
            buttonRow.Children.Add(button);
        }

        Content = new StackPanel
        {
            Margin = new Thickness(20),
            Spacing = 18,
            Children =
            {
                new TextBlock
                {
                    Text = message,
                    TextWrapping = TextWrapping.Wrap,
                    FontSize = 14
                },
                buttonRow
            }
        };

        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
                Close(null);
        };
    }
}
