using FitGy.Data;
using FitGy.Models;
using FitGy.Services;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NUnit.Framework;

namespace FitGy.Tests;

[Category("PostgreSQL")]
public class WorkoutPostgresTests
{
    private static readonly DateOnly Monday = new(2026, 12, 14);
    private FitGyDbContext _db = null!;
    private bool _canDelete;

    [SetUp]
    public async Task CreateIsolatedDatabase()
    {
        var connectionString = Environment.GetEnvironmentVariable("FITGY_WORKOUT_TEST_CONNECTION");
        if (string.IsNullOrWhiteSpace(connectionString))
            Assert.Ignore("Set FITGY_WORKOUT_TEST_CONNECTION to the local postgres maintenance database.");

        var connection = new NpgsqlConnectionStringBuilder(connectionString);
        if (connection.Host is not ("localhost" or "127.0.0.1" or "::1") || connection.Database != "postgres")
            Assert.Fail("Workout tests require a loopback PostgreSQL connection to the postgres maintenance database.");

        connection.Database = $"fitgy_workout_test_{Guid.NewGuid():N}";
        connection.Pooling = false;
        _db = new FitGyDbContext(new DbContextOptionsBuilder<FitGyDbContext>()
            .UseNpgsql(connection.ConnectionString).Options);

        Assert.That(await _db.Database.EnsureCreatedAsync(), Is.True);
        _canDelete = true;
    }

    [TearDown]
    public async Task DeleteIsolatedDatabase()
    {
        if (_db == null)
            return;

        try
        {
            if (_canDelete)
                await _db.Database.EnsureDeletedAsync();
        }
        finally
        {
            await _db.DisposeAsync();
            _db = null!;
            _canDelete = false;
        }
    }

    [Test]
    [Category("Defense")]
    public async Task GeneratorFiltersCatalogRejectsStalePreviewAndPersistsOneProgram()
    {
        await SeedCatalogAsync();
        var selection = new ExerciseSelectionService(_db);
        var settings = await _db.TrainingSettings.SingleAsync();
        var pool = await selection.GetCandidatesAsync(settings, default);
        Assert.That(pool.Select(candidate => candidate.Id), Is.EqualTo(new[] { 11, 12 }));

        var generation = new WorkoutGenerationService(_db, new(), selection);
        var preview = await generation.PreviewAsync("owner", Monday, default, weeks: 1);
        Assert.That(preview.Days.Single(day => day.Type == "Training").Exercises.Select(item => item.ExerciseId),
            Is.EqualTo(new[] { 11, 12 }));
        Assert.That(await _db.WorkoutPrograms.CountAsync(), Is.Zero);

        Assert.ThrowsAsync<GenerationException>(async () =>
            await generation.GenerateAsync("owner", Monday, default, weeks: 1, previewToken: new string('0', 64)));
        Assert.That(await _db.WorkoutPrograms.CountAsync(), Is.Zero);

        var saved = await generation.GenerateAsync("owner", Monday, default, weeks: 1, previewToken: preview.PreviewToken);
        var workout = await _db.Workouts.SingleAsync();
        Assert.That(workout.WorkoutProgramId, Is.EqualTo(saved.ProgramId));
        Assert.That(await _db.PlanWorkouts.OrderBy(row => row.Order).Select(row => row.ExerciseId).ToArrayAsync(),
            Is.EqualTo(new[] { 11, 12 }));

        Assert.ThrowsAsync<GenerationException>(async () =>
            await generation.GenerateAsync("owner", Monday, default, weeks: 1));
        Assert.That(await _db.WorkoutPrograms.CountAsync(), Is.EqualTo(1));
    }

