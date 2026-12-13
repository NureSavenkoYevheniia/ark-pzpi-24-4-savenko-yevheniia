using Microsoft.EntityFrameworkCore;

namespace SmartPackCheck.Server
{
    public class User
    {
        public int Id { get; set; }
        public string Username { get; set; } = string.Empty;
        public string PasswordHash { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string Role { get; set; } = "Operator";
        public string Language { get; set; } = "uk";
        public string UnitSystem { get; set; } = "metric";
        public string TimeZone { get; set; } = "Europe/Kyiv";
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    }

    public class Product
    {
        public int Id { get; set; }
        public string Barcode { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public double ReferenceWeightGrams { get; set; }
        public double ToleranceGrams { get; set; } = 2.0;
    }

    public class Order
    {
        public int Id { get; set; }
        public string OrderCode { get; set; } = string.Empty;
        public double TareWeightGrams { get; set; } = 50.0;
        public string Status { get; set; } = "Pending";
        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

        public List<OrderItem> Items { get; set; } = new();
        public List<WeightCheck> WeightChecks { get; set; } = new();
    }

    public class OrderItem
    {
        public int Id { get; set; }
        public int OrderId { get; set; }
        public Order? Order { get; set; }

        public int ProductId { get; set; }
        public Product? Product { get; set; }

        public int Quantity { get; set; }
    }

    public class WeightCheck
    {
        public int Id { get; set; }
        public int OrderId { get; set; }
        public Order? Order { get; set; }

        public int OperatorId { get; set; }
        public User? Operator { get; set; }

        public string StationCode { get; set; } = "STATION-01";
        public double ExpectedWeightGrams { get; set; }
        public double ActualWeightGrams { get; set; }
        public double AllowedToleranceGrams { get; set; }
        public bool IsSuccess { get; set; }
        public string Message { get; set; } = string.Empty;
        public DateTime CheckedAtUtc { get; set; } = DateTime.UtcNow;
    }

    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
        {
        }

        public DbSet<User> Users => Set<User>();
        public DbSet<Product> Products => Set<Product>();
        public DbSet<Order> Orders => Set<Order>();
        public DbSet<OrderItem> OrderItems => Set<OrderItem>();
        public DbSet<WeightCheck> WeightChecks => Set<WeightCheck>();
    }
}
