namespace OMM.Shared.CrystalBall;

public interface ICrystalBallCache
{
    bool TryGet<T>(string cacheArea, string keyMaterial, out T? value);
    void Set<T>(string cacheArea, string keyMaterial, T value, TimeSpan lifetime);
    void Remove(string cacheArea, string keyMaterial);
}