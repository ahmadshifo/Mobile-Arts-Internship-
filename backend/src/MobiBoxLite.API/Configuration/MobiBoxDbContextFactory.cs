using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using MobiBoxLite.Infrastructure;
using MobiBoxLite.Infrastructure.Persistence;

namespace MobiBoxLite.API.Configuration;

public sealed class MobiBoxDbContextFactory : IDesignTimeDbContextFactory<MobiBoxDbContext>
{
    public MobiBoxDbContext CreateDbContext(string[] args)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = args,
            ApplicationName = typeof(MobiBoxDbContextFactory).Assembly.GetName().Name
        });
        var options = new DbContextOptionsBuilder<MobiBoxDbContext>();
        options.UseMobiBoxMySql(DatabaseConfiguration.GetConnectionString(builder.Configuration));
        return new MobiBoxDbContext(options.Options);
    }
}
