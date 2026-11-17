
using FitGy.Models;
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
    public DbSet<Equipment> Equipments => Set<Equipment>();

    public DbSet<WorkoutProgram> WorkoutPrograms => Set<WorkoutProgram>();
    public DbSet<Workout> Workouts => Set<Workout>();
    public DbSet<PlanWorkout> PlanWorkouts => Set<PlanWorkout>();
    public DbSet<WorkoutResult> WorkoutResults => Set<WorkoutResult>();
    public DbSet<WorkoutSession> WorkoutSessions => Set<WorkoutSession>();
    public DbSet<WorkoutSet> WorkoutSets => Set<WorkoutSet>();

    public DbSet<MealPlan> MealPlans => Set<MealPlan>();
    public DbSet<Meal> Meals => Set<Meal>();
    public DbSet<MealItem> MealItems => Set<MealItem>();
    public DbSet<ProductFood> ProductFoods => Set<ProductFood>();

    public DbSet<ProductUnitConversion> ProductUnitConversions
    => Set<ProductUnitConversion>();

    public DbSet<RecipeNutritionCalculation> RecipeNutritionCalculations
        => Set<RecipeNutritionCalculation>();
    public DbSet<RecipePlanningReview> RecipePlanningReviews => Set<RecipePlanningReview>();
    public DbSet<Recept> Recepts => Set<Recept>();

    public DbSet<NutritionSettings> NutritionSettings => Set<NutritionSettings>();
    public DbSet<TrainingSettings> TrainingSettings => Set<TrainingSettings>();
    public DbSet<ProfileUser> ProfileUsers => Set<ProfileUser>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<WorkoutResult>()
    .HasIndex(r => new
    {
        r.WorkoutSessionId,
        r.ExerciseId
    })
    .IsUnique()
    .HasFilter("\"WorkoutSessionId\" IS NOT NULL");


        modelBuilder.Entity<WorkoutResult>()
            .HasOne(r => r.WorkoutSession)
            .WithMany()
            .HasForeignKey(r => r.WorkoutSessionId)
            .OnDelete(DeleteBehavior.Restrict);



        modelBuilder.Entity<WorkoutSet>(entity =>
        {
            entity.HasKey(s => s.Id);

            entity.HasOne(s => s.WorkoutResult)
                .WithMany()
                .HasForeignKey(s => s.WorkoutResultId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.Property(s => s.Weight)
                .HasPrecision(8, 2);

            entity.HasIndex(s => new
            {
                s.WorkoutResultId,
                s.SetNumber
            }).IsUnique();

            entity.ToTable(t =>
            {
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
            entity.HasKey(s => s.Id);

            entity.HasOne(s => s.Workout)
                .WithOne()
                .HasForeignKey<WorkoutSession>(s => s.WorkoutId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(s => s.WorkoutId)
                .IsUnique();

            entity.Property(s => s.Status)
                .IsRequired()
                .HasMaxLength(20);

            entity.Property(s => s.CompletionMode)
                .HasMaxLength(20);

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
            entity.HasOne(s => s.User)
                .WithOne()
                .HasForeignKey<TrainingSettings>(s => s.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.Property(s => s.Goal).IsRequired().HasMaxLength(32);
            entity.Property(s => s.FitnessLevel).IsRequired().HasMaxLength(32);
            entity.Property(s => s.Restrictions).HasColumnType("text[]");
            entity.Property(s => s.EquipmentIds).HasColumnType("integer[]");
            entity.Property(s => s.TrainingDays).HasColumnType("integer[]");
            entity.ToTable(t =>
            {
                t.HasCheckConstraint("CK_TrainingSettings_DaysPerWeek", "\"DaysPerWeek\" BETWEEN 1 AND 7");
                t.HasCheckConstraint("CK_TrainingSettings_SessionDuration", "\"SessionDurationMinutes\" BETWEEN 15 AND 180");
            });
        });

        modelBuilder.Entity<NutritionSettings>(entity =>
        {
            entity.HasKey(settings => settings.UserId);
            entity.HasOne(settings => settings.User)
                .WithOne()
                .HasForeignKey<NutritionSettings>(settings => settings.UserId);
        });

        modelBuilder.Entity<ProductUnitConversion>(entity =>
        {
            entity.HasKey(x => x.Id);

            entity.Property(x => x.Unit)
                .IsRequired()
                .HasMaxLength(50);

            entity.Property(x => x.GramsPerUnit)
                .HasPrecision(12, 4);

            entity.HasOne(x => x.ProductFood)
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
            entity.HasKey(x => x.Id);

            entity.HasOne(x => x.Recept)
                .WithOne()
                .HasForeignKey<RecipeNutritionCalculation>(x => x.ReceptId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(x => x.ReceptId)
                .IsUnique();

            entity.Property(x => x.Calories).HasPrecision(12, 4);
            entity.Property(x => x.Proteins).HasPrecision(12, 4);
            entity.Property(x => x.Fats).HasPrecision(12, 4);
            entity.Property(x => x.Carbohydrates).HasPrecision(12, 4);

            entity.Property(x => x.Status)
                .IsRequired()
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
            .HasOne(p => p.User)
            .WithMany()
            .HasForeignKey(p => p.UserId)
            .OnDelete(DeleteBehavior.Restrict);


        modelBuilder.Entity<WorkoutProgram>(entity =>
        {
            entity.HasOne(p => p.User)
                .WithMany()
                .HasForeignKey(p => p.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(p => p.UserId);

            entity.Property(p => p.UserId)
                .IsRequired();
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
            .HasOne(i => i.Meal)
            .WithMany()
            .HasForeignKey(i => i.MealId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Meal>()
            .HasOne(m => m.MealPlan)
            .WithMany()
            .HasForeignKey(m => m.MealPlanId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Workout>()
            .HasOne(w => w.WorkoutProgram)
            .WithMany()
            .HasForeignKey(w => w.WorkoutProgramId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<PlanWorkout>(entity =>
        {
            entity.HasOne(p => p.Workout)
                .WithMany()
                .HasForeignKey(p => p.WorkoutId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(p => p.Exercise)
                .WithMany()
                .HasForeignKey(p => p.ExerciseId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.Property(p => p.Weight)
                .HasPrecision(8, 2);

            entity.Property(p => p.RestSeconds)
                .HasDefaultValue(90);

            entity.Property(p => p.Notes)
                .HasMaxLength(1000);

            entity.HasIndex(p => new
            {
                p.WorkoutId,
                p.Order
            });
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
            entity.HasOne(x => x.Exercise).WithMany(x => x.ExerciseMuscles)
                .HasForeignKey(x => x.ExerciseId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.Muscle).WithMany()
                .HasForeignKey(x => x.MuscleId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.MuscleId, x.IsPrimary });
        });

        modelBuilder.Entity<ExerciseEquipment>(entity =>
        {
            entity.HasKey(x => new { x.ExerciseId, x.EquipmentId });
            entity.HasOne(x => x.Exercise).WithMany(x => x.ExerciseEquipments)
                .HasForeignKey(x => x.ExerciseId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.Equipment).WithMany()
                .HasForeignKey(x => x.EquipmentId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => x.EquipmentId);
        });

        modelBuilder.Entity<Equipment>()
            .ToTable("Equipment");

        modelBuilder.Entity<ProfileUser>()
            .HasOne(p => p.User)
            .WithOne()
            .HasForeignKey<ProfileUser>(p => p.UserId);

        modelBuilder.Entity<ProfileUser>()
            .HasIndex(p => p.UserId)
            .IsUnique();

        modelBuilder.Entity<ProfileUser>()
            .Property(p => p.Height)
            .HasPrecision(6, 2);

        modelBuilder.Entity<ProfileUser>()
            .Property(p => p.Weight)
            .HasPrecision(6, 2);

        modelBuilder.Entity<WorkoutResult>()
            .Property(r => r.Weight)
            .HasPrecision(8, 2);
    }
}
