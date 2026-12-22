using System.Reflection;
using Amazon.Lambda.Core;
using Amazon.SQS;
using Database.Setlists.Repositories;
using Database.Tours.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Quartz;
using Service.Setlists.Importer;
using Service.Setlists.SetlistGuessing.Scoring;
using Service.Setlists.SetlistGuessing.Scoring.Rules;

namespace Service.Setlists;

public static class ServiceCollectionExtensions
{
    /// <param name="services"></param>
    extension(IServiceCollection services)
    {
        /// <summary>
        /// Registers the <see cref="SetlistService"/> and its dependencies.
        /// </summary>
        /// <returns></returns>
        public IServiceCollection AddSetlistsService()
        {
            services.AddScoped<ISetlistRepository, SqlSetlistRepository>();
            services.AddScoped<ISetlistGuessRepository, SqlSetlistGuessRepository>();
            services.AddScoped<ISetlistGameResultRepository, SqlSetlistGameResultRepository>();
            services.AddScoped<ISetlistEntryRepository, SqlSetlistEntryRepository>();
            services.AddScoped<ISetlistActRepository, SqlSetlistActRepository>();
            services.AddScoped<ISongRepository, SqlSongRepository>();
            services.AddScoped<ISongVariantRepository, SqlSongVariantRepository>();
            services.AddScoped<ISongMashupRepository, SqlSongMashupRepository>();
            services.AddScoped<IAlbumRepository, SqlAlbumRepository>();
            services.AddScoped<IConcertRepository, SqlConcertRepository>();
            services.AddAWSService<IAmazonSQS>();
            services.AddScoped<ISetlistPushEventSender, SetlistPushEventSender>();
            services.AddScoped<IWikitextParser, WikitextParser>();
            services.AddScoped<ILambdaLogger, LambdaLogger>();
            services.AddScoped<SetlistService>();
            services.AddSetlistGuessingServices();
            services.AddScoped<AlbumService>();
            services.AddScoped<SongService>();
            services.AddScoped<LinkinpediaImportService>();
            return services;
        }

        private void AddSetlistGuessingServices()
        {
            services.AddScoped<SetlistGuessService>();
            services.AddScoped<SetlistGameResultService>();
            services.AddScoped<ScoreCalculator>();
            services.RegisterRules();

            services.AddQuartz(q =>
            {
                q.AddDeclaredJobs();
            });
        }

        private void RegisterRules()
        {
            var currentAssembly = typeof(ServiceCollectionExtensions).Assembly;
            foreach (var type in currentAssembly.GetTypes().Where(x => x.CustomAttributes.Any(y => y.AttributeType == typeof(SetlistGuesserScoringRuleAttribute))))
            {
                var ruleInterface = type.GetInterfaces().FirstOrDefault(x => x == typeof(ISetlistRule) || x == typeof(IEntryRule));
                if (ruleInterface is not null)
                    services.AddScoped(ruleInterface, type);
            }
        }
    }
}