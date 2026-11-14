using FitGy.Models;
using Microsoft.EntityFrameworkCore;

namespace FitGy.Data;

public class FitGyDbContext : DbContext
{
    public FitGyDbContext(
        DbContextOptions<FitGyDbContext> options)
        : base(options)
    {
    }

    public DbSet<Exercise> Exercises => Set<Exercise>();
}