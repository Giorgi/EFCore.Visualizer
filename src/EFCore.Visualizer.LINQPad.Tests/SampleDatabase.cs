using Microsoft.EntityFrameworkCore;

namespace ExecutionPlanVisualizer.Tests
{
    public sealed class Order
    {
        public int OrderId { get; set; }
        public int CustomerId { get; set; }
        public string Status { get; set; } = "";
    }

    /// <summary>A SQLite database in a file of its own, with a few orders. Disposing it deletes the file.</summary>
    public sealed class SampleDatabase : DbContext
    {
        private readonly string file = Path.Combine(Path.GetTempPath(), $"EFCore.Visualizer.LINQPad.Tests-{Guid.NewGuid():N}.db");

        public DbSet<Order> Orders => Set<Order>();

        public static SampleDatabase Create()
        {
            var database = new SampleDatabase();

            database.Database.EnsureCreated();
            database.Orders.AddRange(Enumerable.Range(1, 20).Select(i => new Order { CustomerId = i % 5, Status = i % 2 == 0 ? "paid" : "new" }));
            database.SaveChanges();

            return database;
        }

        /// <summary>A query with a parameter, a filter and a sort.</summary>
        public IQueryable<Order> OrdersOfCustomer(int customerId) =>
            Orders.Where(order => order.CustomerId == customerId).OrderBy(order => order.Status);

        protected override void OnConfiguring(DbContextOptionsBuilder options) =>
            // Not pooled, so that the file can be deleted as soon as the connection closes.
            options.UseSqlite($"Data Source={file};Pooling=False");

        protected override void OnModelCreating(ModelBuilder model) =>
            model.Entity<Order>().HasIndex(order => order.CustomerId);

        public override void Dispose()
        {
            base.Dispose();
            File.Delete(file);
        }
    }
}
