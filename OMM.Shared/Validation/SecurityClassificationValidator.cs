namespace OMM.Shared.Validation;

/// <summary>
/// Validates country and parent ownership for a security's sector classification.
/// Callers resolve the referenced records and pass their IDs/ownership here so the
/// same rule can be used by Admin forms, imports, and future API entry points.
/// </summary>
public static class SecurityClassificationValidator
{
    public static string? Validate(
        int marketCountryId,
        int? sectorId,
        int? sectorCountryId,
        int? subSectorId,
        int? subSectorSectorId)
    {
        if (marketCountryId <= 0)
        {
            return "Select a valid market before assigning a sector classification.";
        }

        if (sectorId.HasValue && (!sectorCountryId.HasValue || sectorCountryId.Value != marketCountryId))
        {
            return "The selected sector must belong to the same country as the security's market.";
        }

        if (subSectorId.HasValue && (!sectorId.HasValue || subSectorSectorId != sectorId))
        {
            return "The selected sub-sector must belong to the selected sector.";
        }

        return null;
    }
}
