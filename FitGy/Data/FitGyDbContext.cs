using FitGy.Models;
using FitGy.Models.Nutrition;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace FitGy.Data;

public class FitGyDbContext : IdentityDbContext<User>
{
    public FitGyDbContext(DbContextOptions<FitGyDbContext> options)
        : base(options)
    {
    }

    public DbSet<RecipeIngredient> RecipeIngredients => Set<RecipeIngredient>();
    public DbSet<Exercise> Exercises => Set<Exercise>();
    public DbSet<ExerciseMuscle> ExerciseMuscles => Set<ExerciseMuscle>();
    public DbSet<ExerciseEquipment> ExerciseEquipments => Set<ExerciseEquipment>();
    public DbSet<MuscleGroup> MuscleGroups => Set<MuscleGroup>();
    public DbSet<Muscle> Muscles => Set<Muscle>();
    public DbSet<MuscleModelMapping> MuscleModelMappings => Set<MuscleModelMapping>();
    public DbSet<Equipment> Equipments => Set<Equipment>();

    public DbSet<BodyMeasurement> BodyMeasurements => Set<BodyMeasurement>();

    public DbSet<WorkoutProgram> WorkoutPrograms => Set<WorkoutProgram>();
    public DbSet<Workout> Workouts => Set<Workout>();
    public DbSet<PlanWorkout> PlanWorkouts => Set<PlanWorkout>();
    public DbSet<WorkoutResult> WorkoutResults => Set<WorkoutResult>();
    public DbSet<WorkoutSession> WorkoutSessions => Set<WorkoutSession>();
    public DbSet<WorkoutSet> WorkoutSets => Set<WorkoutSet>();
    public DbSet<WorkoutTemplate> WorkoutTemplates => Set<WorkoutTemplate>();
    public DbSet<WorkoutTemplateExercise> WorkoutTemplateExercises => Set<WorkoutTemplateExercise>();

    public DbSet<MealPlan> MealPlans => Set<MealPlan>();
    public DbSet<Meal> Meals => Set<Meal>();
    public DbSet<MealItem> MealItems => Set<MealItem>();
    public DbSet<ProductFood> ProductFoods => Set<ProductFood>();

    public DbSet<ProductUnitConversion> ProductUnitConversions => Set<ProductUnitConversion>();

    public DbSet<RecipeNutritionCalculation> RecipeNutritionCalculations => Set<RecipeNutritionCalculation>();
    public DbSet<RecipePlanningReview> RecipePlanningReviews => Set<RecipePlanningReview>();
    public DbSet<Recept> Recepts => Set<Recept>();

    public DbSet<NutritionSettings> NutritionSettings => Set<NutritionSettings>();
    public DbSet<TrainingSettings> TrainingSettings => Set<TrainingSettings>();
    public DbSet<ProfileUser> ProfileUsers => Set<ProfileUser>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<User>().HasIndex(u => u.NormalizedEmail)
            .HasDatabaseName("EmailIndex").IsUnique();

        modelBuilder.Entity<BodyMeasurement>(entity =>
        {
            entity.Property(x => x.WeightKg).HasPrecision(6, 2);
            entity.Property(x => x.ChestCm).HasPrecision(6, 2);
            entity.Property(x => x.WaistCm).HasPrecision(6, 2);
            entity.Property(x => x.HipsCm).HasPrecision(6, 2);
            entity.Property(x => x.BicepsCm).HasPrecision(6, 2);
            entity.Property(x => x.ThighCm).HasPrecision(6, 2);
            entity.Property(x => x.NeckCm).HasPrecision(6, 2);
            entity.HasOne<User>().WithMany()
                .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.Property(x => x.Notes).HasMaxLength(500);
            entity.HasIndex(x => new { x.UserId, x.Date }).IsUnique();
            entity.ToTable(t =>
            {
                t.HasCheckConstraint("CK_BodyMeasurements_Weight", "\"WeightKg\" IS NULL OR \"WeightKg\" BETWEEN 20 AND 500");
                t.HasCheckConstraint("CK_BodyMeasurements_Chest", "\"ChestCm\" IS NULL OR \"ChestCm\" BETWEEN 20 AND 250");
                t.HasCheckConstraint("CK_BodyMeasurements_Waist", "\"WaistCm\" IS NULL OR \"WaistCm\" BETWEEN 20 AND 250");
                t.HasCheckConstraint("CK_BodyMeasurements_Hips", "\"HipsCm\" IS NULL OR \"HipsCm\" BETWEEN 20 AND 300");
                t.HasCheckConstraint("CK_BodyMeasurements_Biceps", "\"BicepsCm\" IS NULL OR \"BicepsCm\" BETWEEN 10 AND 100");
                t.HasCheckConstraint("CK_BodyMeasurements_Thigh", "\"ThighCm\" IS NULL OR \"ThighCm\" BETWEEN 10 AND 150");
                t.HasCheckConstraint("CK_BodyMeasurements_Neck", "\"NeckCm\" IS NULL OR \"NeckCm\" BETWEEN 10 AND 100");
            });
        });

