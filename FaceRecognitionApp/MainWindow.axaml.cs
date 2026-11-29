using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using FaceRecognitionApp.Models;
using FaceRecognitionApp.Services;
using OpenCvSharp;

namespace FaceRecognitionApp;

public partial class MainWindow : Avalonia.Controls.Window
{
    private enum ViewMode
    {
        Empty,
        Camera,
        Still
    }

    private const int AutoSampleCount = 10;

    private static readonly IBrush InfoBrush = new SolidColorBrush(Color.Parse("#2B8A3E"));
    private static readonly IBrush NeutralBrush = new SolidColorBrush(Color.Parse("#495057"));
    private static readonly IBrush WarningBrush = new SolidColorBrush(Color.Parse("#E8590C"));
    private static readonly IBrush ErrorBrush = new SolidColorBrush(Color.Parse("#C92A2A"));

    private static readonly IBrush KnownBrush = new SolidColorBrush(Color.Parse("#2F9E44"));
    private static readonly IBrush UnknownBrush = new SolidColorBrush(Color.Parse("#F08C00"));
    private static readonly IBrush NoModelBrush = new SolidColorBrush(Color.Parse("#1C7ED6"));

    private readonly AppPaths _paths;
    private readonly FaceDataset _dataset;
    private readonly FaceIdentifier _identifier = new();
    private readonly FaceDetector? _detector;
    private readonly FaceAnalyzer _analyzer;
    private readonly CameraService _camera = new();
    private readonly IDialogService _dialogs;
    private readonly DispatcherTimer _autoSampleTimer;

    private ViewMode _mode = ViewMode.Empty;
    private string _stillName = "";

    // Ekranda gösterilen son kare; örnek ekleme ve yüz kaydetme bunu kullanır.
    private Mat? _lastFrame;
    private IReadOnlyList<FaceResult> _lastResults = Array.Empty<FaceResult>();
    private WriteableBitmap? _bitmap;

    // 1 ise arayüz önceki kareyi henüz göstermedi; kamera iş parçacığı yeni kareyi atlar.
    private int _framePending;

    private bool _modelOutdated;
    private int _autoSamplesLeft;
    private string _autoSampleName = "";
    private bool _resourcesReleased;

    public MainWindow() : this(AppPaths.Default, FaceDetector.DefaultCascadePath, new DialogService())
    {
    }

    public MainWindow(AppPaths paths, string cascadePath, IDialogService dialogs)
    {
        _paths = paths;
        _dialogs = dialogs;
        _dataset = new FaceDataset(paths.SamplesDirectory);

        InitializeComponent();

        string? detectorError = null;
        try
        {
            _detector = new FaceDetector(cascadePath);
        }
        catch (FaceAppException ex)
        {
            detectorError = ex.Message;
        }

        _analyzer = new FaceAnalyzer(_detector, _identifier);
        _identifier.Threshold = ThresholdSlider.Value;
        ThresholdText.Text = $"{ThresholdSlider.Value:0}";

        _camera.FrameCaptured += OnCameraFrame;
        _camera.Failed += message => Dispatcher.UIThread.Post(() => OnCameraFailed(message));

        _autoSampleTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
        _autoSampleTimer.Tick += (_, _) => TakeAutoSample();

        LoadModel();
        RefreshPeople();
        UpdateUi();

        if (detectorError is not null)
            ShowMessage(detectorError + " Görüntü gösterilir ancak yüz algılanamaz.", ErrorBrush);
        else
            ShowMessage("Kamerayı başlatın veya bir görüntü seçin.", NeutralBrush);

        Closed += (_, _) => ReleaseResources();
    }

    // ---- Kamera ----

    private async Task ToggleCameraAsync()
    {
        if (_camera.IsRunning)
        {
            StopCamera();
            ShowMessage("Kamera durduruldu. Son kare ekranda kaldı.", NeutralBrush);
            return;
        }

        CameraButton.IsEnabled = false;
        CameraButton.Content = "Kamera açılıyor...";
        try
        {
            await Task.Run(() => _camera.Start());
            _mode = ViewMode.Camera;
            ShowMessage("Kamera açıldı.", InfoBrush);
        }
        catch (FaceAppException ex)
        {
            ShowMessage(ex.Message, ErrorBrush);
        }
        catch (Exception ex)
        {
            ShowMessage($"Kamera açılamadı: {ex.Message}", ErrorBrush);
        }
        finally
        {
            CameraButton.IsEnabled = true;
            UpdateUi();
        }
    }

