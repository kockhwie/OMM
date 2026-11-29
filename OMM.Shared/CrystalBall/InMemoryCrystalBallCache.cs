using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;

namespace OMM.Shared.CrystalBall;

public sealed class InMemoryCrystalBallCache : ICrystalBallCache, IDisposable
{
    private const long MaximumCacheBytes = 20 * 1024 * 1024;
    private const int MaximumEntryBytes = 256 * 1024;
    private readonly MemoryCache _memoryCache = new(new MemoryCacheOptions { SizeLimit = MaximumCacheBytes });

    public bool TryGet<T>(string cacheArea, string keyMaterial, out T? value) =>
        _memoryCache.TryGetValue(CreateKey(cacheArea, keyMaterial), out value);

    public void Set<T>(string cacheArea, string keyMaterial, T value, TimeSpan lifetime)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(cacheArea);
        ArgumentNullException.ThrowIfNull(keyMaterial);
        ArgumentNullException.ThrowIfNull(value);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(lifetime, TimeSpan.Zero);
        var entrySize = JsonSerializer.SerializeToUtf8Bytes(value).Length;
        if (entrySize > MaximumEntryBytes)
        {
            return;
        }

        _memoryCache.Set(
            CreateKey(cacheArea, keyMaterial),
            value,
            new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = lifetime,
                Size = Math.Max(1, entrySize)
            });
    }

    public void Remove(string cacheArea, string keyMaterial) =>
        _memoryCache.Remove(CreateKey(cacheArea, keyMaterial));

    public void Dispose() => _memoryCache.Dispose();

    private static string CreateKey(string cacheArea, string keyMaterial)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(cacheArea);
        ArgumentNullException.ThrowIfNull(keyMaterial);
        var digest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(keyMaterial)));
        return $"crystal-ball:{cacheArea}:{digest}";
    }
}