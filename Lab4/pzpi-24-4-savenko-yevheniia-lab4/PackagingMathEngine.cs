namespace SmartPackCheck.IoTClient;

public sealed record OrderItemWeightInput(
    string Barcode,
    string ProductName,
    double ReferenceWeightGrams,
    double ToleranceGrams,
    int Quantity
);

public sealed record PackageCalculationResult(
    string OrderCode,
    string StationCode,
    double StabilizedRawWeightGrams,
    double CalibratedActualWeightGrams,
    double ExpectedWeightGrams,
    double AllowedToleranceGrams,
    double AbsoluteErrorGrams,
    double RelativeErrorPercent,
    double ZScoreDeviation,
    bool IsWeightStable,
    bool IsWithinTolerance,
    string Status,
    string UnitLabel,
    double DisplayActualWeight,
    double DisplayExpectedWeight,
    double DisplayTolerance,
    double DisplayError,
    string SummaryMessage
);

public static class PackagingMathEngine
{
    private const double BaseScaleToleranceGrams = 2.0;
    private const double GramsToOunces = 0.03527396195;

    public static (double FilteredGrams, bool IsStable) StabilizeScaleReadings(
        IReadOnlyList<double> rawSamplesGrams,
        double calibrationFactor,
        double stabilityThresholdGrams)
    {
        if (rawSamplesGrams is null || rawSamplesGrams.Count == 0)
            throw new ArgumentException("Raw samples list cannot be empty.", nameof(rawSamplesGrams));
        if (calibrationFactor <= 0)
            throw new ArgumentException("Calibration factor must be greater than zero.", nameof(calibrationFactor));

        var calibrated = rawSamplesGrams
            .Select(s => Math.Max(0.0, s) * calibrationFactor)
            .ToArray();

        var sorted = calibrated.OrderBy(x => x).ToArray();
        double median = sorted.Length % 2 == 1
            ? sorted[sorted.Length / 2]
            : (sorted[sorted.Length / 2 - 1] + sorted[sorted.Length / 2]) / 2.0;

        double outlierWindow = Math.Max(stabilityThresholdGrams * 3.0, 1.5);
        var inliers = calibrated.Where(x => Math.Abs(x - median) <= outlierWindow).ToArray();
        if (inliers.Length == 0)
        {
            inliers = calibrated;
        }

        double meanGrams = inliers.Average();
        double spreadGrams = inliers.Max() - inliers.Min();
        bool isStable = spreadGrams <= stabilityThresholdGrams;

        return (Math.Round(meanGrams, 3), isStable);
    }

    public static PackageCalculationResult EvaluatePackage(
        string orderCode,
        double tareWeightGrams,
        IReadOnlyList<OrderItemWeightInput> items,
        IReadOnlyList<double> rawSamplesGrams,
        DeviceSettings settings)
    {
        if (string.IsNullOrWhiteSpace(orderCode))
            throw new ArgumentException("OrderCode is required.", nameof(orderCode));
        if (tareWeightGrams < 0)
            throw new ArgumentException("Tare weight cannot be negative.", nameof(tareWeightGrams));

        var (calibratedActualGrams, isStable) = StabilizeScaleReadings(
            rawSamplesGrams,
            settings.CalibrationFactor,
            settings.StabilityThresholdGrams);

        double itemsWeightGrams = items.Sum(i => Math.Max(0, i.Quantity) * Math.Max(0.0, i.ReferenceWeightGrams));
        double expectedGrams = tareWeightGrams + itemsWeightGrams;

        double itemsToleranceGrams = items.Sum(i => Math.Max(0, i.Quantity) * Math.Max(0.0, i.ToleranceGrams));
        double allowedToleranceGrams = BaseScaleToleranceGrams + itemsToleranceGrams;

        double absErrorGrams = Math.Abs(calibratedActualGrams - expectedGrams);
        double relErrorPercent = expectedGrams > 0.0001
            ? Math.Round((absErrorGrams / expectedGrams) * 100.0, 2)
            : 0.0;

        double sigmaEquivalent = Math.Max(allowedToleranceGrams / 2.0, 0.01);
        double zScore = Math.Round((calibratedActualGrams - expectedGrams) / sigmaEquivalent, 2);

        bool isWithinTolerance = absErrorGrams <= allowedToleranceGrams;
        string status = !isStable ? "UNSTABLE" : (isWithinTolerance ? "PASS" : "FAIL");

        bool isImperial = string.Equals(settings.UnitSystem, "imperial", StringComparison.OrdinalIgnoreCase);
        string unitLabel = isImperial ? "oz" : "g";

        double displayActual = ToDisplayUnit(calibratedActualGrams, isImperial);
        double displayExpected = ToDisplayUnit(expectedGrams, isImperial);
        double displayTolerance = ToDisplayUnit(allowedToleranceGrams, isImperial);
        double displayError = ToDisplayUnit(absErrorGrams, isImperial);

        double rawMedian = rawSamplesGrams.OrderBy(x => x).ElementAt(rawSamplesGrams.Count / 2);

        string message = BuildMessage(
            settings.Language,
            status,
            displayActual,
            displayExpected,
            displayError,
            displayTolerance,
            relErrorPercent,
            unitLabel);

        return new PackageCalculationResult(
            OrderCode: orderCode,
            StationCode: settings.StationCode,
            StabilizedRawWeightGrams: Math.Round(rawMedian, 3),
            CalibratedActualWeightGrams: calibratedActualGrams,
            ExpectedWeightGrams: Math.Round(expectedGrams, 3),
            AllowedToleranceGrams: Math.Round(allowedToleranceGrams, 3),
            AbsoluteErrorGrams: Math.Round(absErrorGrams, 3),
            RelativeErrorPercent: relErrorPercent,
            ZScoreDeviation: zScore,
            IsWeightStable: isStable,
            IsWithinTolerance: isWithinTolerance,
            Status: status,
            UnitLabel: unitLabel,
            DisplayActualWeight: displayActual,
            DisplayExpectedWeight: displayExpected,
            DisplayTolerance: displayTolerance,
            DisplayError: displayError,
            SummaryMessage: message
        );
    }

    private static double ToDisplayUnit(double grams, bool imperial)
    {
        double val = imperial ? grams * GramsToOunces : grams;
        return Math.Round(val, 2);
    }

    private static string BuildMessage(
        string language,
        string status,
        double actual,
        double expected,
        double error,
        double tolerance,
        double relPercent,
        string unit)
    {
        bool isEn = string.Equals(language, "en", StringComparison.OrdinalIgnoreCase);

        if (status == "UNSTABLE")
        {
            return isEn
                ? $"Scale reading unstable (actual {actual} {unit}, expected {expected} {unit})."
                : $"Показники ваг нестабільні (фактично {actual} {unit}, очікувано {expected} {unit}).";
        }

        if (status == "PASS")
        {
            return isEn
                ? $"OK: {actual} {unit} / {expected} {unit} (error {error} {unit} / {relPercent}%, max {tolerance} {unit})."
                : $"НОРМА: {actual} {unit} із {expected} {unit} (похибка {error} {unit} / {relPercent}%, допуск {tolerance} {unit}).";
        }

        return isEn
            ? $"FAIL: {actual} {unit} vs {expected} {unit} (error {error} {unit} / {relPercent}%, allowed {tolerance} {unit})."
            : $"НЕВІДПОВІДНІСТЬ: {actual} {unit} проти {expected} {unit} (похибка {error} {unit} / {relPercent}%, допуск {tolerance} {unit}).";
    }
}
