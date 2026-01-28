using ImageEnchancer.WPF.Models;
using ImageEnchancer.WPF.Services;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using SixLabors.ImageSharp.Processing.Processors.Transforms;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;

namespace ImageEnchancer.WPF.ViewModels
{
    public class MainViewModel : INotifyPropertyChanged
    {
        private readonly IImageEnhancementService _enhancementService;
        private CancellationTokenSource _cancellationTokenSource;
        private CancellationTokenSource _previewCancellationTokenSource;
        private readonly TimeSpan _previewDebounceDelay = TimeSpan.FromMilliseconds(300);
        private long _estimatedFileSize = 0;
        private CancellationTokenSource _sizeEstimationCancellationTokenSource;

        private byte[] _originalImage;
        private byte[] _enhancedImage;
        private BitmapImage _originalImagePreview;
        private BitmapImage _previewImage;
        private string _originalImagePath;
        private string _enhancedImagePath;
        private bool _isProcessing;
        private bool _isDragOver;
        private double _progressValue;
        private string _progressText;
        private string _statusMessage;
        private EnhancementSettings _settings;
        private string _scaleFactorText;
        private Visibility _scaleFactorVisibility = Visibility.Collapsed;

        public MainViewModel(IImageEnhancementService enhancementService)
        {
            _enhancementService = enhancementService ?? throw new ArgumentNullException(nameof(enhancementService));
            _settings = new EnhancementSettings();
            Resolutions = new ObservableCollection<Resolution>(Resolution.StandardResolutions);

            LoadImageCommand = new RelayCommand(LoadImage);
            SaveImageCommand = new RelayCommand(SaveImage, () => CanSave);
            EnhanceCommand = new RelayCommand(EnhanceImage, () => CanEnhance);
            CancelCommand = new RelayCommand(CancelProcessing, () => CanCancel);
            SetOutputFormatCommand = new RelayCommand<string>(SetOutputFormat);

            _settings.PropertyChanged += OnSettingsOrImageChanged;
        }

        public byte[] OriginalImage
        {
            get => _originalImage;
            set
            {
                if (SetProperty(ref _originalImage, value))
                {
                    OnPropertyChanged(nameof(HasImage));

                    if (value != null)
                    {
                        Task.Run(() => GenerateThumbnailAsync(value, 500, 500))
                            .ContinueWith(t =>
                            {
                                if (t.IsCompletedSuccessfully && t.Result != null)
                                {
                                    OriginalImagePreview = t.Result;
                                }
                            }, TaskScheduler.FromCurrentSynchronizationContext());

                        _enhancedImage = null;
                        PreviewImage = null;
                        EnhancedImagePath = null;
                        ScaleFactorVisibility = Visibility.Collapsed;

                        AutoSelectResolutionBasedOnOrientation(value);
                        UpdateScaleFactor();
                    }
                    else
                    {
                        OriginalImagePreview = null;
                        PreviewImage = null;
                        ScaleFactorVisibility = Visibility.Collapsed;
                        OnPropertyChanged(nameof(HasImage));
                    }
                }
            }
        }

        public long EstimatedFileSize
        {
            get => _estimatedFileSize;
            private set => SetProperty(ref _estimatedFileSize, value);
        }

        public string EstimatedFileSizeText
        {
            get
            {
                if (EstimatedFileSize == 0) return "—";
                if (EstimatedFileSize > 1024 * 1024)
                    return $"{EstimatedFileSize / (1024.0 * 1024.0):F2} МБ";
                else
                    return $"{EstimatedFileSize / 1024.0:F0} КБ";
            }
        }

        public byte[] EnhancedImage
        {
            get => _enhancedImage;
            private set => SetProperty(ref _enhancedImage, value);
        }

        public BitmapImage OriginalImagePreview
        {
            get => _originalImagePreview;
            private set => SetProperty(ref _originalImagePreview, value);
        }

        public BitmapImage PreviewImage
        {
            get => _previewImage;
            private set => SetProperty(ref _previewImage, value);
        }

        public string OriginalImagePath
        {
            get => _originalImagePath;
            set => SetProperty(ref _originalImagePath, value);
        }

