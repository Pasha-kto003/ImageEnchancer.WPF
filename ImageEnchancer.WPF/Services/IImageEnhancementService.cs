using System.Threading;
using System.Threading.Tasks;

namespace ImageEnchancer.WPF.Services
{
    public interface IImageEnhancementService
    {
        Task<byte[]> EnhanceImageAsync(
            byte[] imageData,
            Models.EnhancementSettings settings,
            IProgress<double> progress = null,
            CancellationToken cancellationToken = default);

        Task<byte[]> LoadPreviewAsync(byte[] imageData, int maxWidth, int maxHeight);

        Task<long> EstimateFileSizeAsync(byte[] imageData, Models.EnhancementSettings settings);
    }
}