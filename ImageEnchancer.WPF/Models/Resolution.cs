namespace ImageEnchancer.WPF.Models
{
    public class Resolution
    {
        public string Name { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public bool IsLandscape => Width >= Height;

        public override string ToString() => Name;

        public static readonly Resolution[] StandardResolutions = new[]
        {
            new Resolution { Name = "HD (720p) • Ландшафт", Width = 1280, Height = 720 },
            new Resolution { Name = "HD (720p) • Портрет", Width = 720, Height = 1280 },

            new Resolution { Name = "Full HD (1080p) • Ландшафт", Width = 1920, Height = 1080 },
            new Resolution { Name = "Full HD (1080p) • Портрет", Width = 1080, Height = 1920 },

            new Resolution { Name = "2K (QHD) • Ландшафт", Width = 2560, Height = 1440 },
            new Resolution { Name = "2K (QHD) • Портрет", Width = 1440, Height = 2560 },

            new Resolution { Name = "4K UHD • Ландшафт", Width = 3840, Height = 2160 },
            new Resolution { Name = "4K UHD • Портрет", Width = 2160, Height = 3840 },

            new Resolution { Name = "Square (1:1)", Width = 2048, Height = 2048 },
            new Resolution { Name = "Custom", Width = 0, Height = 0 }
        };
    }
}