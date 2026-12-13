using Microsoft.EntityFrameworkCore;
using SmartPackCheck.Server;

namespace SmartPackCheck.Server.Services
{
    public class PackagingBusinessService
    {
        private readonly AppDbContext _context;
        private const double BaseScaleToleranceGrams = 2.0;
        private const double GramsToOuncesFactor = 0.03527396195;

        public PackagingBusinessService(AppDbContext context)
        {
            _context = context;
        }

        public record VerificationAnalysisResult(
            int OrderId,
            string OrderCode,
            double ExpectedWeight,
            double ActualWeight,
            double AllowedTolerance,
            double Difference,
            string UnitLabel,
            bool IsSuccess,
            string LocalizedMessage,
            DateTime LocalCheckedTime
        );

        public record StationAnalyticsDto(
            int TotalChecks,
            int SuccessfulChecks,
            int FailedChecks,
            double SuccessRatePercent,
            double AverageDeviationGrams
        );

        public async Task<VerificationAnalysisResult> EvaluateAndSaveCheckAsync(
            string orderCode,
            string stationCode,
            int operatorId,
            double actualWeightInput)
        {
            var order = await _context.Orders
                .Include(o => o.Items)
                    .ThenInclude(i => i.Product)
                .FirstOrDefaultAsync(o => o.OrderCode == orderCode)
                ?? throw new KeyNotFoundException($"Order '{orderCode}' not found.");

            var user = await _context.Users
                .FirstOrDefaultAsync(u => u.Id == operatorId && u.IsActive)
                ?? throw new ArgumentException("Operator not found or inactive.");

            // Якщо користувач працює в імперській системі (унції), переводимо вхідну вагу у грами
            double actualWeightGrams = user.UnitSystem == "imperial"
                ? actualWeightInput / GramsToOuncesFactor
                : actualWeightInput;

            // 1. Математичний розрахунок очікуваної ваги та допуску
            double expectedWeightGrams = order.TareWeightGrams;
            double allowedToleranceGrams = BaseScaleToleranceGrams;

            foreach (var item in order.Items)
            {
                if (item.Product != null)
                {
                    expectedWeightGrams += item.Product.ReferenceWeightGrams * item.Quantity;
                    allowedToleranceGrams += item.Product.ToleranceGrams * item.Quantity;
                }
            }

            double differenceGrams = Math.Abs(actualWeightGrams - expectedWeightGrams);
            bool isSuccess = differenceGrams <= allowedToleranceGrams;

            // 2. Локалізація повідомлення та конвертація одиниць вимірювання
            bool isImperial = user.UnitSystem == "imperial";
            string unitLabel = isImperial ? "oz" : "g";

            double displayExpected = ConvertWeight(expectedWeightGrams, isImperial);
            double displayActual = ConvertWeight(actualWeightGrams, isImperial);
            double displayTolerance = ConvertWeight(allowedToleranceGrams, isImperial);
            double displayDiff = ConvertWeight(differenceGrams, isImperial);

            string message = BuildLocalizedMessage(user.Language, isSuccess, displayDiff, displayTolerance, unitLabel);

            // 3. Збереження результату перевірки та оновлення статусу замовлення
            order.Status = isSuccess ? "Verified" : "Failed";

            var checkRecord = new WeightCheck
            {
                OrderId = order.Id,
                OperatorId = user.Id,
                StationCode = string.IsNullOrWhiteSpace(stationCode) ? "STATION-01" : stationCode,
                ExpectedWeightGrams = Math.Round(expectedWeightGrams, 2),
                ActualWeightGrams = Math.Round(actualWeightGrams, 2),
                AllowedToleranceGrams = Math.Round(allowedToleranceGrams, 2),
                IsSuccess = isSuccess,
                Message = message,
                CheckedAtUtc = DateTime.UtcNow
            };

            _context.WeightChecks.Add(checkRecord);
            await _context.SaveChangesAsync();

            DateTime localTime = ConvertUtcToUserTimeZone(checkRecord.CheckedAtUtc, user.TimeZone);

            return new VerificationAnalysisResult(
                order.Id,
                order.OrderCode,
                displayExpected,
                displayActual,
                displayTolerance,
                displayDiff,
                unitLabel,
                isSuccess,
                message,
                localTime
            );
        }

        public async Task<StationAnalyticsDto> CalculateStationAnalyticsAsync(string? stationCode = null)
        {
            var query = _context.WeightChecks.AsQueryable();

            if (!string.IsNullOrWhiteSpace(stationCode))
            {
                query = query.Where(c => c.StationCode == stationCode);
            }

            var checks = await query.ToListAsync();
            int total = checks.Count;

            if (total == 0)
            {
                return new StationAnalyticsDto(0, 0, 0, 0, 0);
            }

            int successCount = checks.Count(c => c.IsSuccess);
            int failedCount = total - successCount;
            double successRate = Math.Round((double)successCount / total * 100.0, 2);
            double avgDeviation = Math.Round(
                checks.Average(c => Math.Abs(c.ActualWeightGrams - c.ExpectedWeightGrams)), 2);

            return new StationAnalyticsDto(total, successCount, failedCount, successRate, avgDeviation);
        }

        private static double ConvertWeight(double grams, bool toImperial)
        {
            double value = toImperial ? grams * GramsToOuncesFactor : grams;
            return Math.Round(value, 2);
        }

        private static string BuildLocalizedMessage(
            string language, bool isSuccess, double diff, double tolerance, string unit)
        {
            if (language == "en")
            {
                return isSuccess
                    ? "Package weight matches order specification."
                    : $"Weight mismatch: difference {diff} {unit} (allowed {tolerance} {unit}).";
            }

            return isSuccess
                ? "Комплект відповідає замовленню за масою."
                : $"Невідповідність маси: різниця {diff} {unit} (допустимо {tolerance} {unit}).";
        }

        private static DateTime ConvertUtcToUserTimeZone(DateTime utcTime, string timeZoneId)
        {
            try
            {
                var tz = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
                return TimeZoneInfo.ConvertTimeFromUtc(utcTime, tz);
            }
            catch
            {
                return utcTime;
            }
        }
    }
}
