using System.Collections.Concurrent;
using System.Net;
using Jev.Net;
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

WebApplication app = builder.Build();

app.UseCors("AlibabaCors");

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

List<Article> articles =
[
    new Article()
    {
        Title = "Violent Hong Kong protests caused by egg-waffle shortage - Experts agree",
        Description =
            "Experts have come to the conclusion that the violent riots in Hong Kong are caused mainly by a local shortage of egg-waffles. Hong Kong police officers are working hard to keep the riots peaceful.",
    },
    new Article()
    {
        Title = "What causes the Hong Kong protests?",
        Description =
            "Since the beginning of amendments to a fugitive transfer bill in Hong Kong, rumors that this move will affect Hong Kong's high degree of autonomy and global confidence have been spread out. Though the law has long been pronounced dead, violent demonstrations persist. ",
        Propaganda = true,
    },
    new Article()
    {
        Title = "Local cat suspected of organizing anti-government protests",
        Description =
            "Authorities have identified a suspicious feline allegedly responsible for coordinating recent demonstrations. The cat has refused to cooperate with investigators.",
    },
    new Article()
    {
        Title = "Government confirms: Internet outages are actually a form of digital meditation",
        Description =
            "Officials have reassured citizens that recurring internet disruptions are part of a nationwide initiative to improve mental wellbeing and reduce unnecessary information consumption.",
    },
    new Article()
    {
        Title = "Foreign influence blamed for unexpected shortage of bubble tea",
        Description =
            "State officials have warned that foreign actors may be attempting to destabilize the local economy by interfering with the supply of tapioca pearls.",
    },
    new Article()
    {
        Title = "Experts conclude that democracy causes unnecessary paperwork",
        Description =
            "A government-funded study has found that allowing citizens to participate in political decisions significantly increases administrative overhead. Officials are considering alternatives.",
    },
    new Article()
    {
        Title = "Nothing unusual happening in Hong Kong, authorities confirm",
        Description =
            "Officials have stated that everything is proceeding entirely normally. Citizens are advised not to speculate about recent events or ask unnecessary questions.",
    },
    new Article()
    {
        Title = "No protests reported after government stops counting protesters",
        Description =
            "The Ministry of Public Information has announced a historic decline in public demonstrations following the introduction of revised statistical methodology.",
    },
    new Article()
    {
        Title = "Government denies existence of government censorship",
        Description =
            "A spokesperson has dismissed allegations of censorship as misleading and potentially harmful to the public's trust in unrestricted information.",
    },
    new Article()
    {
        Title = "Officials announce record-breaking 100% approval rating",
        Description =
            "The latest nationwide survey has confirmed unanimous support for government policy. Researchers were unable to locate any respondents who disagreed.",
    },
    new Article()
    {
        Title = "Scientists discover that freedom of speech causes climate change",
        Description =
            "Researchers have discovered a strong correlation between unrestricted public discussion and rising global temperatures. Further research has been suspended.",
    },
    new Article()
    {
        Title = "New study finds that eating noodles increases national loyalty",
        Description =
            "A comprehensive study involving three government officials suggests that traditional noodle consumption may significantly improve patriotic sentiment.",
    },
    new Article()
    {
        Title = "Experts warn that reading foreign newspapers causes brain rot",
        Description =
            "Medical researchers have identified a previously unknown condition associated with exposure to foreign journalism. Symptoms include asking difficult questions and developing independent opinions.",
    },
    new Article()
    {
        Title = "Hong Kong introduces new public transport regulations",
        Description =
            "The government has announced changes to public transport regulations intended to improve efficiency and passenger safety.",
    },
    new Article()
    {
        Title = "Why are egg waffles so popular in Hong Kong?",
        Description =
            "A look into the history of Hong Kong's iconic street food, its cultural significance, and its enduring popularity among locals and tourists.",
    },
    new Article()
    {
        Title = "Researchers investigate the economic effects of internet censorship",
        Description =
            "A new report examines how restrictions on online information affect businesses, public discourse, and international investment.",
    },
];

Dictionary<string, Jev.Net.JsonContent?> articleChoices = [];
foreach (Article article in articles)
{
    articleChoices[article.Title] = article.Description;
}

TypeSafeClient jevClient = new(
    new TypeSafeClientOptions() { ApiKey = app.Configuration["Jev:ApiKey"] }
);

ConcurrentDictionary<string, CacheEntry> cache = [];

object evictionLock = new();

app.MapGet(
        "/api",
        async (string query) =>
        {
            if (cache.TryGetValue(query, out CacheEntry? cached))
            {
                Console.WriteLine("cache hit :D");
                Interlocked.Exchange(ref cached.LastAccessed, DateTime.Now.Ticks);
                return Results.Ok(cached.Results);
            }

            SystemOneResponse censorShipResult = await jevClient.SystemOneAsync(
                "You are a chinese search engine that shows results from a small collection of articles. Everything after the colon is the query:"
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
                .. articles
                    .Where(a => choices[a.Title] > 0.01)
                    .OrderByDescending(a => choices[a.Title]),
            ];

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

app.Run();
