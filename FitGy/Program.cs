using FitGy.Data;
using FitGy.Models;
using FitGy.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.AspNetCore.Mvc;

var builder = WebApplication.CreateBuilder(args);
var services = builder.Services;

services.AddDbContext<FitGyDbContext>(options =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("DefaultConnection")));

services.Configure<AccountEmailOptions>(
    builder.Configuration.GetSection("AccountEmail"));

services.AddScoped<AccountEmail>();

services.AddSingleton<WorkoutSchedulingService>();
services.AddSingleton<WorkoutCalendarService>();
services.AddSingleton<WorkoutProgressionRules>();
services.AddScoped<ExerciseSelectionService>();
services.AddScoped<WorkoutGenerationService>();
services.AddScoped<WorkoutEditingService>();
services.AddScoped<WorkoutCompletionService>();
services.AddScoped<WorkoutLiveService>();
services.AddScoped<WorkoutProgressionService>();
services.AddScoped<WorkoutRecoveryService>();
services.AddScoped<WorkoutTemplateService>();
services.AddScoped<WorkoutStatisticsService>();

services.AddScoped<CalorieCalculationService>();
services.AddScoped<IngredientWeightService>();
services.AddScoped<RecipeNutritionService>();
services.AddScoped<RecipePlanningService>();
services.AddScoped<MealSnapshotHydrator>();
services.AddScoped<NutritionProgressService>();
services.AddSingleton<MealPlanBuilder>();

services.AddScoped<DashboardService>();

services.AddIdentity<User, IdentityRole>(options =>
{
    options.Password.RequiredLength = 8;
    options.User.RequireUniqueEmail = true;
})
.AddEntityFrameworkStores<FitGyDbContext>()
.AddDefaultTokenProviders();

services.AddControllersWithViews(options =>
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));

services.AddAntiforgery(options =>
{
    options.HeaderName = "X-CSRF-TOKEN";
    options.Cookie.Name = "FitGy.Csrf";
    options.Cookie.HttpOnly = false;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
});

var app = builder.Build();

app.UseHttpsRedirection();
app.UseDefaultFiles();

var contentTypeProvider = new FileExtensionContentTypeProvider();

contentTypeProvider.Mappings[".glb"] = "model/gltf-binary";
contentTypeProvider.Mappings[".gltf"] = "model/gltf+json";

app.UseStaticFiles(new StaticFileOptions
{
    ContentTypeProvider = contentTypeProvider
});

app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.MapGet("/account/{action}", IResult (string action, IWebHostEnvironment env) =>
    action is "confirm-email" or "change-email" or "reset-password"
        ? Results.File(
            Path.Combine(env.WebRootPath, "html", "login.html"),
            "text/html; charset=utf-8")
        : Results.NotFound());

app.Run();
