using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace SV22T1080045.Shop.DataLayers
{
    /// <summary>
    /// CHỈ dùng cho lệnh "Add-Migration" và "Update-Database" trong Package Manager Console.
    /// KHÔNG dùng để inject vào service — dùng ShopDbContext trực tiếp qua DI.
    /// </summary>
    public class ShopDbContextFactory : IDesignTimeDbContextFactory<ShopDbContext>
    {
        public ShopDbContext CreateDbContext(string[] args)
        {
            var optionsBuilder = new DbContextOptionsBuilder<ShopDbContext>();

            // Chỉ dùng cho design-time EF; giữ migrations của môi trường phát triển
            // trên database test riêng, không trỏ nhầm vào ShopIncenseDB.
            var connectionString =
                "Server=.;Database=ShopIncenseDB_Test;Trusted_Connection=True;" +
                "TrustServerCertificate=True;MultipleActiveResultSets=true";

            optionsBuilder.UseSqlServer(connectionString);
            return new ShopDbContext(optionsBuilder.Options);
        }
    }
}
