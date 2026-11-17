using FitGy.Data;
using Microsoft.EntityFrameworkCore;
using FitGy.Models;
using Microsoft.AspNetCore.Identity;
using FitGy.Services;
using System.Threading.RateLimiting;

const string seedOption = "--seed-planning-recipes";
var seedPlanning = args.Contains(seedOption, StringComparer.Ordinal);
var prepareCatalog = args.Contains("--prepare-catalog", StringComparer.Ordinal);
var builder = WebApplication.CreateBuilder(args.Where(arg => arg != seedOption && arg != "--prepare-catalog").ToArray());

builder.Services.Configure<AccountEmailOptions>(builder.Configuration.GetSection("AccountEmail"));
builder.Services.AddScoped<AccountEmail>();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("account-mail", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 10,
            Window = TimeSpan.FromMinutes(1)
        }));
});

builder.Services.AddSingleton<WorkoutSchedulingService>();
builder.Services.AddSingleton<WorkoutCalendarService>();
builder.Services.AddScoped<ExerciseSelectionService>();
builder.Services.AddSingleton<WorkoutProgressionRules>();
builder.Services.AddScoped<WorkoutGenerationService>();
builder.Services.AddScoped<WorkoutEditingService>();
builder.Services.AddScoped<WorkoutCompletionService>();

builder.Services.AddScoped<CalorieCalculationService>();
builder.Services.AddScoped<IngredientWeightService>();
builder.Services.AddScoped<RecipeNutritionService>();
builder.Services.AddScoped<RecipePlanningService>();
builder.Services.AddScoped<CatalogAudit>();
builder.Services.AddScoped<MealSnapshotHydrator>();
builder.Services.AddSingleton<MealPlanBuilder>();
builder.Services.AddScoped<StarterPlanningRecipes>();

builder.Services.AddDbContext<FitGyDbContext>(options =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("DefaultConnection")));


builder.Services
    .AddIdentity<User, IdentityRole>(options =>
    {
        options.Password.RequiredLength = 8;
        options.Password.RequireDigit = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireUppercase = true;

        options.User.RequireUniqueEmail = true;
    })
    .AddEntityFrameworkStores<FitGyDbContext>()
    .AddDefaultTokenProviders();

// Add services to the container.


builder.Services.AddControllersWithViews(options =>
    options.Filters.Add(new Microsoft.AspNetCore.Mvc.AutoValidateAntiforgeryTokenAttribute()));



builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-CSRF-TOKEN";
    options.Cookie.Name = "FitGy.Csrf";
    options.Cookie.HttpOnly = false;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
});


// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

var app = builder.Build();

if (prepareCatalog)
{
    await using var scope = app.Services.CreateAsyncScope();
    var report = await scope.ServiceProvider.GetRequiredService<CatalogAudit>().PrepareAsync();
    Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(report));
    return;
}

if (seedPlanning)
{
    await using var scope = app.Services.CreateAsyncScope();
    var count = await scope.ServiceProvider.GetRequiredService<StarterPlanningRecipes>().AddAsync();
    Console.WriteLine($"Добавлено рецептов для планирования: {count}.");
    return;
}


using (var scope = app.Services.CreateScope())
{
    var roleManager = scope.ServiceProvider
        .GetRequiredService<RoleManager<IdentityRole>>();

    string[] roles = { "Client", "Admin" };

    foreach (var role in roles)
    {
        if (!await roleManager.RoleExistsAsync(role))
        {
            var result = await roleManager.CreateAsync(
                new IdentityRole(role));

            if (!result.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Не удалось создать роль {role}: " +
                    string.Join(", ",
                        result.Errors.Select(e => e.Description)));
            }
        }
    }
}


// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();
app.UseDefaultFiles();
app.UseStaticFiles();

app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapGet("/account/{action}", IResult (string action, IWebHostEnvironment env) =>
    action is "confirm-email" or "change-email" or "reset-password"
        ? Results.File(Path.Combine(env.WebRootPath, "html", "login.html"), "text/html; charset=utf-8")
        : Results.NotFound());

app.Run();