        modelBuilder.Entity<WorkoutTemplate>(entity =>
        {
            entity.Property(t => t.Name).HasMaxLength(120);
            entity.Property(t => t.Goal).HasMaxLength(100);
            entity.HasOne<User>().WithMany()
                .HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(t => new { t.UserId, t.CreatedAtUtc });
        });

        modelBuilder.Entity<WorkoutTemplateExercise>(entity =>
        {
            entity.Property(x => x.Weight).HasPrecision(8, 2);
            entity.HasOne<WorkoutTemplate>().WithMany(t => t.Exercises)
                .HasForeignKey(e => e.WorkoutTemplateId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Exercise).WithMany()
                .HasForeignKey(e => e.ExerciseId).OnDelete(DeleteBehavior.Restrict);
            entity.Property(e => e.Notes).HasMaxLength(1000);
            entity.HasIndex(e => new { e.WorkoutTemplateId, e.Order }).IsUnique();
            entity.HasIndex(e => new { e.WorkoutTemplateId, e.ExerciseId }).IsUnique();
            entity.ToTable(t =>
            {
                t.HasCheckConstraint("CK_WorkoutTemplateExercises_Sets", "\"Sets\" BETWEEN 1 AND 20");
                t.HasCheckConstraint("CK_WorkoutTemplateExercises_Repetitions", "\"Repetitions\" BETWEEN 0 AND 1000");
                t.HasCheckConstraint("CK_WorkoutTemplateExercises_Rest", "\"RestSeconds\" BETWEEN 0 AND 3600");
                t.HasCheckConstraint("CK_WorkoutTemplateExercises_Weight", "\"Weight\" IS NULL OR \"Weight\" >= 0");
                t.HasCheckConstraint("CK_WorkoutTemplateExercises_Range",
                    """("RepetitionsMax" IS NULL OR "RepetitionsMax" BETWEEN "Repetitions" AND 1000) AND ("RepsInReserve" IS NULL OR "RepsInReserve" BETWEEN 0 AND 20)""");
            });
        });

        modelBuilder.Entity<WorkoutResult>(entity =>
        {
            entity.Property(x => x.Weight).HasPrecision(8, 2);
        });

        modelBuilder.Entity<WorkoutResult>()
    .HasIndex(r => new
    {
        r.WorkoutSessionId,
        r.ExerciseId
    })
    .IsUnique()
    .HasFilter("\"WorkoutSessionId\" IS NOT NULL");