    [Test]
    [Category("Defense")]
    public async Task LiveSessionRestoresPausesUpdatesSetAndReportsOnlyCompletedSets()
    {
        var workout = await GenerateWorkoutAsync();
        var live = new WorkoutLiveService(_db);

        var denied = Assert.ThrowsAsync<WorkoutLiveService.LiveException>(async () =>
            await live.StartOrRestore("other-user", workout.Id, default));
        Assert.That(denied!.Status, Is.EqualTo(404));
        Assert.That(await _db.WorkoutSessions.CountAsync(), Is.Zero);

        await live.StartOrRestore("owner", workout.Id, default);
        await live.StartOrRestore("owner", workout.Id, default);
        var session = await _db.WorkoutSessions.SingleAsync();

        await live.StartRest("owner", session.Id, new(90), default);
        await live.SetPaused("owner", session.Id, true, default);
        Assert.Multiple(() =>
        {
            Assert.That(session.Status, Is.EqualTo("InProgress"));
            Assert.That(session.PausedAtUtc, Is.Not.Null);
            Assert.That(session.RestStartedAtUtc, Is.Null);
        });
        var paused = Assert.ThrowsAsync<WorkoutLiveService.LiveException>(async () =>
            await live.Finish("owner", session.Id, new(null, null), default));
        Assert.That(paused!.Status, Is.EqualTo(409));

        await live.SetPaused("owner", session.Id, false, default);
        await live.UpsertSet("owner", session.Id, 11, 1, new(8, 30, 20, true), default);
        await live.UpsertSet("owner", session.Id, 11, 1, new(6, 35, 25, true), default);
        await live.UpsertSet("owner", session.Id, 11, 2, new(99, 90, 60, false), default);
        Assert.That(await _db.WorkoutSets.CountAsync(), Is.EqualTo(2));

        var statistics = new WorkoutStatisticsService(_db);
        var before = await statistics.GetStatisticsAsync("owner", Monday, Monday, default);
        Assert.That(before.CompletedSets, Is.Zero);

        await live.Finish("owner", session.Id, new(4, "Готово"), default);
        var after = await statistics.GetStatisticsAsync("owner", Monday, Monday, default);
        Assert.Multiple(() =>
        {
            Assert.That(session.CompletionMode, Is.EqualTo("Detailed"));
            Assert.That(after.DetailedCompletions, Is.EqualTo(1));
            Assert.That(after.CompletedSets, Is.EqualTo(1));
            Assert.That(after.CompletedRepetitions, Is.EqualTo(6));
            Assert.That(after.KnownVolumeKg, Is.EqualTo(210m));
        });
    }

    [Test]
    [Category("Defense")]
    public async Task QuickCompletionIsReversibleButDetailedHistoryCannotBeUndone()
    {
        var workout = await GenerateWorkoutAsync();
        var completion = new WorkoutCompletionService(_db);
        var quick = await completion.MarkQuickAsync("owner", workout.Id, default);
        Assert.That(quick.CompletionMode, Is.EqualTo("Quick"));
        Assert.That(await _db.WorkoutResults.CountAsync(), Is.Zero);

        var duplicate = Assert.ThrowsAsync<WorkoutCompletionService.CompletionException>(async () =>
            await completion.MarkQuickAsync("owner", workout.Id, default));
        Assert.That(duplicate!.StatusCode, Is.EqualTo(409));

        await completion.UndoQuickAsync("owner", workout.Id, default);
        Assert.That(await _db.WorkoutSessions.CountAsync(), Is.Zero);

        var live = new WorkoutLiveService(_db);
        await live.StartOrRestore("owner", workout.Id, default);
        var session = await _db.WorkoutSessions.SingleAsync();
        await live.Finish("owner", session.Id, new(null, null), default);
        var forbidden = Assert.ThrowsAsync<WorkoutCompletionService.CompletionException>(async () =>
            await completion.UndoQuickAsync("owner", workout.Id, default));
        Assert.That(forbidden!.StatusCode, Is.EqualTo(409));
        Assert.That(await _db.WorkoutResults.CountAsync(), Is.Zero);
        Assert.That((await _db.WorkoutSessions.SingleAsync()).CompletionMode, Is.EqualTo("Detailed"));
    }

