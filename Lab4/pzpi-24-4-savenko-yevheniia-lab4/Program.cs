using System.Net.Http.Json;
using SmartPackCheck.IoTClient;

var settingsService = new DeviceSettingsService("iot-settings.json");

Console.WriteLine("=== SmartPackCheck IoT Client (Лабораторна робота №4) ===");

var sampleOrderItems = new List<OrderItemWeightInput>
{
    new("4820000111011", "Фірмова термокружка 350 мл", 240.0, 3.0, 1),
    new("4820000111028", "Блокнот у твердій палітурці A5", 185.0, 2.5, 2)
};

// 1. Перевірка бізнес-логіки (норма: очікувана маса 670 г, допуск 10 г)
var normalSamples = new[] { 671.8, 672.4, 672.6, 672.5, 672.7 };
var res1 = PackagingMathEngine.EvaluatePackage("ORD-1001", 60.0, sampleOrderItems, normalSamples, settingsService.Current);
Console.WriteLine($"[Кейс 1 - Норма] Статус={res1.Status} | {res1.SummaryMessage} | z={res1.ZScoreDeviation}");

// 2. Перевірка фільтрації імпульсного викиду сенсора
var noisySamples = new[] { 672.0, 850.0, 672.2, 671.9, 672.3 };
var res2 = PackagingMathEngine.EvaluatePackage("ORD-1001", 60.0, sampleOrderItems, noisySamples, settingsService.Current);
Console.WriteLine($"[Кейс 2 - Фільтр шуму] Стабілізовано={res2.CalibratedActualWeightGrams} г | {res2.SummaryMessage}");

// 3. Перевірка невідповідності маси (недовикладення позиції)
var underSamples = new[] { 485.0, 485.2, 485.1, 484.9, 485.0 };
var res3 = PackagingMathEngine.EvaluatePackage("ORD-1001", 60.0, sampleOrderItems, underSamples, settingsService.Current);
Console.WriteLine($"[Кейс 3 - Невідповідність] Статус={res3.Status} | {res3.SummaryMessage}");

// 4. Перевірка функцій налаштування IoT-клієнта
settingsService.UpdateSettings(
    stationCode: "STATION-02",
    operatorId: 3,
    unitSystem: "imperial",
    language: "en",
    calibrationFactor: 1.0,
    stabilityThresholdGrams: 0.6);

var res4 = PackagingMathEngine.EvaluatePackage("ORD-1001", 60.0, sampleOrderItems, normalSamples, settingsService.Current);
Console.WriteLine($"[Кейс 4 - Налаштування oz/en] Станція={res4.StationCode} | {res4.SummaryMessage}");

// Повернення базової конфігурації (uk / metric)
settingsService.UpdateSettings(
    stationCode: "STATION-01",
    operatorId: 3,
    unitSystem: "metric",
    language: "uk",
    calibrationFactor: 1.0,
    stabilityThresholdGrams: 0.5);

// 5. Відправка результату перевірки до серверної частини по HTTPS (REST API / JSON)
try
{
    using var http = new HttpClient { BaseAddress = new Uri(settingsService.Current.ServerBaseUrl) };
    var payload = new
    {
        orderCode = "ORD-1001",
        stationCode = res1.StationCode,
        operatorId = settingsService.Current.OperatorId,
        actualWeightGrams = res1.CalibratedActualWeightGrams
    };
    var response = await http.PostAsJsonAsync("/api/v1/checks/verify", payload);
    Console.WriteLine($"[Сервер SmartPackCheck.Server] HTTP {(int)response.StatusCode} {response.StatusCode}");
}
catch (Exception ex)
{
    Console.WriteLine($"[Сервер SmartPackCheck.Server] Сервер недоступний ({ex.Message}) — локальна перевірка виконана.");
}
