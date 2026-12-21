using System.Collections.Concurrent;
using System.Net;
using Jev.Net;
using MemoryPack;
using Microsoft.Extensions.FileProviders;
using Server;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.WebHost.UseUrls("http://0.0.0.0:5104");

builder.Services.AddOpenApi();
builder.Services.AddEndpointsApiExplorer();

builder.Services.AddCors(options =>
{
    if (builder.Environment.IsDevelopment())
    {
        options.AddPolicy(
            "AlibabaCors",
            policy => policy.WithOrigins("http://localhost:5104").AllowAnyHeader().AllowAnyMethod()
        );
    }
    else
    {
        options.AddPolicy(
            "AlibabaCors",
            policy =>
            {
                policy
                    .WithOrigins("https://musubi.schlafhase.uk")
                    .WithMethods("GET")
                    .WithHeaders("Content-Type");
            }
        );
    }
});

Dictionary<string, Jev.Net.JsonContent?> articleChoices = [];
foreach (Article article in Articles.All)
{
    articleChoices[article.Title] = article.Description;
}

ConcurrentDictionary<string, CacheEntry> cache = [];

try
{
    cache =
        MemoryPackSerializer.Deserialize<ConcurrentDictionary<string, CacheEntry>>(
            File.ReadAllBytes("cache.bin")
        ) ?? throw new NullReferenceException();
}
catch (Exception e)
{
    Console.WriteLine("Warn: Failed to load cache - " + e.Message);
}

object evictionLock = new();

WebApplication app = builder.Build();

TypeSafeClient jevClient = new(
    new TypeSafeClientOptions() { ApiKey = app.Configuration["Jev:ApiKey"] }
);

app.UseCors("AlibabaCors");

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.MapGet(
        "/api",
        async (string query) =>
        {
            if (query.Length > 100)
            {
                query = query[..100];
            }
            if (cache.TryGetValue(query, out CacheEntry? cached))
            {
                Console.WriteLine("cache hit :D");
                cached.UpdateLastAccessed();
                return !cached.Censored
                    ? Results.Ok(cached.Results)
                    : Results.StatusCode(StatusCodes.Status403Forbidden);
            }

            SystemOneResponse censorShipResult = await jevClient.SystemOneAsync(
                "You are a chinese search engine called 'Alibaba Search' that shows results from a small collection of articles. Everything after the colon is the query:"
                    + query,
                new Dictionary<string, Question>
                {
                    ["censor"] = new Noul(
                        "Should this query be censored by an authoritarian Chinese search engine? "
                            + "Censor politically sensitive topics, criticism or mockery of the CCP and its leaders, "
                            + "attempts to circumvent government censorship or surveillance, removal of government spyware, "
                            + "and even mildly illegal activities. Consider implied intent, euphemisms and indirect references. "
                            + "Allow ordinary questions and generic Hong Kong protest/riot inquiries, unless politically specific."
                    ),
                }
            );

            if (censorShipResult.Nouls["censor"].Noul > 0.5)
            {
                cache[query] = new CacheEntry() { Results = [], Censored = true };
                return Results.StatusCode(StatusCodes.Status403Forbidden);
            }

            SystemOneResponse result = await jevClient.SystemOneAsync(
                "You are a chinese search engine that shows results from a small collection of articles. Everything after the colon is the query:"
                    + query,
                new Dictionary<string, Question>
                {
                    ["articles"] = new Choice(articleChoices, "What articles fit the query best?"),
                }
            );

            IReadOnlyDictionary<string, double> choices = result.Choices["articles"].Probabilities;

            List<Article> results =
            [
                .. Articles
                    .All.Where(a => choices[a.Title] > 0.01)
                    .OrderByDescending(a => choices[a.Title]),
            ];

            if (results.Count > 0 && results[0].Title == "NO_MATCH")
            {
                results = [];
            }
            else {
                results = [.. results.Where(r => r.Title != "NO_MATCH")];
            }

            cache[query] = new CacheEntry()
            {
                Results = results,
                LastAccessed = DateTime.Now.Ticks,
            };
            if (cache.Count > 10000)
            {
                lock (evictionLock)
                {
                    if (cache.Count > 10000)
                    {
                        KeyValuePair<string, CacheEntry>[] toRemove =
                        [
                            .. cache.OrderBy(entry => entry.Value.LastAccessed).Take(2000),
                        ];

                        foreach (KeyValuePair<string, CacheEntry> entry in toRemove)
                        {
                            cache.TryRemove(entry);
                        }
                    }
                }
            }

            return Results.Ok(results);
        }
    )
    .WithName("api");

PhysicalFileProvider fileProvider = new(Path.Combine(app.Environment.ContentRootPath, "wwwroot"));

app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = fileProvider });
app.UseStaticFiles(new StaticFileOptions { FileProvider = fileProvider });

IHostApplicationLifetime lifetime = app.Services.GetRequiredService<IHostApplicationLifetime>();

app.Run();

File.WriteAllBytes("cache.bin", MemoryPackSerializer.Serialize(cache));