    [Test]
    [Category("Defense")]
    public async Task EditBeforeStartSucceedsButStartedWorkoutRejectsFurtherChanges()
    {
        var workout = await GenerateWorkoutAsync();
        var planId = await _db.PlanWorkouts.Where(row => row.ExerciseId == 11).Select(row => row.Id).SingleAsync();
        var editing = new WorkoutEditingService(_db);

        await editing.ChangeLoadAsync("owner", workout.Id, planId, new(3, 8, 25m, 60, false, null), default);

        var live = new WorkoutLiveService(_db);
        await live.StartOrRestore("owner", workout.Id, default);
        var rejected = Assert.ThrowsAsync<WorkoutEditingService.EditError>(async () =>
            await editing.ChangeLoadAsync("owner", workout.Id, planId, new(4, 12, 35m, 90, false, null), default));

        var plan = await _db.PlanWorkouts.AsNoTracking().SingleAsync(row => row.Id == planId);
        Assert.Multiple(() =>
        {
            Assert.That(rejected!.StatusCode, Is.EqualTo(409));
            Assert.That((plan.Sets, plan.Repetitions, plan.Weight, plan.RestSeconds), Is.EqualTo((3, 8, 25m, 60)));
        });
    }

    [Test]
    [Category("Defense")]
    public async Task ConcurrentStartsKeepOneSession()
    {
        var workout = await GenerateWorkoutAsync();
        var options = new DbContextOptionsBuilder<FitGyDbContext>()
            .UseNpgsql(_db.Database.GetConnectionString()).Options;
        await using var otherDb = new FitGyDbContext(options);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));

        await Task.WhenAll(
            new WorkoutLiveService(_db).StartOrRestore("owner", workout.Id, timeout.Token),
            new WorkoutLiveService(otherDb).StartOrRestore("owner", workout.Id, timeout.Token));

        Assert.That(await _db.WorkoutSessions.CountAsync(row => row.WorkoutId == workout.Id), Is.EqualTo(1));
    }

    private async Task<Workout> GenerateWorkoutAsync()
    {
        await SeedCatalogAsync();
        var generation = new WorkoutGenerationService(_db, new(), new(_db));
        await generation.GenerateAsync("owner", Monday, default, weeks: 1);
        return await _db.Workouts.SingleAsync();
    }

    private async Task SeedCatalogAsync()
    {
        _db.Users.Add(new User { Id = "owner", UserName = "owner", BirthDate = new(2000, 1, 1) });
        _db.TrainingSettings.Add(new TrainingSettings
        {
            UserId = "owner", Goal = "strength", FitnessLevel = "beginner",
            DaysPerWeek = 1, TrainingDays = [1], SessionDurationMinutes = 45,
            EquipmentIds = [5], ExcludedExerciseIds = [13], UpdatedAtUtc = DateTime.UtcNow
        });

        _db.MuscleGroups.AddRange(new MuscleGroup { Id = 2, Name = "Ноги" },
            new MuscleGroup { Id = 3, Name = "Спина" });
        _db.Muscles.AddRange(new Muscle { Id = 21, MuscleGroupId = 2, Name = "Квадрицепс" },
            new Muscle { Id = 31, MuscleGroupId = 3, Name = "Широчайшая мышца" });
        _db.Equipment.AddRange(new Equipment { Id = 5, Name = "Гантели" },
            new Equipment { Id = 6, Name = "Штанга" });

        _db.Exercises.AddRange(
            new Exercise { Id = 11, Name = "Приседание", Status = "active", DifficultyLevel = "beginner", IsBodyweight = true },
            new Exercise { Id = 12, Name = "Тяга гантели", Status = "active", DifficultyLevel = "beginner" },
            new Exercise { Id = 13, Name = "Исключённое", Status = "active", DifficultyLevel = "beginner", IsBodyweight = true },
            new Exercise { Id = 14, Name = "Неактивное", Status = "inactive", DifficultyLevel = "beginner", IsBodyweight = true },
            new Exercise { Id = 15, Name = "Сложное", Status = "active", DifficultyLevel = "advanced", IsBodyweight = true },
            new Exercise { Id = 16, Name = "Тяга штанги", Status = "active", DifficultyLevel = "beginner" });
        _db.ExerciseMuscles.AddRange(Enumerable.Range(11, 6).Select(id =>
            new ExerciseMuscle { ExerciseId = id, MuscleId = id == 11 ? 21 : 31, IsPrimary = true }));
        _db.ExerciseEquipments.AddRange(new ExerciseEquipment { ExerciseId = 12, EquipmentId = 5 },
            new ExerciseEquipment { ExerciseId = 16, EquipmentId = 6 });
        await _db.SaveChangesAsync();
        _db.ChangeTracker.Clear();
    }
}

