using Microsoft.EntityFrameworkCore;

namespace SmartPackCheck.Server
{
    public interface IWeightCheckRepository
    {
        Task<Order?> GetOrderWithItemsAsync(string orderCode);
        Task<bool> IsOperatorActiveAsync(int operatorId);
        Task<WeightCheck> SaveWeightCheckAsync(Order order, WeightCheck weightCheck);
        Task<List<WeightCheck>> GetChecksAsync(string? orderCode = null);
    }

    public class WeightCheckRepository : IWeightCheckRepository
    {
        private readonly AppDbContext _context;

        public WeightCheckRepository(AppDbContext context)
        {
            _context = context;
        }

        public async Task<Order?> GetOrderWithItemsAsync(string orderCode)
        {
            return await _context.Orders
                .Include(o => o.Items)
                    .ThenInclude(i => i.Product)
                .FirstOrDefaultAsync(o => o.OrderCode == orderCode);
        }

        public async Task<bool> IsOperatorActiveAsync(int operatorId)
        {
            return await _context.Users
                .AnyAsync(u => u.Id == operatorId && u.IsActive);
        }

        public async Task<WeightCheck> SaveWeightCheckAsync(Order order, WeightCheck weightCheck)
        {
            _context.WeightChecks.Add(weightCheck);
            await _context.SaveChangesAsync();
            return weightCheck;
        }

        public async Task<List<WeightCheck>> GetChecksAsync(string? orderCode = null)
        {
            var query = _context.WeightChecks
                .Include(wc => wc.Order)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(orderCode))
            {
                query = query.Where(wc => wc.Order != null && wc.Order.OrderCode == orderCode);
            }

            return await query
                .OrderByDescending(wc => wc.CheckedAtUtc)
                .ToListAsync();
        }
    }
}