        modelBuilder.Entity<WorkoutResult>()
            .HasOne<WorkoutSession>()
            .WithMany()
            .HasForeignKey(r => new { r.WorkoutSessionId, r.WorkoutId })
            .HasPrincipalKey(s => new { s.Id, s.WorkoutId })
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<WorkoutSet>(entity =>
        {
            entity.Property(x => x.Weight).HasPrecision(8, 2);

            entity.HasOne<WorkoutResult>()
                .WithMany()
                .HasForeignKey(s => s.WorkoutResultId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(s => new
            {
                s.WorkoutResultId,
                s.SetNumber
            }).IsUnique();

            entity.ToTable(t =>
            {
                t.HasCheckConstraint("CK_WorkoutSets_RIR", "\"RepsInReserve\" BETWEEN 0 AND 20");
                t.HasCheckConstraint(
                    "CK_WorkoutSets_SetNumber",
                    "\"SetNumber\" > 0");

                t.HasCheckConstraint(
                    "CK_WorkoutSets_Repetitions",
                    "\"Repetitions\" >= 0");

                t.HasCheckConstraint(
                    "CK_WorkoutSets_Weight",
                    "\"Weight\" IS NULL OR \"Weight\" >= 0");

                t.HasCheckConstraint(
                    "CK_WorkoutSets_Duration",
                    "\"DurationSeconds\" IS NULL OR \"DurationSeconds\" >= 0");
            });
        });

        modelBuilder.Entity<WorkoutSession>(entity =>
        {

            entity.HasOne(s => s.Workout)
                .WithOne()
                .HasForeignKey<WorkoutSession>(s => s.WorkoutId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.Property(s => s.Status)
                .HasMaxLength(20);

            entity.Property(s => s.CompletionMode)
                .HasMaxLength(20);

            entity.Property(s => s.Feedback)
                .HasMaxLength(1000);

            entity.ToTable(t =>
            {
                t.HasCheckConstraint("CK_WorkoutSessions_Paused",
                    "\"PausedAtUtc\" IS NULL OR (\"Status\" = 'InProgress' AND \"CompletedAtUtc\" IS NULL)");
                t.HasCheckConstraint("CK_WorkoutSessions_TotalPausedSeconds",
                    "\"TotalPausedSeconds\" >= 0");
                t.HasCheckConstraint("CK_WorkoutSessions_RestDuration",
                    "\"RestDurationSeconds\" IS NULL OR \"RestDurationSeconds\" BETWEEN 0 AND 3600");
                t.HasCheckConstraint("CK_WorkoutSessions_RestState",
                    "(\"RestStartedAtUtc\" IS NULL AND \"RestDurationSeconds\" IS NULL) OR " +
                    "(\"RestStartedAtUtc\" IS NOT NULL AND \"RestDurationSeconds\" IS NOT NULL AND \"Status\" = 'InProgress')");
                t.HasCheckConstraint("CK_WorkoutSessions_Rating",
                    "\"Rating\" IS NULL OR \"Rating\" BETWEEN 1 AND 5");
            });

            entity.ToTable(t => t.HasCheckConstraint(
                "CK_WorkoutSessions_CompletionMode",
                "\"CompletionMode\" IS NULL OR " +
                "(\"Status\" = 'Completed' AND \"CompletionMode\" IN ('Quick', 'Detailed'))"));

            entity.ToTable(t => t.HasCheckConstraint(
                "CK_WorkoutSessions_Status",
                """
        ("Status" = 'InProgress' AND "CompletedAtUtc" IS NULL)
        OR
        ("Status" = 'Completed' AND "CompletedAtUtc" IS NOT NULL)
        """));
        });

        modelBuilder.Entity<Meal>().ToTable(table => table.HasCheckConstraint(
            "CK_Meals_ConsumptionStatus",
            "\"ConsumptionStatus\" IN ('planned', 'eaten', 'skipped') AND " +
            "((\"ConsumptionStatus\" = 'planned' AND \"MarkedAtUtc\" IS NULL) OR " +
            "(\"ConsumptionStatus\" <> 'planned' AND \"MarkedAtUtc\" IS NOT NULL))"));

        modelBuilder.Entity<RecipePlanningReview>(entity =>
        {
            entity.HasKey(review => review.ReceptId);
            entity.HasOne(review => review.Recept)
                .WithOne()
                .HasForeignKey<RecipePlanningReview>(review => review.ReceptId);
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_RecipePlanningReviews_PositiveYield", "\"CookedYieldGrams\" > 0"));
        });

