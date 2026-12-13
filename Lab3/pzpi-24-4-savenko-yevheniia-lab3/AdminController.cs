using Microsoft.AspNetCore.Mvc;
using SmartPackCheck.Server.Services;

namespace SmartPackCheck.Server.Controllers
{
    [ApiController]
    [Route("api/v1/lab3")]
    public class AdminController : ControllerBase
    {
        private readonly PackagingBusinessService _packagingService;
        private readonly AdminService _adminService;

        public AdminController(
            PackagingBusinessService packagingService,
            AdminService adminService)
        {
            _packagingService = packagingService;
            _adminService = adminService;
        }

        public record EvaluateCheckRequest(
            string OrderCode,
            string StationCode,
            int OperatorId,
            double ActualWeightInput
        );

        [HttpPost("evaluate-check")]
        public async Task<IActionResult> EvaluateCheck([FromBody] EvaluateCheckRequest request)
        {
            try
            {
                var result = await _packagingService.EvaluateAndSaveCheckAsync(
                    request.OrderCode,
                    request.StationCode,
                    request.OperatorId,
                    request.ActualWeightInput);
                return Ok(result);
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(ex.Message);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
        }

        [HttpGet("station-analytics")]
        public async Task<IActionResult> GetStationAnalytics([FromQuery] string? stationCode = null)
        {
            var stats = await _packagingService.CalculateStationAnalyticsAsync(stationCode);
            return Ok(stats);
        }

        [HttpGet("system-stats")]
        public async Task<IActionResult> GetSystemStats()
        {
            var stats = await _adminService.GetSystemStatsAsync();
            return Ok(stats);
        }

        [HttpPut("users/{userId:int}/settings")]
        public async Task<IActionResult> UpdateUserSettings(
            int userId,
            [FromBody] AdminService.UpdateUserAdminRequest request)
        {
            try
            {
                var updated = await _adminService.UpdateUserSettingsAsync(userId, request);
                return Ok(updated);
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(ex.Message);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
        }

        [HttpPost("backup")]
        public async Task<IActionResult> Backup([FromQuery] string? folderPath = null)
        {
            try
            {
                var path = string.IsNullOrWhiteSpace(folderPath)
                    ? await _adminService.BackupDatabaseAsync()
                    : await _adminService.BackupDatabaseAsync(folderPath);
                return Ok(new { backupFile = path });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(ex.Message);
            }
        }
    }
}