        public string EnhancedImagePath
        {
            get => _enhancedImagePath;
            set => SetProperty(ref _enhancedImagePath, value);
        }

        public bool IsProcessing
        {
            get => _isProcessing;
            set
            {
                if (SetProperty(ref _isProcessing, value))
                {
                    OnPropertyChanged(nameof(CanSave));
                    OnPropertyChanged(nameof(CanEnhance));
                    OnPropertyChanged(nameof(CanCancel));
                    OnPropertyChanged(nameof(CanChangeSettings));
                }
            }
        }

        public bool IsDragOver
        {
            get => _isDragOver;
            set => SetProperty(ref _isDragOver, value);
        }

        public double ProgressValue
        {
            get => _progressValue;
            set => SetProperty(ref _progressValue, value);
        }

        public string ProgressText
        {
            get => _progressText;
            set => SetProperty(ref _progressText, value);
        }

        public string StatusMessage
        {
            get => _statusMessage;
            set => SetProperty(ref _statusMessage, value);
        }

        public EnhancementSettings Settings
        {
            get => _settings;
            set => SetProperty(ref _settings, value);
        }

        public string ScaleFactorText
        {
            get => _scaleFactorText;
            private set => SetProperty(ref _scaleFactorText, value);
        }

        public Visibility ScaleFactorVisibility
        {
            get => _scaleFactorVisibility;
            private set => SetProperty(ref _scaleFactorVisibility, value);
        }

        public ObservableCollection<Resolution> Resolutions { get; }

        public ObservableCollection<InterpolationMode> InterpolationModes { get; } = new ObservableCollection<InterpolationMode>
        {
            InterpolationMode.Bicubic,
            InterpolationMode.Lanczos,
            InterpolationMode.NearestNeighbor,
            InterpolationMode.Box
        };

        public bool HasImage => OriginalImage != null;

        public bool CanSave => EnhancedImage != null && !IsProcessing;
        public bool CanEnhance => OriginalImage != null && !IsProcessing;
        public bool CanCancel => IsProcessing;
        public bool CanChangeSettings => !IsProcessing;


        public ICommand LoadImageCommand { get; }
        public ICommand SaveImageCommand { get; }
        public ICommand EnhanceCommand { get; }
        public ICommand CancelCommand { get; }
        public ICommand SetOutputFormatCommand { get; }

