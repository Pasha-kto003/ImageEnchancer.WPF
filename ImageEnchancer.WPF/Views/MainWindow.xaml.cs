using ImageEnchancer.WPF.Converters;
using ImageEnchancer.WPF.ViewModels;
using ImageEnhancer.Services;
using System;
using System.IO;
using System.Windows;
using System.Windows.Input;

namespace ImageEnchancer.WPF.Views
{
    /// <summary>
    /// Логика взаимодействия для MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        private readonly MainViewModel _viewModel;

        public MainWindow()
        {
            InitializeComponent();
            Resources.Add("local", new InverseBooleanToVisibilityConverter());
            var enhancementService = new ImageSharpEnhancementService();
            _viewModel = new MainViewModel(enhancementService);
            DataContext = _viewModel;
        }

        private void Window_Drop(object sender, DragEventArgs e)
        {
            try
            {
                if (e.Data.GetDataPresent(DataFormats.FileDrop))
                {
                    e.Handled = true;
                    _viewModel.IsDragOver = false;

                    var files = (string[])e.Data.GetData(DataFormats.FileDrop);
                    if (files.Length > 0)
                    {
                        var extension = Path.GetExtension(files[0])?.ToLowerInvariant();
                        if (extension != null && IsImageExtension(extension))
                        {
                            _viewModel.LoadImageFromPath(files[0]);
                        }
                        else
                        {
                            MessageBox.Show("Поддерживаются только изображения: JPG, JPEG, PNG, BMP, GIF",
                                "Неподдерживаемый формат",
                                MessageBoxButton.OK,
                                MessageBoxImage.Warning);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка при перетаскивании файла: {ex.Message}",
                    "Ошибка",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        private void Window_DragOver(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                var files = (string[])e.Data.GetData(DataFormats.FileDrop);
                if (files.Length > 0 && IsImageExtension(Path.GetExtension(files[0])?.ToLowerInvariant() ?? ""))
                {
                    e.Effects = DragDropEffects.Copy;
                }
                else
                {
                    e.Effects = DragDropEffects.None;
                }
                e.Handled = true;
            }
            else
            {
                e.Effects = DragDropEffects.None;
                e.Handled = true;
            }
        }

        private void Window_DragEnter(object sender, DragEventArgs e)
        {
            _viewModel.IsDragOver = true;
            e.Handled = true;
        }

        private void Window_DragLeave(object sender, DragEventArgs e)
        {
            _viewModel.IsDragOver = false;
            e.Handled = true;
        }

        private bool IsImageExtension(string extension)
        {
            return extension == ".jpg" ||
                   extension == ".jpeg" ||
                   extension == ".png" ||
                   extension == ".bmp" ||
                   extension == ".gif";
        }
    }
}