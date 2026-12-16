using System.Text.Json;

namespace SmartPackCheck.IoTClient;

public sealed class DeviceSettings
{
    public string StationCode { get; set; } = "STATION-01";
    public int OperatorId { get; set; } = 3;
    public string ServerBaseUrl { get; set; } = "https://localhost:7121";
    public string UnitSystem { get; set; } = "metric"; // "metric" (g) або "imperial" (oz)
    public string Language { get; set; } = "uk";     // "uk" або "en"
    public double CalibrationFactor { get; set; } = 1.0;
    public double StabilityThresholdGrams { get; set; } = 0.5;
    public int SampleCount { get; set; } = 5;
    public int PollingIntervalMs { get; set; } = 500;
}

public sealed class DeviceSettingsService
{
    private readonly string _settingsFilePath;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public DeviceSettings Current { get; private set; }

    public DeviceSettingsService(string settingsFilePath = "iot-settings.json")
    {
        _settingsFilePath = settingsFilePath;
        Current = LoadOrCreateDefault();
    }

    public DeviceSettings LoadOrCreateDefault()
    {
        if (!File.Exists(_settingsFilePath))
        {
            var defaults = new DeviceSettings();
            Save(defaults);
            return defaults;
        }

        string json = File.ReadAllText(_settingsFilePath);
        var loaded = JsonSerializer.Deserialize<DeviceSettings>(json, JsonOptions) ?? new DeviceSettings();
        Validate(loaded);
        Current = loaded;
        return loaded;
    }

    public void Save(DeviceSettings settings)
    {
        Validate(settings);
        string? dir = Path.GetDirectoryName(Path.GetFullPath(_settingsFilePath));
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }

        string json = JsonSerializer.Serialize(settings, JsonOptions);
        File.WriteAllText(_settingsFilePath, json);
        Current = settings;
    }

    public void UpdateSettings(
        string? stationCode = null,
        int? operatorId = null,
        string? unitSystem = null,
        string? language = null,
        double? calibrationFactor = null,
        double? stabilityThresholdGrams = null,
        int? sampleCount = null,
        string? serverBaseUrl = null)
    {
        var updated = new DeviceSettings
        {
            StationCode = string.IsNullOrWhiteSpace(stationCode) ? Current.StationCode : stationCode.Trim(),
            OperatorId = operatorId ?? Current.OperatorId,
            ServerBaseUrl = string.IsNullOrWhiteSpace(serverBaseUrl) ? Current.ServerBaseUrl : serverBaseUrl.Trim(),
            UnitSystem = string.IsNullOrWhiteSpace(unitSystem) ? Current.UnitSystem : unitSystem.Trim().ToLowerInvariant(),
            Language = string.IsNullOrWhiteSpace(language) ? Current.Language : language.Trim().ToLowerInvariant(),
            CalibrationFactor = calibrationFactor ?? Current.CalibrationFactor,
            StabilityThresholdGrams = stabilityThresholdGrams ?? Current.StabilityThresholdGrams,
            SampleCount = sampleCount ?? Current.SampleCount,
            PollingIntervalMs = Current.PollingIntervalMs
        };

        Save(updated);
    }

    public static void Validate(DeviceSettings settings)
    {
        if (string.IsNullOrWhiteSpace(settings.StationCode))
            throw new ArgumentException("StationCode cannot be empty.");
        if (settings.OperatorId <= 0)
            throw new ArgumentException("OperatorId must be greater than 0.");
        if (settings.UnitSystem is not ("metric" or "imperial"))
            throw new ArgumentException("UnitSystem must be 'metric' or 'imperial'.");
        if (settings.Language is not ("uk" or "en"))
            throw new ArgumentException("Language must be 'uk' or 'en'.");
        if (settings.CalibrationFactor <= 0)
            throw new ArgumentException("CalibrationFactor must be positive.");
        if (settings.StabilityThresholdGrams < 0)
            throw new ArgumentException("StabilityThresholdGrams cannot be negative.");
        if (settings.SampleCount < 1)
            throw new ArgumentException("SampleCount must be at least 1.");
    }
}
