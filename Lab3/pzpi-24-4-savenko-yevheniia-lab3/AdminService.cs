using Microsoft.EntityFrameworkCore;
using SmartPackCheck.Server;

namespace SmartPackCheck.Server.Services
{
    public class AdminService
    {
        private readonly AppDbContext _context;

        public AdminService(AppDbContext context)
        {
            _context = context;
        }

        public record SystemStatsDto(
            int UsersCount,
            int ActiveUsersCount,
            int ProductsCount,
            int OrdersCount,
            int WeightChecksCount,
            double SuccessRatePercent
        );

        public record UpdateUserAdminRequest(
            string Role,
            bool IsActive,
            string Language,
            string UnitSystem,
            string TimeZone
        );

        public async Task<SystemStatsDto> GetSystemStatsAsync()
        {
            int usersCount = await _context.Users.CountAsync();
            int activeUsersCount = await _context.Users.CountAsync(u => u.IsActive);
            int productsCount = await _context.Products.CountAsync();
            int ordersCount = await _context.Orders.CountAsync();
            int checksCount = await _context.WeightChecks.CountAsync();

            double successRate = 0;
            if (checksCount > 0)
            {
                int successCount = await _context.WeightChecks.CountAsync(c => c.IsSuccess);
                successRate = Math.Round((double)successCount / checksCount * 100.0, 2);
            }

            return new SystemStatsDto(
                usersCount,
                activeUsersCount,
                productsCount,
                ordersCount,
                checksCount,
                successRate
            );
        }

        public async Task<User> UpdateUserSettingsAsync(int userId, UpdateUserAdminRequest request)
        {
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId)
                ?? throw new KeyNotFoundException($"User with ID {userId} not found.");

            var allowedRoles = new[] { "Admin", "Manager", "Operator" };
            var allowedLanguages = new[] { "uk", "en" };
            var allowedUnits = new[] { "metric", "imperial" };

            if (!allowedRoles.Contains(request.Role))
                throw new ArgumentException("Invalid user role.");

            if (!allowedLanguages.Contains(request.Language))
                throw new ArgumentException("Unsupported language code.");

            if (!allowedUnits.Contains(request.UnitSystem))
                throw new ArgumentException("Unsupported unit system.");

            user.Role = request.Role;
            user.IsActive = request.IsActive;
            user.Language = request.Language;
            user.UnitSystem = request.UnitSystem;
            user.TimeZone = string.IsNullOrWhiteSpace(request.TimeZone) ? "Europe/Kyiv" : request.TimeZone;

            await _context.SaveChangesAsync();
            return user;
        }

        public async Task<string> BackupDatabaseAsync(string backupFolderPath = @"C:\Backups")
        {
            try
            {
                Directory.CreateDirectory(backupFolderPath);
                string fileName = $"SmartPackCheckDB_{DateTime.UtcNow:yyyyMMdd_HHmmss}.bak";
                string fullPath = Path.Combine(backupFolderPath, fileName);

                // Назва БД береться з поточного підключення або фіксується як SmartPackCheckDB
                string sql = $"BACKUP DATABASE [SmartPackCheckDB] TO DISK = N'{fullPath.Replace("'", "''")}' WITH INIT, FORMAT, NAME = N'SmartPackCheckDB-Full Backup';";

                await _context.Database.ExecuteSqlRawAsync(sql);
                return fullPath;
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"Database backup failed: {ex.Message}", ex);
            }
        }
    }
}
