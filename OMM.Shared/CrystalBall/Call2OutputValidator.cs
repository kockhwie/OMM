using System.Text.Json;

namespace OMM.Shared.CrystalBall;

/// <summary>
/// Strict validator for AI Call 2 (Scenario Map) output (CB-110 / CB-121).
/// Verifies enums, OMM Sector/SubSector master IDs, graph integrity,
/// opportunity/risk consistency, unverified claim dual-path rule, and source rules.
/// </summary>
public static class Call2OutputValidator
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    private static readonly HashSet<string> Directions = new(Call2AllowedValues.ImpactDirections, StringComparer.Ordinal);
    private static readonly HashSet<string> Strengths = new(Call2AllowedValues.ImpactStrengths, StringComparer.Ordinal);
    private static readonly HashSet<string> OppRisks = new(Call2AllowedValues.OpportunityOrRiskValues, StringComparer.Ordinal);
    private static readonly HashSet<string> ScenarioHorizons = new(Call2AllowedValues.ScenarioTimeHorizons, StringComparer.Ordinal);
    private static readonly HashSet<string> ImpactHorizons = new(Call1AllowedValues.TimeHorizons, StringComparer.Ordinal);
    private static readonly HashSet<string> ScenarioTypes = new(Call2AllowedValues.ScenarioTypes, StringComparer.Ordinal);
    private static readonly HashSet<string> TypeSources = new(Call2AllowedValues.ScenarioTypeSources, StringComparer.Ordinal);
    private static readonly HashSet<string> NodeTypes = new(Call2AllowedValues.NodeTypes, StringComparer.Ordinal);
    private static readonly HashSet<string> EdgeRelationships = new(Call2AllowedValues.EdgeRelationships, StringComparer.Ordinal);

    public static (Call2Output? Output, IReadOnlyList<string> Errors) ValidateAndParse(
        string? rawJson,
        Call1Output call1,
        IReadOnlyList<SectorTaxonomyItem> validSectors,
        IReadOnlySet<string>? allowedSourceUrls = null)
    {
        if (string.IsNullOrWhiteSpace(rawJson))
        {
            return (null, ["Call 2 JSON payload is empty."]);
        }

        Call2Output? parsed;
        try
        {
            parsed = JsonSerializer.Deserialize<Call2Output>(rawJson, JsonOptions);
        }
        catch (JsonException ex)
        {
            return (null, [$"Malformed Call 2 JSON: {ex.Message}"]);
        }

        if (parsed is null)
        {
            return (null, ["Call 2 JSON deserialized to null."]);
        }

        var errors = new List<string>();
        var sectorMap = validSectors.ToDictionary(s => s.SectorId);
        var subSectorMap = validSectors
            .SelectMany(s => s.SubSectors.Select(ss => (s.SectorId, SubSector: ss)))
            .ToDictionary(x => x.SubSector.SubSectorId, x => (x.SectorId, x.SubSector.SubSectorCode));

        ValidateScenario(parsed.Scenario, errors);
        ValidateGraph(parsed.TransmissionGraph, sectorMap, subSectorMap, errors);
        ValidateSectorImpacts(parsed.SectorImpacts, "sector_impacts", sectorMap, subSectorMap, errors);
        ValidateUnverifiedClaimPaths(parsed.UnverifiedClaimPaths, call1, sectorMap, subSectorMap, errors);
        ValidateSources(parsed.Sources, allowedSourceUrls, errors);

        return errors.Count == 0 ? (parsed, []) : (null, errors);
    }

    private static void ValidateScenario(Call2Scenario? scenario, List<string> errors)
    {
        if (scenario is null)
        {
            errors.Add("scenario is required.");
            return;
        }

        if (string.IsNullOrWhiteSpace(scenario.Title)) errors.Add("scenario.title is required.");
        if (string.IsNullOrWhiteSpace(scenario.BaseCase)) errors.Add("scenario.base_case is required.");
        if (!ScenarioHorizons.Contains(scenario.TimeHorizon ?? string.Empty))
            errors.Add($"Invalid scenario.time_horizon '{scenario.TimeHorizon}'.");
        if (!Directions.Contains(scenario.OverallMarketImpact ?? string.Empty))
            errors.Add($"Invalid scenario.overall_market_impact '{scenario.OverallMarketImpact}'.");
        if (!Strengths.Contains(scenario.AnalysisConfidence ?? string.Empty))
            errors.Add($"Invalid scenario.analysis_confidence '{scenario.AnalysisConfidence}'.");
        if (!string.IsNullOrWhiteSpace(scenario.ScenarioType) && !ScenarioTypes.Contains(scenario.ScenarioType))
            errors.Add($"Invalid scenario.scenario_type '{scenario.ScenarioType}'.");
        if (!TypeSources.Contains(scenario.ScenarioTypeSource ?? string.Empty))
            errors.Add($"Invalid scenario.scenario_type_source '{scenario.ScenarioTypeSource}'.");
        if (scenario.ScenarioTypeConfidence is decimal c && (c < 0m || c > 1m))
            errors.Add($"scenario.scenario_type_confidence {c} must be between 0.00 and 1.00.");
    }

    private static void ValidateGraph(
        Call2TransmissionGraph? graph,
        Dictionary<int, SectorTaxonomyItem> sectorMap,
        Dictionary<int, (int SectorId, string SubSectorCode)> subSectorMap,
        List<string> errors)
    {
        if (graph is null)
        {
            errors.Add("transmission_graph is required.");
            return;
        }

        if (graph.Nodes is null || graph.Edges is null)
        {
            errors.Add("transmission_graph.nodes and transmission_graph.edges are required.");
            return;
        }

        var nodeIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var node in graph.Nodes)
        {
            if (string.IsNullOrWhiteSpace(node.NodeId))
            {
                errors.Add("Graph node_id cannot be empty.");
                continue;
            }

            nodeIds.Add(node.NodeId);

            if (!NodeTypes.Contains(node.NodeType ?? string.Empty))
                errors.Add($"Invalid graph node_type '{node.NodeType}'.");

            if (node.NodeType is "SECTOR" or "SUBSECTOR")
            {
                if (node.OmmSectorId is null || !sectorMap.ContainsKey(node.OmmSectorId.Value))
                    errors.Add($"Graph node '{node.NodeId}' references unknown omm_sector_id '{node.OmmSectorId}'.");
            }

            if (node.NodeType == "SUBSECTOR")
            {
                if (node.OmmSubsectorId is null || !subSectorMap.ContainsKey(node.OmmSubsectorId.Value))
                    errors.Add($"Graph node '{node.NodeId}' references unknown omm_subsector_id '{node.OmmSubsectorId}'.");
            }
        }

        foreach (var edge in graph.Edges)
        {
            if (!nodeIds.Contains(edge.FromNodeId))
                errors.Add($"Graph edge from_node_id '{edge.FromNodeId}' does not exist in nodes.");
            if (!nodeIds.Contains(edge.ToNodeId))
                errors.Add($"Graph edge to_node_id '{edge.ToNodeId}' does not exist in nodes.");
            if (!EdgeRelationships.Contains(edge.Relationship ?? string.Empty))
                errors.Add($"Invalid graph edge relationship '{edge.Relationship}'.");
            if (!Directions.Contains(edge.ImpactDirection ?? string.Empty))
                errors.Add($"Invalid graph edge impact_direction '{edge.ImpactDirection}'.");
            if (!Strengths.Contains(edge.ImpactStrength ?? string.Empty))
                errors.Add($"Invalid graph edge impact_strength '{edge.ImpactStrength}'.");
        }
    }

    private static void ValidateSectorImpacts(
        IReadOnlyList<Call2SectorImpact>? impacts,
        string path,
        Dictionary<int, SectorTaxonomyItem> sectorMap,
        Dictionary<int, (int SectorId, string SubSectorCode)> subSectorMap,
        List<string> errors)
    {
        if (impacts is null)
        {
            errors.Add($"{path} must be an array.");
            return;
        }

        for (var i = 0; i < impacts.Count; i++)
        {
            var item = impacts[i];
            if (!sectorMap.ContainsKey(item.OmmSectorId))
                errors.Add($"{path}[{i}].omm_sector_id {item.OmmSectorId} does not exist in OMM Sector master data.");

            if (item.OmmSubsectorId is int subId)
            {
                if (!subSectorMap.TryGetValue(subId, out var subInfo))
                    errors.Add($"{path}[{i}].omm_subsector_id {subId} does not exist in OMM SubSector master data.");
                else if (subInfo.SectorId != item.OmmSectorId)
                    errors.Add($"{path}[{i}].omm_subsector_id {subId} does not belong to omm_sector_id {item.OmmSectorId}.");
            }

            if (!Directions.Contains(item.ImpactDirection ?? string.Empty))
                errors.Add($"{path}[{i}].impact_direction '{item.ImpactDirection}' is invalid.");
            if (!Strengths.Contains(item.ImpactStrength ?? string.Empty))
                errors.Add($"{path}[{i}].impact_strength '{item.ImpactStrength}' is invalid.");
            if (!OppRisks.Contains(item.OpportunityOrRisk ?? string.Empty))
                errors.Add($"{path}[{i}].opportunity_or_risk '{item.OpportunityOrRisk}' is invalid.");
            if (!ImpactHorizons.Contains(item.TimeHorizon ?? string.Empty))
                errors.Add($"{path}[{i}].time_horizon '{item.TimeHorizon}' is invalid.");

            if (!IsOpportunityRiskConsistent(item.ImpactDirection, item.OpportunityOrRisk))
                errors.Add($"{path}[{i}].opportunity_or_risk '{item.OpportunityOrRisk}' is inconsistent with impact_direction '{item.ImpactDirection}'.");
        }
    }

    private static void ValidateUnverifiedClaimPaths(
        Call2UnverifiedClaimPaths? paths,
        Call1Output call1,
        Dictionary<int, SectorTaxonomyItem> sectorMap,
        Dictionary<int, (int SectorId, string SubSectorCode)> subSectorMap,
        List<string> errors)
    {
        var requiresDualPath =
            call1.ClaimStatus is "UNVERIFIED" or "UNCERTAIN" ||
            call1.TimeFraming.EventStatus == "RUMOUR";

        if (requiresDualPath && paths is null)
        {
            errors.Add("unverified_claim_paths is required for UNVERIFIED, UNCERTAIN, or RUMOUR claims.");
            return;
        }

        if (!requiresDualPath && paths is not null)
        {
            errors.Add("unverified_claim_paths must be null when claim_status is not UNVERIFIED/UNCERTAIN and event_status is not RUMOUR.");
            return;
        }

        if (paths is not null)
        {
            if (paths.IfClaimIsTrue is null || paths.IfClaimIsFalseButBelieved is null)
            {
                errors.Add("Both if_claim_is_true and if_claim_is_false_but_believed are required.");
                return;
            }

            ValidateSectorImpacts(paths.IfClaimIsTrue.SectorImpacts, "unverified_claim_paths.if_claim_is_true.sector_impacts", sectorMap, subSectorMap, errors);
            ValidateSectorImpacts(paths.IfClaimIsFalseButBelieved.SectorImpacts, "unverified_claim_paths.if_claim_is_false_but_believed.sector_impacts", sectorMap, subSectorMap, errors);
        }
    }

    private static void ValidateSources(
        IReadOnlyList<Call2SourceItem>? sources,
        IReadOnlySet<string>? allowedSourceUrls,
        List<string> errors)
    {
        if (sources is null)
        {
            errors.Add("sources must be an array.");
            return;
        }

        if (allowedSourceUrls is null || allowedSourceUrls.Count == 0)
        {
            if (sources.Any(s => !string.IsNullOrWhiteSpace(s.Url)))
            {
                errors.Add("AI-generated source URLs are forbidden when no external sources were retrieved.");
            }
            return;
        }

        foreach (var source in sources)
        {
            if (!string.IsNullOrWhiteSpace(source.Url) && !allowedSourceUrls.Contains(source.Url.Trim()))
            {
                errors.Add($"Source URL '{source.Url}' was not in OMM-retrieved sources.");
            }
        }
    }

    private static bool IsOpportunityRiskConsistent(string? direction, string? oppRisk) =>
        (direction, oppRisk) switch
        {
            ("POSITIVE", "RISK") => false,
            ("NEGATIVE", "OPPORTUNITY") => false,
            ("INSUFFICIENT_INFORMATION", "OPPORTUNITY" or "RISK") => false,
            _ => true
        };
}
