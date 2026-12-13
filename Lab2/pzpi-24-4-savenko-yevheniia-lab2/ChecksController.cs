using Microsoft.AspNetCore.Mvc;

namespace SmartPackCheck.Server
{
    [ApiController]
    [Route("api/v1/checks")]
    public class ChecksController : ControllerBase
    {
        private readonly IWeightCheckRepository _repository;

        public ChecksController(IWeightCheckRepository repository)
        {
            _repository = repository;
        }

        public record VerifyWeightRequest(
            string OrderCode,
            string StationCode,
            int OperatorId,
            double ActualWeightGrams
        );

        [HttpGet]
        public async Task<ActionResult<IEnumerable<WeightCheck>>> GetChecks([FromQuery] string? orderCode = null)
        {
            var results = await _repository.GetChecksAsync(orderCode);
            return Ok(results);
        }

        [HttpPost("verify")]
        public async Task<ActionResult<WeightCheck>> VerifyOrderWeight([FromBody] VerifyWeightRequest request)
        {
            if (request.ActualWeightGrams < 0)
            {
                return BadRequest("Фактична маса не може бути від'ємною.");
            }

            var order = await _repository.GetOrderWithItemsAsync(request.OrderCode);
            if (order == null)
            {
                return NotFound($"Замовлення з кодом '{request.OrderCode}' не знайдено.");
            }

            var operatorActive = await _repository.IsOperatorActiveAsync(request.OperatorId);
            if (!operatorActive)
            {
                return BadRequest("Вказаний оператор не знайдений або неактивний.");
            }

            double expectedWeight = order.TareWeightGrams;
            double allowedTolerance = 2.0;

            foreach (var item in order.Items)
            {
                if (item.Product != null)
                {
                    expectedWeight += item.Product.ReferenceWeightGrams * item.Quantity;
                    allowedTolerance += item.Product.ToleranceGrams * item.Quantity;
                }
            }

            double difference = Math.Abs(request.ActualWeightGrams - expectedWeight);
            bool isSuccess = difference <= allowedTolerance;

            order.Status = isSuccess ? "Verified" : "Failed";

            var weightCheck = new WeightCheck
            {
                OrderId = order.Id,
                OperatorId = request.OperatorId,
                StationCode = string.IsNullOrWhiteSpace(request.StationCode) ? "STATION-01" : request.StationCode,
                ExpectedWeightGrams = Math.Round(expectedWeight, 2),
                ActualWeightGrams = Math.Round(request.ActualWeightGrams, 2),
                AllowedToleranceGrams = Math.Round(allowedTolerance, 2),
                IsSuccess = isSuccess,
                Message = isSuccess
                    ? "Комплект відповідає замовленню за масою."
                    : $"Невідповідність маси: різниця становить {Math.Round(difference, 2)} г (допустимо {Math.Round(allowedTolerance, 2)} г).",
                CheckedAtUtc = DateTime.UtcNow
            };

            var saved = await _repository.SaveWeightCheckAsync(order, weightCheck);
            return Ok(saved);
        }
    }
}
