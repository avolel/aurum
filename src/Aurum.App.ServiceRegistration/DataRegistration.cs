using Aurum.App.Infrastructure.Data;
using Aurum.App.Infrastructure.Data.Repositories;
using Aurum.App.Infrastructure.Data.Repositories.Explanations;
using Aurum.App.Infrastructure.Data.Repositories.Logging;
using Aurum.App.Infrastructure.Data.Repositories.Macro;
using Aurum.App.Infrastructure.Data.Repositories.News;
using Aurum.App.Infrastructure.Data.Repositories.PastMoves;
using Aurum.App.Infrastructure.Data.Repositories.Prices;
using Aurum.App.Infrastructure.Data.Repositories.Quota;
using Aurum.App.Infrastructure.Data.Repositories.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Aurum.App.ServiceRegistration;

public static class DataRegistration
{
    /// <summary>The database context, the unit of work and every repository.</summary>
    public static IServiceCollection AddAurumData(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<AurumDbContext>(o => o.UseNpgsql(connectionString));
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IMoveEmbeddingRepository, MoveEmbeddingRepository>();
        services.AddScoped<IMacroRepository, MacroRepository>();
        services.AddScoped<IPriceTickRepository, PriceTickRepository>();
        services.AddScoped<IPriceEventRepository, PriceEventRepository>();
        services.AddScoped<IPriceSourceRepository, PriceSourceRepository>();
        services.AddScoped<IPriceMoveRepository, PriceMoveRepository>();
        services.AddScoped<IExplanationRepository, ExplanationRepository>();
        services.AddScoped<IQuotaWindowRepository, QuotaWindowRepository>();
        services.AddScoped<INewsArticleRepository, NewsArticleRepository>();
        services.AddScoped<IAppLogRepository, AppLogRepository>();
        return services;
    }
}
