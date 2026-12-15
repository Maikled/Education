using Contracts.DTOs;
using Core.Departments.Interfaces;
using Core.Interfaces;
using Core.Locations.Interfaces;
using Core.Positions.Interfaces;
using Infrastructure.Postgres.Departments.Repositories;
using Infrastructure.Postgres.Locations.Repositories;
using Infrastructure.Postgres.Positions.Repositories;
using Infrastructure.Postgres.TypeHandlers;
using Dapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Infrastructure.Postgres.Cleanup;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace Infrastructure.Postgres
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddInfrastructurePostgresServices(this IServiceCollection services, IConfiguration configuration, string connectionString)
        {
            services.AddOptions<SoftDeleteCleanupOptions>()
                .Bind(configuration.GetSection(SoftDeleteCleanupOptions.SECTION))
                .Validate(p => p.Interval > TimeSpan.Zero, $"{SoftDeleteCleanupOptions.SECTION}: Interval must be greater than zero.")
                .Validate(p => p.BatchSize > 0, $"{SoftDeleteCleanupOptions.SECTION}: BatchSize must be greater than zero.")
                .ValidateOnStart();

            services.AddScoped<SoftDeleteCleaner>();
            services.AddHostedService<SoftDeleteCleanupService>();

            connectionString = DisableJit(connectionString);

            services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));
            SqlMapper.AddTypeHandler(new JsonTypeHandler<AddressDto>());
            services.AddSingleton<DapperContextFactory>((options) => new DapperContextFactory(connectionString, options.GetRequiredService<ILoggerFactory>()));
            services.AddScoped<ITransactionManager, TransactionManager>();

            services.AddScoped<ILocationsRepository, LocationsRepository>();
            services.AddScoped<IDepartmentsRepository, DepartmentsRepository>();
            services.AddScoped<IDepartmentLocationsRepository, DepartmentLocationsRepository>();
            services.AddScoped<IDepartmentPositionsRepository, DepartmentPositionsRepository>();
            services.AddScoped<IPositionsRepository, PositionsRepository>();

            services.AddScoped<IDepartmentReadRepository, DepartmentReadRepository>();
            services.AddScoped<ILocationReadRepository, LocationReadRepository>();

            return services;
        }

        /// <summary>
        /// Отключает JIT для сессий приложения. Запросы сервиса короткие, а из-за завышенной оценки
        /// селективности ltree-операторов их стоимость превышает jit_above_cost — компиляция
        /// занимала до ~100 мс при выполнении плана за 1–3 мс.
        /// </summary>
        private static string DisableJit(string connectionString)
        {
            var builder = new NpgsqlConnectionStringBuilder(connectionString);

            if (builder.Options?.Contains("jit", StringComparison.OrdinalIgnoreCase) != true)
                builder.Options = string.IsNullOrWhiteSpace(builder.Options) ? "-c jit=off" : $"{builder.Options} -c jit=off";

            return builder.ConnectionString;
        }
    }
}
