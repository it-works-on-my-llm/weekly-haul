using System.Security.Cryptography;
using System.Text;

namespace PullList.Data.Tests;

public sealed class ShippedMigrationTests
{
    // SHA-256 of each shipped migration's SQL text, with \n line endings.
    private static readonly string[] Pinned =
    [
        "1051d0ab7b9a7ab3d5f8dd1f517e94441f2d97a5a793e7d43ca38851b581c318", // v1 "schema v1"
    ];

    [Fact]
    public void Shipped_migrations_are_unchanged()
    {
        Assert.True(Pinned.Length == UserSchema.Migrations.Count, "Pin the checksum of every migration here when it ships.");
        for (int i = 0; i < Pinned.Length; i++)
        {
            string text = UserSchema.Migrations[i].Sql.Text.Replace("\r\n", "\n", StringComparison.Ordinal);
            string actual = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
            Assert.True(actual == Pinned[i], $"Shipped migrations must never change; add a new migration instead. (v{i + 1} is now {actual})");
        }
    }
}
