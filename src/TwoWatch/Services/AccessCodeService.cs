using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using TwoWatch.Data;

namespace TwoWatch.Services;

/// <summary>Guarda y verifica el código de acceso. Solo se persiste un hash PBKDF2 con sal.</summary>
public class AccessCodeService(AppDb db)
{
    private const int Iterations = 210_000;

    public static string Normalize(string code) => code.Trim().ToUpperInvariant();

    private static byte[] Derive(string code, byte[] salt, int iterations) =>
        Rfc2898DeriveBytes.Pbkdf2(Normalize(code), salt, iterations, HashAlgorithmName.SHA256, 32);

    public async Task<bool> VerifyAsync(string code, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(code) || code.Length > 64) return false;
        var ok = false;
        foreach (var c in await db.AccessCodes.AsNoTracking().ToListAsync(ct))
            ok |= CryptographicOperations.FixedTimeEquals(Derive(code, c.Salt, c.Iterations), c.Hash);
        return ok;
    }

    /// <summary>Sustituye todos los códigos por el indicado (si ya es el vigente no hace nada).</summary>
    public async Task<bool> SetAsync(string code, CancellationToken ct = default)
    {
        if (await VerifyAsync(code, ct) && await db.AccessCodes.CountAsync(ct) == 1) return false;
        var salt = RandomNumberGenerator.GetBytes(16);
        db.AccessCodes.RemoveRange(db.AccessCodes);
        db.AccessCodes.Add(new AccessCode { Salt = salt, Iterations = Iterations, Hash = Derive(code, salt, Iterations) });
        await db.SaveChangesAsync(ct);
        return true;
    }

    public Task<bool> AnyAsync(CancellationToken ct = default) => db.AccessCodes.AnyAsync(ct);
}
