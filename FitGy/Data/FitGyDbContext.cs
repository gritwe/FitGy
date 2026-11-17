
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
    public DbSet<MuscleGroup> MuscleGroups => Set<MuscleGroup>();
    public DbSet<Muscle> Muscles => Set<Muscle>();
    public DbSet<Equipment> Equipments => Set<Equipment>();

    public DbSet<WorkoutProgram> WorkoutPrograms => Set<WorkoutProgram>();
    public DbSet<Workout> Workouts => Set<Workout>();
    public DbSet<PlanWorkout> PlanWorkouts => Set<PlanWorkout>();
    public DbSet<WorkoutResult> WorkoutResults => Set<WorkoutResult>();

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
    public DbSet<ProfileUser> ProfileUsers => Set<ProfileUser>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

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

        modelBuilder.Entity<PlanWorkout>()
            .HasOne(p => p.Workout)
            .WithMany()
            .HasForeignKey(p => p.WorkoutId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<PlanWorkout>()
            .HasOne(p => p.Exercise)
            .WithMany()
            .HasForeignKey(p => p.ExerciseId)
            .OnDelete(DeleteBehavior.Restrict);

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

        modelBuilder.Entity<PlanWorkout>()
            .Property(p => p.Weight)
            .HasPrecision(8, 2);

        modelBuilder.Entity<WorkoutResult>()
            .Property(r => r.Weight)
            .HasPrecision(8, 2);
    }
}