    private void StopCamera()
    {
        StopAutoSampling();
        _camera.Stop();
        if (_mode == ViewMode.Camera)
        {
            _mode = _lastFrame is null ? ViewMode.Empty : ViewMode.Still;
            _stillName = "Son kamera karesi";
        }

        UpdateUi();
    }

    /// <summary>Kamera iş parçacığında çalışır: kareyi analiz eder ve arayüze gönderir.</summary>
    private void OnCameraFrame(Mat frame)
    {
        // Arayüz önceki kareyi göstermeden yenisini işlemek gecikmeyi artırır; kare atlanır.
        if (Interlocked.Exchange(ref _framePending, 1) == 1)
            return;

        try
        {
            IReadOnlyList<FaceResult> results = _analyzer.Analyze(frame);
            FrameData data = ImageConverter.ToFrameData(frame);
            Mat copy = frame.Clone();

            Dispatcher.UIThread.Post(() =>
            {
                if (_mode == ViewMode.Camera)
                    ShowFrame(copy, data, results);
                else
                    copy.Dispose();

                Volatile.Write(ref _framePending, 0);
            });
        }
        catch (Exception ex)
        {
            Volatile.Write(ref _framePending, 0);
            Dispatcher.UIThread.Post(() => ShowMessage($"Kare işlenemedi: {ex.Message}", ErrorBrush));
        }
    }

    private void OnCameraFailed(string message)
    {
        if (message.Contains("siyah"))
        {
            ShowMessage(message, WarningBrush);
            return;
        }

        StopCamera();
        ShowMessage(message, ErrorBrush);
    }

    // ---- Görüntü dosyası ----

