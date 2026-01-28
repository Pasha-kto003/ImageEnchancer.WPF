using ImageEnchancer.WPF.Models;
using ImageEnchancer.WPF.Services;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using SixLabors.ImageSharp.Processing.Processors.Transforms;
using System.IO;

namespace ImageEnhancer.Services
{
    public class ImageSharpEnhancementService : IImageEnhancementService
    {
        public async Task<byte[]> EnhanceImageAsync(
            byte[] imageData,
            EnhancementSettings settings,
            IProgress<double> progress = null,
            CancellationToken cancellationToken = default)
        {
            try
            {
                progress?.Report(10);
                using var msInput = new MemoryStream(imageData);
                using var image = await Image.LoadAsync<Rgb24>(msInput, cancellationToken);
                var originalWidth = image.Width;
                var originalHeight = image.Height;
                var isOriginalLandscape = originalWidth >= originalHeight;
                int newWidth = originalWidth;
                int newHeight = originalHeight;
                progress?.Report(25);

                if (settings.EnableBrightness && settings.BrightnessAmount != 0)
                {
                    float brightness = Math.Clamp(settings.BrightnessAmount / 100f, -1f, 1f);
                    image.Mutate(ctx => ctx.Brightness(brightness));
                }

                progress?.Report(40);

                if (settings.EnableContrast && settings.ContrastAmount != 0)
                {
                    float contrast = Math.Clamp(settings.ContrastAmount / 100f, -1f, 1f);
                    image.Mutate(ctx => ctx.Contrast(contrast));
                }
                progress?.Report(60);

                if (settings.TargetResolution.Width > 0 && settings.TargetResolution.Height > 0)
                {
                    var targetWidth = settings.TargetResolution.Width;
                    var targetHeight = settings.TargetResolution.Height;
                    var isTargetLandscape = targetWidth >= targetHeight;

                    bool needsUpscale =
                        (isOriginalLandscape && originalWidth < targetWidth) ||
                        (!isOriginalLandscape && originalHeight < targetHeight);

                    if (needsUpscale)
                    {
                        if (isOriginalLandscape)
                        {
                            float ratio = (float)targetWidth / originalWidth;
                            newWidth = targetWidth;
                            newHeight = (int)(originalHeight * ratio);
                        }
                        else
                        {
                            float ratio = (float)targetHeight / originalHeight;
                            newHeight = targetHeight;
                            newWidth = (int)(originalWidth * ratio);
                        }
                    }
                    else
                    {
                        newWidth = originalWidth;
                        newHeight = originalHeight;
                    }

                    image.Mutate(ctx => ctx.Resize(
                        newWidth,
                        newHeight,
                        GetResampler(settings.InterpolationMode)
                    ));
                }

                progress?.Report(90);

                using var msOutput = new MemoryStream();
                var encoder = GetEncoder(settings.OutputFormat, settings.JpegQuality);
                await image.SaveAsync(msOutput, encoder, cancellationToken);
                var resultBytes = msOutput.ToArray();
                progress?.Report(100);

                var upscaleFactor = Math.Round((double)newWidth / originalWidth, 2);
                System.Diagnostics.Debug.WriteLine(
                    $"Апскейлинг: {originalWidth}×{originalHeight} → {newWidth}×{newHeight} (×{upscaleFactor}), " +
                    $"формат: {settings.OutputFormat}, качество: {settings.JpegQuality}, вес: {resultBytes.Length / 1024:N0} КБ"
                );

                return resultBytes;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"Ошибка обработки изображения: {ex.Message}", ex);
            }
        }

        public async Task<byte[]> LoadPreviewAsync(byte[] imageData, int maxWidth, int maxHeight)
        {
            using var msInput = new MemoryStream(imageData);
            using var image = await Image.LoadAsync<Rgb24>(msInput);

            image.Mutate(ctx => ctx.Resize(new ResizeOptions
            {
                Size = new SixLabors.ImageSharp.Size(maxWidth, maxHeight),
                Mode = ResizeMode.Max,
                Sampler = new BicubicResampler()
            }));

            using var msOutput = new MemoryStream();
            await image.SaveAsPngAsync(msOutput);
            return msOutput.ToArray();
        }

        public async Task<long> EstimateFileSizeAsync(byte[] imageData, EnhancementSettings settings)
        {
            var previewBytes = await EnhanceImageAsync(imageData, settings, null, CancellationToken.None);
            return previewBytes.Length;
        }

        private IResampler GetResampler(InterpolationMode mode)
        {
            return mode switch
            {
                InterpolationMode.Bicubic => new BicubicResampler(),
                InterpolationMode.Lanczos => new LanczosResampler(8),
                InterpolationMode.NearestNeighbor => new NearestNeighborResampler(),
                InterpolationMode.Box => new BoxResampler(),
                _ => new LanczosResampler(8)
            };
        }

        private IImageEncoder GetEncoder(OutputFormat format, int jpegQuality = 90)
        {
            return format switch
            {
                OutputFormat.Jpeg => new JpegEncoder
                {
                    Quality = jpegQuality
                },
                OutputFormat.Png => new PngEncoder
                {
                    CompressionLevel = PngCompressionLevel.BestSpeed
                },
                _ => new PngEncoder()
            };
        }
    }
}