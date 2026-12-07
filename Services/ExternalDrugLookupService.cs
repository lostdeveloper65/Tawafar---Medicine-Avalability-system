using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Tawafar_v1.Services;

/// <summary>
/// Queries OpenFDA's NDC endpoint for drug metadata and returns deduplicated autofill matches.
/// </summary>
public sealed partial class ExternalDrugLookupService(
    IHttpClientFactory httpClientFactory,
    ILogger<ExternalDrugLookupService> logger) : IExternalDrugLookupService
{
    public const string HttpClientName = "OpenFdaClient";
    private const int MaxMatches = 8;
    private const int ApiFetchLimit = 40;

    private static readonly (string TawafarCategory, string[] Keywords)[] CategoryKeywords =
    [
        ("Antibiotics", [
            "antibiotic", "antibacterial", "penicillin", "cephalosporin", "macrolide",
            "fluoroquinolone", "quinolone", "tetracycline", "aminoglycoside", "carbapenem",
            "sulfonamide", "lincosamide", "amoxicillin", "clavulan", "azithromycin",
            "ciprofloxacin", "levofloxacin", "cefixime", "ceftriaxone", "cefuroxime",
            "doxycycline", "metronidazole", "clarithromycin", "clindamycin", "erythromycin"
        ]),
        ("Pain & Fever", [
            "analgesic", "nsaid", "nonsteroidal anti-inflammatory", "cyclooxygenase",
            "opioid", "acetaminophen", "paracetamol", "ibuprofen", "diclofenac",
            "naproxen", "ketoprofen", "tramadol", "aspirin", "celecoxib", "meloxicam",
            "ketorolac", "indomethacin", "migraine", "triptan", "antipyretic"
        ]),
        ("Respiratory & Allergy", [
            "bronchodilator", "beta-2 adrenergic", "antihistamine", "histamine-1",
            "leukotriene", "antitussive", "decongestant", "mucolytic", "expectorant",
            "salbutamol", "albuterol", "budesonide", "fluticasone", "montelukast",
            "cetirizine", "levocetirizine", "loratadine", "desloratadine", "fexofenadine",
            "chlorpheniramine", "pseudoephedrine", "ipratropium", "asthma", "inhaler"
        ]),
        ("Digestive & Vitamins", [
            "proton pump inhibitor", "h2-receptor", "histamine-2", "antacid",
            "antidiarrheal", "laxative", "antiemetic", "vitamin", "mineral", "probiotic",
            "omeprazole", "esomeprazole", "pantoprazole", "lansoprazole", "rabeprazole",
            "famotidine", "loperamide", "domperidone", "ondansetron", "metoclopramide",
            "ascorbic", "cholecalciferol", "ergocalciferol", "cyanocobalamin", "folic acid"
        ]),
        ("Chronic Care", [
            "antihypertensive", "beta-adrenergic blocker", "beta blocker", "ace inhibitor",
            "angiotensin", "calcium channel blocker", "diuretic", "statin", "hmg-coa",
            "antidiabetic", "biguanide", "insulin", "sulfonylurea", "dpp-4", "sglt2",
            "glp-1", "thyroid", "anticoagulant", "antiplatelet", "antiepileptic",
            "anticonvulsant", "antidepressant", "antipsychotic", "metformin", "bisoprolol",
            "amlodipine", "atorvastatin", "rosuvastatin", "simvastatin", "losartan",
            "valsartan", "levothyroxine", "pregabalin", "gabapentin", "glimepiride",
            "sitagliptin", "empagliflozin", "clopidogrel", "warfarin", "apixaban"
        ])
    ];

    private readonly IHttpClientFactory _httpClientFactory = httpClientFactory;
    private readonly ILogger<ExternalDrugLookupService> _logger = logger;

    public async Task<ExternalDrugLookupResult> SearchAsync(
        string? query,
        CancellationToken cancellationToken = default)
    {
        var trimmedQuery = query?.Trim() ?? string.Empty;
        if (trimmedQuery.Length < 2)
        {
            return new ExternalDrugLookupResult(
                false,
                "Please enter at least 2 characters (brand or generic name) to search OpenFDA.",
                []);
        }

        if (trimmedQuery.Length > 100)
        {
            trimmedQuery = trimmedQuery[..100];
        }

        var tokens = TokenRegex().Matches(trimmedQuery)
            .Select(m => m.Value)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(6)
            .ToList();

        if (tokens.Count == 0)
        {
            return new ExternalDrugLookupResult(
                false,
                "OpenFDA supports English brand or generic drug names (letters and numbers).",
                []);
        }

        var nameTokens = tokens
            .Where(t => !StrengthTokenRegex().IsMatch(t))
            .Take(4)
            .ToList();

        if (nameTokens.Count == 0)
        {
            nameTokens = tokens.Take(4).ToList();
        }

        var searchExpression = BuildSearchExpression(nameTokens);
        var requestUri = $"drug/ndc.json?search={Uri.EscapeDataString(searchExpression)}&limit={ApiFetchLimit}";

        try
        {
            var client = _httpClientFactory.CreateClient(HttpClientName);
            using var response = await client.GetAsync(requestUri, cancellationToken);

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return new ExternalDrugLookupResult(
                    true,
                    $"No matching drugs were found in OpenFDA for \"{trimmedQuery}\". You can still enter the medicine details manually.",
                    []);
            }

            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                return new ExternalDrugLookupResult(
                    false,
                    "OpenFDA rate limit was reached. Please wait a moment and try again, or enter the details manually.",
                    []);
            }

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "OpenFDA returned HTTP {StatusCode} for query '{Query}'.",
                    (int)response.StatusCode,
                    trimmedQuery);

                return new ExternalDrugLookupResult(
                    false,
                    $"OpenFDA returned an unexpected status ({(int)response.StatusCode}). You can still enter the medicine details manually.",
                    []);
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);

            if (!document.RootElement.TryGetProperty("results", out var resultsElement)
                || resultsElement.ValueKind != JsonValueKind.Array)
            {
                return new ExternalDrugLookupResult(
                    true,
                    $"No matching drugs were found in OpenFDA for \"{trimmedQuery}\".",
                    []);
            }

            var candidates = new List<(ExternalDrugMatch Match, int Score)>();
            foreach (var item in resultsElement.EnumerateArray())
            {
                var parsed = ParseMatch(item);
                if (parsed is null)
                {
                    continue;
                }

                var score = ScoreMatch(parsed, tokens);
                candidates.Add((parsed, score));
            }

            var deduplicated = DeduplicateTopMatches(candidates);
            if (deduplicated.Count == 0)
            {
                return new ExternalDrugLookupResult(
                    true,
                    $"No usable drug matches were found in OpenFDA for \"{trimmedQuery}\".",
                    []);
            }

            return new ExternalDrugLookupResult(
                true,
                $"Found {deduplicated.Count} match(es) from OpenFDA.",
                deduplicated);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning("OpenFDA lookup timed out for query '{Query}'.", trimmedQuery);
            return new ExternalDrugLookupResult(
                false,
                "OpenFDA lookup timed out after 5 seconds. You can still enter the medicine details manually.",
                []);
        }
        catch (OperationCanceledException)
        {
            return new ExternalDrugLookupResult(
                false,
                "Drug lookup was cancelled.",
                []);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "OpenFDA lookup failed due to network error for query '{Query}'.", trimmedQuery);
            return new ExternalDrugLookupResult(
                false,
                "Could not reach OpenFDA right now (offline or network unavailable). You can still enter the medicine details manually.",
                []);
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Failed to parse OpenFDA JSON response for query '{Query}'.", trimmedQuery);
            return new ExternalDrugLookupResult(
                false,
                "Received an unreadable response from OpenFDA. You can still enter the medicine details manually.",
                []);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Unexpected error during OpenFDA lookup for query '{Query}'.", trimmedQuery);
            return new ExternalDrugLookupResult(
                false,
                "External drug lookup is temporarily unavailable. You can still enter the medicine details manually.",
                []);
        }
    }

    private static string BuildSearchExpression(IReadOnlyList<string> nameTokens)
    {
        if (nameTokens.Count == 1)
        {
            var token = nameTokens[0];
            return $"brand_name:{token}* OR generic_name:{token}*";
        }

        var brandClause = string.Join(" AND ", nameTokens.Select(t => $"brand_name:{t}*"));
        var genericClause = string.Join(" AND ", nameTokens.Select(t => $"generic_name:{t}*"));
        return $"({brandClause}) OR ({genericClause})";
    }

    private static ExternalDrugMatch? ParseMatch(JsonElement item)
    {
        if (item.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var rawBrand = ReadString(item, "brand_name")
            ?? ReadString(item, "brand_name_base")
            ?? ReadFirstOpenFdaString(item, "brand_name");

        var ingredientNames = new List<string>();
        var ingredientStrengths = new List<string>();

        if (item.TryGetProperty("active_ingredients", out var ingredientsEl)
            && ingredientsEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var ingredient in ingredientsEl.EnumerateArray())
            {
                if (ingredient.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                var ingName = ReadString(ingredient, "name");
                if (!string.IsNullOrWhiteSpace(ingName))
                {
                    ingredientNames.Add(FormatDrugName(ingName));
                }

                var ingStrength = ReadString(ingredient, "strength");
                if (!string.IsNullOrWhiteSpace(ingStrength))
                {
                    ingredientStrengths.Add(CleanStrength(ingStrength));
                }
            }
        }

        var rawGeneric = ReadString(item, "generic_name")
            ?? ReadFirstOpenFdaString(item, "generic_name");

        var brandName = FormatDrugName(rawBrand ?? rawGeneric ?? string.Join(" / ", ingredientNames));
        var genericName = FormatDrugName(
            !string.IsNullOrWhiteSpace(rawGeneric)
                ? rawGeneric
                : ingredientNames.Count > 0
                    ? string.Join(" / ", ingredientNames)
                    : brandName);

        if (string.IsNullOrWhiteSpace(brandName) && string.IsNullOrWhiteSpace(genericName))
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(brandName))
        {
            brandName = genericName;
        }

        if (string.IsNullOrWhiteSpace(genericName))
        {
            genericName = brandName;
        }

        var strength = Truncate(string.Join(" / ", ingredientStrengths.Where(s => !string.IsNullOrWhiteSpace(s))), 80);
        var dosageForm = Truncate(FormatDosageForm(ReadString(item, "dosage_form")), 80);

        var pharmClasses = ReadStringList(item, "pharm_class");
        if (pharmClasses.Count == 0 && item.TryGetProperty("openfda", out var openFdaEl) && openFdaEl.ValueKind == JsonValueKind.Object)
        {
            pharmClasses.AddRange(ReadStringList(openFdaEl, "pharm_class_epc"));
            if (pharmClasses.Count == 0)
            {
                pharmClasses.AddRange(ReadStringList(openFdaEl, "pharm_class_moa"));
            }
        }

        var productType = ReadString(item, "product_type");
        var deaSchedule = ReadString(item, "dea_schedule");
        var packageSizeHint = ExtractPackageSizeHint(item);

        var (categoryHint, suggestedCategory) = DeriveCategoryHint(
            pharmClasses,
            genericName,
            brandName,
            productType);

        var suggestedRegClass = DeriveRegulatoryHint(deaSchedule, productType);

        return new ExternalDrugMatch(
            BrandName: Truncate(brandName, 200),
            GenericName: Truncate(genericName, 200),
            Strength: strength,
            DosageForm: dosageForm,
            CategoryHint: categoryHint,
            SuggestedCategory: suggestedCategory,
            PackageSizeHint: packageSizeHint,
            SuggestedRegulatoryClass: suggestedRegClass,
            DeaSchedule: string.IsNullOrWhiteSpace(deaSchedule) ? null : deaSchedule.Trim().ToUpperInvariant());
    }

    private static IReadOnlyList<ExternalDrugMatch> DeduplicateTopMatches(
        List<(ExternalDrugMatch Match, int Score)> candidates)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var results = new List<ExternalDrugMatch>(MaxMatches);

        foreach (var candidate in candidates
            .OrderByDescending(c => c.Score)
            .ThenBy(c => c.Match.BrandName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(c => c.Match.Strength, StringComparer.OrdinalIgnoreCase))
        {
            var m = candidate.Match;
            var dedupKey = $"{m.BrandName.Trim()}|{m.GenericName.Trim()}|{m.Strength.Trim()}|{m.DosageForm.Trim()}";
            if (!seen.Add(dedupKey))
            {
                continue;
            }

            results.Add(m);
            if (results.Count >= MaxMatches)
            {
                break;
            }
        }

        return results;
    }

    private static int ScoreMatch(ExternalDrugMatch match, IReadOnlyList<string> tokens)
    {
        var score = 0;

        if (!string.IsNullOrWhiteSpace(match.Strength))
        {
            score += 15;
        }
        if (!string.IsNullOrWhiteSpace(match.DosageForm))
        {
            score += 10;
        }
        if (!string.IsNullOrWhiteSpace(match.SuggestedCategory))
        {
            score += 5;
        }

        foreach (var token in tokens)
        {
            if (match.BrandName.StartsWith(token, StringComparison.OrdinalIgnoreCase))
            {
                score += 25;
            }
            else if (match.BrandName.Contains(token, StringComparison.OrdinalIgnoreCase))
            {
                score += 12;
            }

            if (match.GenericName.StartsWith(token, StringComparison.OrdinalIgnoreCase))
            {
                score += 20;
            }
            else if (match.GenericName.Contains(token, StringComparison.OrdinalIgnoreCase))
            {
                score += 10;
            }

            if (match.Strength.Contains(token, StringComparison.OrdinalIgnoreCase))
            {
                score += 18;
            }
        }

        return score;
    }

    private static (string CategoryHint, string? SuggestedCategory) DeriveCategoryHint(
        IReadOnlyList<string> pharmClasses,
        string genericName,
        string brandName,
        string? productType)
    {
        var cleanedPharmClasses = pharmClasses
            .Select(CleanPharmClassTag)
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var primaryEpc = cleanedPharmClasses.FirstOrDefault();
        var combinedSearchText = $"{string.Join(' ', cleanedPharmClasses)} {genericName} {brandName}".ToLowerInvariant();

        string? matchedTawafarCategory = null;
        foreach (var (category, keywords) in CategoryKeywords)
        {
            if (keywords.Any(kw => combinedSearchText.Contains(kw, StringComparison.Ordinal)))
            {
                matchedTawafarCategory = category;
                break;
            }
        }

        if (!string.IsNullOrWhiteSpace(matchedTawafarCategory) && !string.IsNullOrWhiteSpace(primaryEpc))
        {
            return ($"{matchedTawafarCategory} ({primaryEpc})", matchedTawafarCategory);
        }

        if (!string.IsNullOrWhiteSpace(matchedTawafarCategory))
        {
            return (matchedTawafarCategory, matchedTawafarCategory);
        }

        if (!string.IsNullOrWhiteSpace(primaryEpc))
        {
            return (primaryEpc, null);
        }

        if (!string.IsNullOrWhiteSpace(productType))
        {
            return (FormatDrugName(productType), null);
        }

        return ("General Medication", null);
    }

    private static string? DeriveRegulatoryHint(string? deaSchedule, string? productType)
    {
        if (!string.IsNullOrWhiteSpace(deaSchedule))
        {
            return "Controlled";
        }

        if (!string.IsNullOrWhiteSpace(productType))
        {
            if (productType.Contains("OTC", StringComparison.OrdinalIgnoreCase))
            {
                return "OTC";
            }

            if (productType.Contains("PRESCRIPTION", StringComparison.OrdinalIgnoreCase))
            {
                return "PrescriptionOnly";
            }
        }

        return null;
    }

    private static string? ExtractPackageSizeHint(JsonElement item)
    {
        if (!item.TryGetProperty("packaging", out var packagingEl)
            || packagingEl.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        foreach (var pkg in packagingEl.EnumerateArray())
        {
            if (pkg.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var desc = ReadString(pkg, "description") ?? ReadString(pkg, "packaging_description");
            if (string.IsNullOrWhiteSpace(desc))
            {
                continue;
            }

            // Strip NDC code suffix in parentheses, e.g., "30 TABLET in 1 BOTTLE (0093-3109-05)" -> "30 TABLET in 1 BOTTLE"
            var withoutNdc = TrailingNdcRegex().Replace(desc, string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(withoutNdc))
            {
                continue;
            }

            var firstSegment = withoutNdc.Split(" in ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault();
            var formatted = FormatDrugName(!string.IsNullOrWhiteSpace(firstSegment) ? firstSegment : withoutNdc);
            return Truncate(formatted, 80);
        }

        return null;
    }

    private static string CleanStrength(string raw)
    {
        var normalized = WhitespaceRegex().Replace(raw.Trim(), " ");
        // FDA NDC expresses per-unit tablet/capsule strength as "500 mg/1"; strip redundant "/1".
        normalized = RedundantPerUnitRegex().Replace(normalized, string.Empty).Trim();
        return normalized;
    }

    private static string FormatDosageForm(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return string.Empty;
        }

        return FormatDrugName(raw);
    }

    private static string FormatDrugName(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return string.Empty;
        }

        var collapsed = WhitespaceRegex().Replace(raw.Trim(), " ");
        var hasLower = collapsed.Any(char.IsLower);
        var hasUpper = collapsed.Any(char.IsUpper);

        if (hasUpper && !hasLower)
        {
            return CultureInfo.InvariantCulture.TextInfo.ToTitleCase(collapsed.ToLowerInvariant());
        }

        return collapsed;
    }

    private static string CleanPharmClassTag(string raw)
    {
        var cleaned = PharmClassTagRegex().Replace(raw, string.Empty);
        return WhitespaceRegex().Replace(cleaned, " ").Trim();
    }

    private static string? ReadString(JsonElement obj, string propertyName)
    {
        if (!obj.TryGetProperty(propertyName, out var el) || el.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        var value = el.GetString();
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static string? ReadFirstOpenFdaString(JsonElement item, string propertyName)
    {
        if (!item.TryGetProperty("openfda", out var openFda) || openFda.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        return ReadStringList(openFda, propertyName).FirstOrDefault();
    }

    private static List<string> ReadStringList(JsonElement obj, string propertyName)
    {
        var result = new List<string>();
        if (!obj.TryGetProperty(propertyName, out var el))
        {
            return result;
        }

        if (el.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in el.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String)
                {
                    var text = item.GetString()?.Trim();
                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        result.Add(text);
                    }
                }
            }
        }
        else if (el.ValueKind == JsonValueKind.String)
        {
            var text = el.GetString()?.Trim();
            if (!string.IsNullOrWhiteSpace(text))
            {
                result.Add(text);
            }
        }

        return result;
    }

    private static string Truncate(string value, int maxLength)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        return value.Length <= maxLength ? value : value[..maxLength];
    }

    [GeneratedRegex(@"[A-Za-z0-9]+")]
    private static partial Regex TokenRegex();

    [GeneratedRegex(@"^(?:\d+(?:\.\d+)?(?:mg|mcg|g|ml|iu|meq|%)?|mg|mcg|ml|iu)$", RegexOptions.IgnoreCase)]
    private static partial Regex StrengthTokenRegex();

    [GeneratedRegex(@"\s*/\s*1$")]
    private static partial Regex RedundantPerUnitRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();

    [GeneratedRegex(@"\s*\[[^\]]+\]")]
    private static partial Regex PharmClassTagRegex();

    [GeneratedRegex(@"\s*\([^)]*\)\s*$")]
    private static partial Regex TrailingNdcRegex();
}