        public void LoadImageFromPath(string filePath)
        {
            try
            {
                var imageData = File.ReadAllBytes(filePath);
                OriginalImage = imageData;
                OriginalImagePath = filePath;
                StatusMessage = $"Загружено: {Path.GetFileName(filePath)} ({GetImageDimensions(imageData)})";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка загрузки: {ex.Message}", "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void LoadImage()
        {
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "Image Files|*.jpg;*.jpeg;*.png;*.bmp;*.gif|All Files|*.*",
                Title = "Выберите изображение"
            };

            if (dialog.ShowDialog(Application.Current.MainWindow) == true)
            {
                LoadImageFromPath(dialog.FileName);
            }
        }

        private void SetOutputFormat(string format)
        {
            if (Enum.TryParse<OutputFormat>(format, true, out var result))
            {
                Settings.OutputFormat = result;
            }
        }

        private void SaveImage()
        {
            var dialog = new Microsoft.Win32.SaveFileDialog
            {
                Filter = "PNG Image|*.png|JPEG Image|*.jpg;*.jpeg|All Files|*.*",
                Title = "Сохранить улучшенное изображение",
                FileName = GetDefaultSaveName()
            };

            if (dialog.ShowDialog(Application.Current.MainWindow) == true)
            {
                try
                {
                    File.WriteAllBytes(dialog.FileName, EnhancedImage);
                    EnhancedImagePath = dialog.FileName;
                    StatusMessage = $"Сохранено: {Path.GetFileName(dialog.FileName)} ({GetImageDimensions(EnhancedImage)})";
                    MessageBox.Show("Изображение успешно сохранено!", "Успех",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Ошибка сохранения: {ex.Message}", "Ошибка",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private async void EnhanceImage()
        {
            if (!CanEnhance) return;

            IsProcessing = true;
            ProgressValue = 0;
            ProgressText = "0%";
            StatusMessage = "Начинаю обработку...";
            _previewCancellationTokenSource?.Cancel();
            _sizeEstimationCancellationTokenSource?.Cancel();

            _cancellationTokenSource = new CancellationTokenSource();

            try
            {
                var progress = new Progress<double>(value =>
                {
                    ProgressValue = value;
                    ProgressText = $"{value:F0}%";
                });

                var originalDimensions = GetImageDimensions(OriginalImage);

                var enhancedBytes = await Task.Run(() =>
                    _enhancementService.EnhanceImageAsync(
                        OriginalImage,
                        Settings,
                        progress,
                        _cancellationTokenSource.Token));

                EnhancedImage = enhancedBytes;
                PreviewImage = await Task.Run(() => BytesToBitmapImage(enhancedBytes));

                var resultDimensions = GetImageDimensions(enhancedBytes);
                var fileSizeText = enhancedBytes.Length > 1024 * 1024
                    ? $"{enhancedBytes.Length / (1024.0 * 1024.0):F2} МБ"
                    : $"{enhancedBytes.Length / 1024.0:F0} КБ";

                StatusMessage = $"Готово! {originalDimensions} → {resultDimensions}, размер: {fileSizeText}";

                MessageBox.Show($"Изображение улучшено!\nИсходный размер: {originalDimensions}\nРезультат: {resultDimensions}\nРазмер файла: {fileSizeText}",
                    "Успех", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (OperationCanceledException)
            {
                StatusMessage = "Обработка отменена";
            }
            catch (Exception ex)
            {
                StatusMessage = $"Ошибка: {ex.Message}";
                MessageBox.Show($"Ошибка обработки: {ex.Message}", "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                IsProcessing = false;
                _cancellationTokenSource?.Dispose();
                _cancellationTokenSource = null;
            }
        }

        private void CancelProcessing()
        {
            _cancellationTokenSource?.Cancel();
            StatusMessage = "Отмена обработки...";
        }

        private async void OnSettingsOrImageChanged(object sender, PropertyChangedEventArgs e)
        {
            if (IsProcessing || OriginalImage == null) return;

            _previewCancellationTokenSource?.Cancel();
            _sizeEstimationCancellationTokenSource?.Cancel();
            _previewCancellationTokenSource = new CancellationTokenSource();
            _sizeEstimationCancellationTokenSource = new CancellationTokenSource();

            var previewToken = _previewCancellationTokenSource.Token;
            var sizeToken = _sizeEstimationCancellationTokenSource.Token;

            try
            {
                await Task.Delay(_previewDebounceDelay, previewToken);
                var previewTask = GeneratePreviewAsync(previewToken);
                var sizeTask = EstimateFileSizeAsync(sizeToken);

                await Task.WhenAll(previewTask, sizeTask);
            }
            catch (TaskCanceledException)
            {

            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Ошибка обновления: {ex.Message}");
            }
        }

        private async Task EstimateFileSizeAsync(CancellationToken cancellationToken = default)
        {
            if (OriginalImage == null || IsProcessing) return;

            try
            {
                var size = await _enhancementService.EstimateFileSizeAsync(OriginalImage, Settings);

                if (!cancellationToken.IsCancellationRequested)
                {
                    EstimatedFileSize = size;
                    OnPropertyChanged(nameof(EstimatedFileSizeText));
                }
            }
            catch (OperationCanceledException)
            {

            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Ошибка расчёта размера: {ex.Message}");
                EstimatedFileSize = 0;
                OnPropertyChanged(nameof(EstimatedFileSizeText));
            }
        }

        private async Task GeneratePreviewAsync(CancellationToken cancellationToken = default)
        {
            if (OriginalImage == null || IsProcessing) return;

            try
            {
                var previewBytes = await _enhancementService.EnhanceImageAsync(
                    OriginalImage,
                    Settings,
                    null,
                    cancellationToken
                );

                var bitmap = await Task.Run(() => BytesToBitmapImage(previewBytes), cancellationToken);

                if (!cancellationToken.IsCancellationRequested && bitmap != null)
                {
                    PreviewImage = bitmap;
                }
            }
            catch (OperationCanceledException)
            {

            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Ошибка генерации предпросмотра: {ex.Message}");
            }
        }

        private void UpdateScaleFactor()
        {
            if (OriginalImage == null || Settings?.TargetResolution == null)
            {
                ScaleFactorVisibility = Visibility.Collapsed;
                return;
            }

            try
            {
                using var ms = new MemoryStream(OriginalImage);
                using var image = Image.Load<Rgb24>(ms);

                var originalWidth = image.Width;
                var originalHeight = image.Height;
                var targetWidth = Settings.TargetResolution.Width;
                var targetHeight = Settings.TargetResolution.Height;

                if (targetWidth == 0 || targetHeight == 0)
                {
                    ScaleFactorVisibility = Visibility.Collapsed;
                    return;
                }

                float ratio;
                if (originalWidth >= originalHeight)
                {
                    ratio = (float)targetWidth / originalWidth;
                }
                else
                {
                    ratio = (float)targetHeight / originalHeight;
                }

                ScaleFactorText = $"×{ratio:F1}";
                ScaleFactorVisibility = Visibility.Visible;
            }
            catch
            {
                ScaleFactorVisibility = Visibility.Collapsed;
            }
        }

        private void AutoSelectResolutionBasedOnOrientation(byte[] imageData)
        {
            try
            {
                using var ms = new MemoryStream(imageData);
                using var image = Image.Load<Rgb24>(ms);

                bool isLandscape = image.Width >= image.Height;
                string targetKeyword = isLandscape ? "Ландшафт" : "Портрет";

                var matchingResolution = Resolutions.FirstOrDefault(r =>
                    r.Name.Contains("2K") && r.Name.Contains(targetKeyword));

                if (matchingResolution != null)
                {
                    Settings.TargetResolution = matchingResolution;
                }
            }
            catch
            {
                
            }
        }

        private async Task<BitmapImage> GenerateThumbnailAsync(byte[] imageData, int maxWidth, int maxHeight)
        {
            return await Task.Run(() =>
            {
                try
                {
                    using var msInput = new MemoryStream(imageData);
                    using var image = Image.Load<Rgb24>(msInput);

                    image.Mutate(ctx => ctx.Resize(new ResizeOptions
                    {
                        Size = new SixLabors.ImageSharp.Size(maxWidth, maxHeight),
                        Mode = SixLabors.ImageSharp.Processing.ResizeMode.Max,
                        Sampler = new BicubicResampler()
                    }));

                    using var msOutput = new MemoryStream();
                    image.SaveAsPng(msOutput);
                    msOutput.Position = 0;

                    var bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.StreamSource = msOutput;
                    bitmap.EndInit();
                    bitmap.Freeze();
                    return bitmap;
                }
                catch
                {
                    return null;
                }
            });
        }

        private BitmapImage BytesToBitmapImage(byte[] bytes)
        {
            try
            {
                using var ms = new MemoryStream(bytes);
                ms.Position = 0;

                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.StreamSource = ms;
                bitmap.EndInit();
                bitmap.Freeze();
                return bitmap;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Ошибка конвертации в BitmapImage: {ex.Message}");
                return null;
            }
        }

        private string GetImageDimensions(byte[] imageData)
        {
            try
            {
                using var ms = new MemoryStream(imageData);
                using var image = Image.Load<Rgb24>(ms);
                return $"{image.Width}×{image.Height}";
            }
            catch
            {
                return "неизвестно";
            }
        }

        private string GetDefaultSaveName()
        {
            if (string.IsNullOrEmpty(OriginalImagePath))
                return $"enhanced_{DateTime.Now:yyyyMMdd_HHmmss}.png";

            var fileName = Path.GetFileNameWithoutExtension(OriginalImagePath);
            var extension = Settings.TargetResolution.Name.Contains("4K") ? "png" : "jpg";
            return $"{fileName}_enhanced.{extension}";
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string propertyName = null)
        {
            if (Equals(field, value)) return false;
            field = value;
            OnPropertyChanged(propertyName);
            return true;
        }
    }
}