    private async Task ChooseImageAsync()
    {
        IReadOnlyList<IStorageFile> files;
        try
        {
            files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Görüntü seç",
                AllowMultiple = false,
                FileTypeFilter = new[] { FilePickerFileTypes.ImageAll }
            });
        }
        catch (Exception ex)
        {
            ShowMessage($"Dosya seçme penceresi açılamadı: {ex.Message}", ErrorBrush);
            return;
        }

        string? path = files.Count > 0 ? files[0].TryGetLocalPath() : null;
        if (path is not null)
            OpenImage(path);
    }

    /// <summary>Resim dosyasını açar, yüzleri bulur ve gösterir.</summary>
    public void OpenImage(string path)
    {
        Mat image;
        try
        {
            image = ImageConverter.LoadImage(path);
        }
        catch (FaceAppException ex)
        {
            ShowMessage(ex.Message, ErrorBrush);
            return;
        }

        if (_camera.IsRunning)
            StopCamera();

        _mode = ViewMode.Still;
        _stillName = Path.GetFileName(path);
        AnalyzeStill(image);

        int count = _lastResults.Count;
        ShowMessage(count == 0
                ? $"\"{_stillName}\" içinde yüz bulunamadı."
                : $"\"{_stillName}\" içinde {count} yüz bulundu.",
            count == 0 ? WarningBrush : InfoBrush);
    }

    /// <summary>Durağan görüntüyü (dosya veya son kamera karesi) yeniden analiz eder.</summary>
    private void AnalyzeStill(Mat image)
    {
        IReadOnlyList<FaceResult> results = _analyzer.Analyze(image);
        ShowFrame(image, ImageConverter.ToFrameData(image), results);
        UpdateUi();
    }

    private void ReanalyzeStill()
    {
        if (_mode == ViewMode.Still && _lastFrame is not null)
            AnalyzeStill(_lastFrame.Clone());
    }

    // ---- Ekrana çizim ----

    /// <summary>Kareyi gösterir ve yüz kutularını çizer. <paramref name="frame"/> artık pencereye aittir.</summary>
    private void ShowFrame(Mat frame, FrameData data, IReadOnlyList<FaceResult> results)
    {
        _lastFrame?.Dispose();
        _lastFrame = frame;
        _lastResults = results;

        WriteableBitmap bitmap = ImageConverter.CopyToBitmap(data, _bitmap);
        if (!ReferenceEquals(bitmap, _bitmap))
        {
            _bitmap = bitmap;
            FrameImage.Source = bitmap;
            ImageHost.Width = data.Width;
            ImageHost.Height = data.Height;
        }

        FrameImage.InvalidateVisual();
        PlaceholderText.IsVisible = false;
        DrawOverlay(results, data.Width, data.Height);
        UpdateFaceList(results);
        SaveFacesButton.IsEnabled = results.Count > 0;
    }

    private void DrawOverlay(IReadOnlyList<FaceResult> results, int width, int height)
    {
        OverlayCanvas.Children.Clear();

        // Kutular ve yazılar görüntüyle birlikte ölçeklendiği için kalınlık görüntü boyutuna göre seçilir.
        double stroke = Math.Max(2, width / 320.0);
        double fontSize = Math.Max(14, height / 26.0);

        foreach (FaceResult face in results)
        {
            IBrush brush = face.Distance is null ? NoModelBrush : face.IsKnown ? KnownBrush : UnknownBrush;

            var box = new Border
            {
                Width = face.Bounds.Width,
                Height = face.Bounds.Height,
                BorderBrush = brush,
                BorderThickness = new Thickness(stroke),
                CornerRadius = new CornerRadius(stroke * 2)
            };
            Canvas.SetLeft(box, face.Bounds.X);
            Canvas.SetTop(box, face.Bounds.Y);
            OverlayCanvas.Children.Add(box);

            string text = face.Confidence is null ? face.Label : $"{face.Label}  %{face.Confidence}";
            var label = new Border
            {
                Background = brush,
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(fontSize * 0.4, fontSize * 0.1),
                Child = new TextBlock { Text = text, Foreground = Brushes.White, FontSize = fontSize, FontWeight = FontWeight.SemiBold }
            };
            double labelHeight = fontSize * 1.6;
            Canvas.SetLeft(label, face.Bounds.X);
            Canvas.SetTop(label, face.Bounds.Y >= labelHeight + stroke
                ? face.Bounds.Y - labelHeight - stroke
                : face.Bounds.Bottom + stroke);
            OverlayCanvas.Children.Add(label);
        }
    }

    private void UpdateFaceList(IReadOnlyList<FaceResult> results)
    {
        // Kamera her karede liste üretir; içerik değişmediyse listeyi yeniden kurmaya gerek yok.
        if (FaceList.ItemsSource is IReadOnlyList<FaceResult> old &&
            old.Select(r => r.Description).SequenceEqual(results.Select(r => r.Description)))
        {
            return;
        }

        FaceList.ItemsSource = results;
        NoFaceText.IsVisible = results.Count == 0;
        NoFaceText.Text = _analyzer.CanDetect ? "Karede yüz bulunamadı." : "Yüz algılama modeli yüklenemedi.";
    }

    // ---- Örnek ekleme ve eğitim ----

    private void AddSample()
    {
        string name = NameBox.Text?.Trim() ?? "";
        if (TryAddSample(name, out string message))
        {
            ShowMessage(message, InfoBrush);
        }
        else
        {
            ShowMessage(message, ErrorBrush);
        }
    }

    /// <summary>Son karedeki tek yüzü kişinin örneklerine ekler.</summary>
    private bool TryAddSample(string name, out string message)
    {
        string? nameError = FaceDataset.ValidateName(name);
        if (nameError is not null)
        {
            message = nameError;
            NameBox.Focus();
            return false;
        }

        if (_lastFrame is null)
        {
            message = "Önce kamerayı başlatın veya bir görüntü seçin.";
            return false;
        }

        try
        {
            using Mat face = _analyzer.ExtractSingleFace(_lastFrame);
            int total = _dataset.AddSample(name, face);
            _modelOutdated = true;
            RefreshPeople();
            UpdateModelStatus();
            message = $"\"{name}\" için örnek eklendi (toplam {total}).";
            return true;
        }
        catch (FaceAppException ex)
        {
            message = ex.Message;
            return false;
        }
    }

    private void StartAutoSampling()
    {
        string name = NameBox.Text?.Trim() ?? "";
        string? nameError = FaceDataset.ValidateName(name);
        if (nameError is not null)
        {
            ShowMessage(nameError, ErrorBrush);
            NameBox.Focus();
            return;
        }

        if (!_camera.IsRunning)
        {
            ShowMessage("Otomatik örnek almak için önce kamerayı başlatın.", ErrorBrush);
            return;
        }

        _autoSampleName = name;
        _autoSamplesLeft = AutoSampleCount;
        _autoSampleTimer.Start();
        ShowMessage($"\"{name}\" için örnek alınıyor: 0/{AutoSampleCount}. Kameraya bakın.", NeutralBrush);
        UpdateUi();
    }

    private void TakeAutoSample()
    {
        if (!_camera.IsRunning)
        {
            StopAutoSampling();
            return;
        }

        if (TryAddSample(_autoSampleName, out string message))
        {
            _autoSamplesLeft--;
            int taken = AutoSampleCount - _autoSamplesLeft;
            if (_autoSamplesLeft == 0)
            {
                StopAutoSampling();
                ShowMessage($"\"{_autoSampleName}\" için {AutoSampleCount} örnek eklendi. Diğer kişiyi de ekleyip modeli eğitin.",
                    InfoBrush);
            }
            else
            {
                ShowMessage($"\"{_autoSampleName}\" için örnek alınıyor: {taken}/{AutoSampleCount}", NeutralBrush);
            }
        }
        else
        {
            // Yüz kısa süre görünmezse beklenir; sebep kullanıcıya gösterilir.
            ShowMessage($"Örnek bekleniyor ({AutoSampleCount - _autoSamplesLeft}/{AutoSampleCount}): {message}",
                WarningBrush);
        }
    }

    private void StopAutoSampling()
    {
        _autoSampleTimer.Stop();
        _autoSamplesLeft = 0;
        UpdateUi();
    }

    private async Task TrainAsync()
    {
        StopAutoSampling();
        TrainButton.IsEnabled = false;
        TrainButton.Content = "Eğitiliyor...";
        ShowMessage("Model eğitiliyor...", NeutralBrush);

        try
        {
            (int people, int samples, int skipped) = await Task.Run(() =>
            {
                using TrainingData data = _dataset.LoadTrainingData();
                _analyzer.TrainAndSave(data, _paths);
                return (data.Names.Count, data.Images.Count, data.SkippedFiles);
            });

            _modelOutdated = false;
            RefreshPeople();
            UpdateModelStatus();
            string skippedText = skipped > 0 ? $" Okunamayan {skipped} dosya atlandı." : "";
            ShowMessage($"Model eğitildi: {people} kişi, {samples} örnek.{skippedText}", InfoBrush);
            ReanalyzeStill();
        }
        catch (FaceAppException ex)
        {
            ShowMessage(ex.Message, ErrorBrush);
        }
        catch (OpenCVException ex)
        {
            ShowMessage($"Model eğitilemedi: {ex.Message}", ErrorBrush);
        }
        finally
        {
            TrainButton.Content = "Modeli Eğit";
            TrainButton.IsEnabled = true;
        }
    }

    private void LoadModel()
    {
        try
        {
            _identifier.Load(_paths.ModelFile, _paths.LabelsFile);
        }
        catch (FaceAppException)
        {
            // Model yoksa durum metni kullanıcıya ne yapacağını söyler.
        }

        UpdateModelStatus();
    }

    private void UpdateModelStatus()
    {
        if (!_identifier.IsTrained)
        {
            ModelStatusText.Text =
                $"Model eğitilmedi. En az {FaceIdentifier.MinPeople} kişi için {FaceDataset.MinSamplesPerPerson}'er örnek ekleyip \"Modeli Eğit\"e basın.";
            ModelStatusText.Foreground = WarningBrush;
        }
        else if (_modelOutdated)
        {
            ModelStatusText.Text = "Yeni örnekler eklendi ya da silindi. Tanımaya dahil olması için modeli yeniden eğitin.";
            ModelStatusText.Foreground = WarningBrush;
        }
        else
        {
            ModelStatusText.Text = $"Model hazır: {string.Join(", ", _identifier.Names)}";
            ModelStatusText.Foreground = InfoBrush;
        }
    }

    private void RefreshPeople()
    {
        string? selected = (PeopleList.SelectedItem as PersonInfo)?.Name;
        IReadOnlyList<PersonInfo> people = _dataset.GetPeople();
        PeopleList.ItemsSource = people;
        PeopleList.SelectedItem = people.FirstOrDefault(p => p.Name == selected);
        PeopleList.IsVisible = people.Count > 0;
        NoPeopleText.IsVisible = people.Count == 0;
        DeletePersonButton.IsEnabled = PeopleList.SelectedItem is not null;
    }

    private async Task DeletePersonAsync()
    {
        if (PeopleList.SelectedItem is not PersonInfo person)
        {
            ShowMessage("Silinecek kişiyi listeden seçin.", ErrorBrush);
            return;
        }

        string? answer = await _dialogs.AskAsync(this, "Kişiyi sil",
            $"\"{person.Name}\" kişisinin {person.SampleCount} örneği silinsin mi?\nBu işlem geri alınamaz.",
            "Sil", "Vazgeç");
        if (answer != "Sil")
            return;

        try
        {
            StopAutoSampling();
            _dataset.DeletePerson(person.Name);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ShowMessage($"Örnekler silinemedi: {ex.Message}", ErrorBrush);
            return;
        }

        RefreshPeople();
        if (_dataset.GetPeople().Count == 0)
        {
            _analyzer.Reset(_paths);
            _modelOutdated = false;
            ReanalyzeStill();
        }
        else
        {
            _modelOutdated = true;
        }

        UpdateModelStatus();
        ShowMessage($"\"{person.Name}\" ve örnekleri silindi.", InfoBrush);
    }

    // ---- Yüzleri kaydetme ve klasör ----

    /// <summary>Son karede algılanan yüzleri renkli PNG olarak ayrı klasöre kaydeder.</summary>
    public void SaveDetectedFaces()
    {
        if (_lastFrame is null || _lastResults.Count == 0)
        {
            ShowMessage("Kaydedilecek yüz yok.", ErrorBrush);
            return;
        }

        try
        {
            Directory.CreateDirectory(_paths.SavedFacesDirectory);
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            for (int i = 0; i < _lastResults.Count; i++)
            {
                FaceResult face = _lastResults[i];
                string file = Path.Combine(_paths.SavedFacesDirectory, $"{stamp}-{i + 1}-{face.Label}.png");
                ImageConverter.SaveRegion(_lastFrame, face.Bounds, file);
            }

            ShowMessage($"{_lastResults.Count} yüz \"kaydedilen-yuzler\" klasörüne kaydedildi.", InfoBrush);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OpenCVException)
        {
            ShowMessage($"Yüzler kaydedilemedi: {ex.Message}", ErrorBrush);
        }
    }

    private void OpenDataFolder()
    {
        try
        {
            Directory.CreateDirectory(_paths.Root);
            Process.Start(new ProcessStartInfo { FileName = _paths.Root, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            ShowMessage($"Klasör açılamadı: {ex.Message}", ErrorBrush);
        }
    }

    // ---- Arayüz durumu ----

    private void UpdateUi()
    {
        bool cameraOn = _camera.IsRunning;
        CameraButton.Content = cameraOn ? "■ Kamerayı Durdur" : "▶ Kamerayı Başlat";
        AutoSampleButton.IsEnabled = cameraOn && _autoSamplesLeft == 0;
        AddSampleButton.IsEnabled = _autoSamplesLeft == 0;
        SaveFacesButton.IsEnabled = _lastResults.Count > 0;
        DeletePersonButton.IsEnabled = PeopleList.SelectedItem is not null;

        (string text, string background, string foreground) = _mode switch
        {
            ViewMode.Camera => ("● Kamera açık", "#D3F9D8", "#2B8A3E"),
            ViewMode.Still => ($"Görüntü: {_stillName}", "#D0EBFF", "#1864AB"),
            _ => ("Hazır", "#E9ECEF", "#495057")
        };
        ModeText.Text = text;
        ModeBadge.Background = new SolidColorBrush(Color.Parse(background));
        ModeText.Foreground = new SolidColorBrush(Color.Parse(foreground));
    }

    private void ShowMessage(string message, IBrush brush)
    {
        MessageText.Text = message;
        MessageText.Foreground = brush;
    }

    /// <summary>Kamera, modeller ve son kare serbest bırakılır. İki kez çağrılması sorun değildir.</summary>
    public void ReleaseResources()
    {
        if (_resourcesReleased)
            return;

        _resourcesReleased = true;
        _autoSampleTimer.Stop();
        _camera.Dispose();
        _detector?.Dispose();
        _identifier.Dispose();
        _lastFrame?.Dispose();
        _lastFrame = null;
    }

    // ---- Olay işleyicileri ----

    private async void OnCameraClick(object? sender, RoutedEventArgs e) => await ToggleCameraAsync();

    private async void OnChooseImageClick(object? sender, RoutedEventArgs e) => await ChooseImageAsync();

    private void OnSaveFacesClick(object? sender, RoutedEventArgs e) => SaveDetectedFaces();

    private void OnAddSampleClick(object? sender, RoutedEventArgs e) => AddSample();

    private void OnAutoSampleClick(object? sender, RoutedEventArgs e) => StartAutoSampling();

    private async void OnTrainClick(object? sender, RoutedEventArgs e) => await TrainAsync();

    private async void OnDeletePersonClick(object? sender, RoutedEventArgs e) => await DeletePersonAsync();

    private void OnOpenFolderClick(object? sender, RoutedEventArgs e) => OpenDataFolder();

    private void OnPeopleSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        DeletePersonButton.IsEnabled = PeopleList.SelectedItem is not null;
        if (PeopleList.SelectedItem is PersonInfo person)
            NameBox.Text = person.Name;
    }

    private void OnThresholdChanged(object? sender, Avalonia.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        // InitializeComponent sırasında da çağrılabilir; alanlar henüz hazır olmayabilir.
        if (ThresholdText is null)
            return;

        ThresholdText.Text = $"{e.NewValue:0}";
        _identifier.Threshold = e.NewValue;
        ReanalyzeStill();
    }
}
