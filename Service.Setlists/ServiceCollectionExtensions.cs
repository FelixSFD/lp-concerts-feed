using Amazon.Lambda.Core;
using Amazon.SQS;
using Database.Setlists.Repositories;
using Database.Tours.Repositories;
using Microsoft.Extensions.DependencyInjection;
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
            services.AddScoped<ScoreCalculator>();
            services.AddScoped<ISetlistRule, SongCountRule>();
            services.AddScoped<ISetlistRule, SetOpenerRule>();
            services.AddScoped<ISetlistRule, SetCloserRule>();
            services.AddScoped<IEntryRule, ExactPositionRule>();
        }
    }
}