using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Albumotheque.Infrastructure.Data;

public sealed class AlbumothequeDbContextFactory : IDesignTimeDbContextFactory<AlbumothequeDbContext>
{
    public AlbumothequeDbContext CreateDbContext(string[] args)
    {
        var connectionString =
            Environment.GetEnvironmentVariable("ConnectionStrings__albumothequedb")
            ?? "Server=localhost;Database=Albumotheque;Integrated Security=True;TrustServerCertificate=True;Encrypt=False";

        var options = new DbContextOptionsBuilder<AlbumothequeDbContext>()
            .UseSqlServer(connectionString)
            .Options;

        return new AlbumothequeDbContext(options);
    }
}
