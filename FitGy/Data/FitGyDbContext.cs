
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
    public DbSet<Recept> Recepts => Set<Recept>();

    public DbSet<ProfileUser> ProfileUsers => Set<ProfileUser>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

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
