using Microsoft.EntityFrameworkCore;

namespace TwoWatch.Data;

public class AccessCode
{
    public int Id { get; set; }
    public required byte[] Hash { get; set; }
    public required byte[] Salt { get; set; }
    public int Iterations { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class RoomSave
{
    public int Id { get; set; } = 1;
    public string QueueJson { get; set; } = "[]";
    public int Index { get; set; } = -1;
}

public class AppDb(DbContextOptions<AppDb> options) : DbContext(options)
{
    public DbSet<AccessCode> AccessCodes => Set<AccessCode>();
    public DbSet<RoomSave> RoomSaves => Set<RoomSave>();
}
