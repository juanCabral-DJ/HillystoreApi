namespace HillyStore.Application.Common.Interfaces;

public interface IImageStorageService
{
    Task<string> SaveProductImageAsync(Stream fileStream, string originalFileName, CancellationToken cancellationToken = default);
    Task DeleteProductImageAsync(string imageUrl, CancellationToken cancellationToken = default);
}
