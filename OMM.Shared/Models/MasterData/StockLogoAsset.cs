namespace OMM.Shared.Models.MasterData;

public sealed class StockLogoAsset
{
    public const int MaximumImageBytes = 512 * 1024;

    public static string? DetectContentType(ReadOnlySpan<byte> imageData)
    {
        ReadOnlySpan<byte> pngSignature = [137, 80, 78, 71, 13, 10, 26, 10];
        if (imageData.StartsWith(pngSignature))
        {
            return "image/png";
        }

        return imageData.Length >= 3
            && imageData[0] == 0xFF
            && imageData[1] == 0xD8
            && imageData[2] == 0xFF
                ? "image/jpeg"
                : null;
    }

    public int StockId { get; set; }
    public required byte[] ImageData { get; set; }
    public required string ContentType { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}