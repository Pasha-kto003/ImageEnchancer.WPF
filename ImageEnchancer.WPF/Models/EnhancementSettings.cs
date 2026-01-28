using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace ImageEnchancer.WPF.Models
{
    public class EnhancementSettings : INotifyPropertyChanged
    {
        private Resolution _targetResolution;
        private InterpolationMode _interpolationMode;
        private bool _enableBrightness;
        private bool _enableContrast;
        private float _brightnessAmount;
        private float _contrastAmount;
        private OutputFormat _outputFormat = OutputFormat.Png;
        private int _jpegQuality = 90;

        public Resolution TargetResolution
        {
            get => _targetResolution;
            set => SetProperty(ref _targetResolution, value);
        }

        public InterpolationMode InterpolationMode
        {
            get => _interpolationMode;
            set => SetProperty(ref _interpolationMode, value);
        }

        public bool EnableBrightness
        {
            get => _enableBrightness;
            set => SetProperty(ref _enableBrightness, value);
        }

        public bool EnableContrast
        {
            get => _enableContrast;
            set => SetProperty(ref _enableContrast, value);
        }

        public float BrightnessAmount
        {
            get => _brightnessAmount;
            set => SetProperty(ref _brightnessAmount, value);
        }

        public float ContrastAmount
        {
            get => _contrastAmount;
            set => SetProperty(ref _contrastAmount, value);
        }

        public OutputFormat OutputFormat
        {
            get => _outputFormat;
            set => SetProperty(ref _outputFormat, value);
        }

        public int JpegQuality
        {
            get => _jpegQuality;
            set
            {
                value = Math.Clamp(value, 10, 100);
                SetProperty(ref _jpegQuality, value);
            }
        }

        public EnhancementSettings()
        {
            TargetResolution = Resolution.StandardResolutions.FirstOrDefault(r => r.Name.Contains("2K") && r.IsLandscape)
                ?? Resolution.StandardResolutions[0];

            InterpolationMode = InterpolationMode.Lanczos;
            EnableBrightness = false;
            EnableContrast = true;
            BrightnessAmount = 0.0f;
            ContrastAmount = 15.0f;
            OutputFormat = OutputFormat.Png;
            JpegQuality = 90;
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

    public enum InterpolationMode
    {
        Bicubic,
        Lanczos,
        NearestNeighbor,
        Box
    }
}