        modelBuilder.Entity<TrainingSettings>(entity =>
        {
            entity.HasKey(s => s.UserId);
            entity.HasOne<User>()
                .WithOne()
                .HasForeignKey<TrainingSettings>(s => s.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.Property(s => s.Goal).HasMaxLength(32);
            entity.Property(s => s.FitnessLevel).HasMaxLength(32);
            entity.Property(s => s.TrainingLocation).HasMaxLength(4);
            entity.Property(s => s.Restrictions).HasColumnType("text[]");
            entity.Property(s => s.EquipmentIds).HasColumnType("integer[]");
            entity.Property(s => s.TrainingDays).HasColumnType("integer[]");
            entity.ToTable(t =>
            {
                t.HasCheckConstraint("CK_TrainingSettings_DaysPerWeek", "\"DaysPerWeek\" BETWEEN 1 AND 7");
                t.HasCheckConstraint("CK_TrainingSettings_SessionDuration", "\"SessionDurationMinutes\" BETWEEN 15 AND 180");
                t.HasCheckConstraint("CK_TrainingSettings_TrainingLocation", "\"TrainingLocation\" IN ('home', 'gym')");
            });
        });

        modelBuilder.Entity<NutritionSettings>(entity =>
        {
            entity.HasKey(settings => settings.UserId);
            entity.HasOne<User>()
                .WithOne()
                .HasForeignKey<NutritionSettings>(settings => settings.UserId);
        });

        modelBuilder.Entity<ProductUnitConversion>(entity =>
        {

            entity.Property(x => x.Unit)
                .HasMaxLength(50);

            entity.Property(x => x.GramsPerUnit)
                .HasPrecision(12, 4);

            entity.HasOne<ProductFood>()
                .WithMany()
                .HasForeignKey(x => x.ProductFoodId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(x => new { x.ProductFoodId, x.Unit })
                .IsUnique();

            entity.ToTable(t => t.HasCheckConstraint(
                "CK_ProductUnitConversions_GramsPerUnit_Positive",
                "\"GramsPerUnit\" > 0"));
        });

        modelBuilder.Entity<RecipeNutritionCalculation>(entity =>
        {

            entity.HasOne<Recept>()
                .WithOne()
                .HasForeignKey<RecipeNutritionCalculation>(x => x.ReceptId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.Property(x => x.Calories).HasPrecision(12, 4);
            entity.Property(x => x.Proteins).HasPrecision(12, 4);
            entity.Property(x => x.Fats).HasPrecision(12, 4);
            entity.Property(x => x.Carbohydrates).HasPrecision(12, 4);

            entity.Property(x => x.Status)
                .HasMaxLength(20);

            entity.ToTable(t =>
            {
                t.HasCheckConstraint(
                    "CK_RecipeNutritionCalculations_Status",
                    "\"Status\" IN ('Complete', 'Partial', 'Unavailable')");

                t.HasCheckConstraint(
                    "CK_RecipeNutritionCalculations_IngredientCounts",
                    "\"TotalIngredients\" >= 0 AND " +
                    "\"CalculatedIngredients\" >= 0 AND " +
                    "\"CalculatedIngredients\" <= \"TotalIngredients\"");
            });
        });

        modelBuilder.Entity<Recept>()
        .ToTable(t => t.HasCheckConstraint(
            "CK_Recepts_Servings_Positive",
            "\"Servings\" IS NULL OR \"Servings\" > 0"));

        modelBuilder.Entity<Recept>()
            .HasIndex(r => r.SourceLink)
            .IsUnique();

        modelBuilder.Entity<MealItem>()
            .ToTable(t => t.HasCheckConstraint(
                "CK_MealItems_ExactlyOneSource",
                """
        ("ProductFoodId" IS NOT NULL AND "ReceptId" IS NULL)
        OR
        ("ProductFoodId" IS NULL AND "ReceptId" IS NOT NULL)
        """));

        modelBuilder.Entity<RecipeIngredient>()
            .HasOne(i => i.Recept)
            .WithMany(r => r.Ingredients)
            .HasForeignKey(i => i.ReceptId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<RecipeIngredient>()
            .HasOne(i => i.ProductFood)
            .WithMany()
            .HasForeignKey(i => i.ProductFoodId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<MealPlan>()
            .HasOne<User>()
            .WithMany()
            .HasForeignKey(p => p.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<MealPlan>()
            .HasIndex(p => new { p.UserId, p.GenerationKey }).IsUnique();

        modelBuilder.Entity<WorkoutProgram>(entity =>
        {
            entity.ToTable(t => t.HasCheckConstraint("CK_WorkoutPrograms_Period", "\"StartDate\" <= \"EndDate\""));
            entity.HasOne<User>()
                .WithMany()
                .HasForeignKey(p => p.UserId)
                .OnDelete(DeleteBehavior.Restrict);

        });

        modelBuilder.Entity<MuscleModelMapping>(entity =>
        {
            entity.HasKey(x => x.ObjectName);
            entity.Property(x => x.ObjectName).HasMaxLength(80);
            entity.HasOne(x => x.Muscle).WithMany()
                .HasForeignKey(x => x.MuscleId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Muscle>()
            .HasOne(m => m.MuscleGroup)
            .WithMany()
            .HasForeignKey(m => m.MuscleGroupId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<MealItem>()
            .HasOne(i => i.ProductFood)
            .WithMany()
            .HasForeignKey(i => i.ProductFoodId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<MealItem>()
            .HasOne(i => i.Recept)
            .WithMany()
            .HasForeignKey(i => i.ReceptId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<MealItem>()
            .HasOne<Meal>()
            .WithMany()
            .HasForeignKey(i => i.MealId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Meal>()
            .HasOne<MealPlan>()
            .WithMany()
            .HasForeignKey(m => m.MealPlanId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Meal>()
            .HasIndex(m => new { m.MealPlanId, m.Date, m.MealType, m.Time }).IsUnique();

        modelBuilder.Entity<Workout>()
            .HasOne(w => w.WorkoutProgram)
            .WithMany()
            .HasForeignKey(w => w.WorkoutProgramId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Workout>()
            .HasIndex(w => new { w.WorkoutProgramId, w.Date }).IsUnique();

        modelBuilder.Entity<PlanWorkout>(entity =>
        {
            entity.Property(x => x.Weight).HasPrecision(8, 2);
            entity.ToTable(t =>
            {
                t.HasCheckConstraint("CK_PlanWorkouts_Order", "\"Order\" > 0");
                t.HasCheckConstraint("CK_PlanWorkouts_Load", """
                    "Sets" BETWEEN 1 AND 20 AND "Repetitions" BETWEEN 0 AND 1000
                    AND "RestSeconds" BETWEEN 0 AND 3600 AND ("Weight" IS NULL OR "Weight" >= 0)
                    AND ("RepetitionsMax" IS NULL OR "RepetitionsMax" BETWEEN "Repetitions" AND 1000)
                    AND ("RepsInReserve" IS NULL OR "RepsInReserve" BETWEEN 0 AND 20)
                    """);
            });
            entity.HasIndex(p => new { p.WorkoutId, p.ExerciseId }).IsUnique();
            entity.HasOne(p => p.Workout)
                .WithMany()
                .HasForeignKey(p => p.WorkoutId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(p => p.Exercise)
                .WithMany()
                .HasForeignKey(p => p.ExerciseId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.Property(p => p.RestSeconds)
                .HasDefaultValue(90);

            entity.Property(p => p.Notes)
                .HasMaxLength(1000);

            entity.HasIndex(p => new
            {
                p.WorkoutId,
                p.Order
            }).IsUnique();
        });

        modelBuilder.Entity<WorkoutResult>()
            .HasOne(r => r.Workout)
            .WithMany()
            .HasForeignKey(r => r.WorkoutId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<WorkoutResult>()
            .HasOne(r => r.Exercise)
            .WithMany()
            .HasForeignKey(r => r.ExerciseId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Exercise>(entity =>
        {
            entity.Property(x => x.Name).HasMaxLength(200).IsRequired();
            entity.Property(x => x.DifficultyLevel).HasMaxLength(60);
            entity.Property(x => x.Status).HasMaxLength(60);
            entity.Property(x => x.MovementType).HasMaxLength(60);
            entity.Property(x => x.LoadType).HasMaxLength(60);
            entity.HasIndex(x => x.Name);
        });

        modelBuilder.Entity<ExerciseMuscle>(entity =>
        {
            entity.HasKey(x => new { x.ExerciseId, x.MuscleId });
            entity.HasOne<Exercise>().WithMany(x => x.ExerciseMuscles)
                .HasForeignKey(x => x.ExerciseId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.Muscle).WithMany()
                .HasForeignKey(x => x.MuscleId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.MuscleId, x.IsPrimary });
        });

        modelBuilder.Entity<ExerciseEquipment>(entity =>
        {
            entity.HasKey(x => new { x.ExerciseId, x.EquipmentId });
            entity.HasOne<Exercise>().WithMany(x => x.ExerciseEquipments)
                .HasForeignKey(x => x.ExerciseId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.Equipment).WithMany()
                .HasForeignKey(x => x.EquipmentId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Equipment>()
            .ToTable("Equipment");

        modelBuilder.Entity<ProfileUser>(entity =>
        {
            entity.Property(x => x.Weight).HasPrecision(6, 2);
            entity.Property(x => x.Height).HasPrecision(6, 2);
        });

        modelBuilder.Entity<ProfileUser>()
            .HasOne(p => p.User)
            .WithOne()
            .HasForeignKey<ProfileUser>(p => p.UserId);

    }
}
