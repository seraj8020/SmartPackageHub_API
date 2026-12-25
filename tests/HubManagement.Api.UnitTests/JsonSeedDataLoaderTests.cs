using SmartPackageHub.HubManagement.Api;

namespace HubManagement.Api.UnitTests;

public sealed class JsonSeedDataLoaderTests
{
    [Fact]
    public void LoadSeedData_ConvertsPostgresBoolNumericStringAndUtcDates()
    {
        var blank = new SeedRow();
        Assert.False(blank.Active);
        var path = Path.Combine(Path.GetTempPath(), "sph-seed-" + Guid.NewGuid().ToString("N") + ".json");
        File.WriteAllText(path, """
            [
              { "name": 42, "active": "t", "receivedAt": "2026-01-02T03:04:05+05:30" },
              { "name": "plain", "active": "f", "receivedAt": "2026-02-03T00:00:00Z" }
            ]
            """);
        try
        {
            var rows = JsonSeedDataLoader.LoadSeedData<SeedRow>(path);
            Assert.Equal(2, rows.Count);
            Assert.Equal("42", rows[0].Name);
            Assert.True(rows[0].Active);
            Assert.Equal(DateTimeKind.Utc, rows[0].ReceivedAt.Kind);
            Assert.False(rows[1].Active);

            Assert.Empty(JsonSeedDataLoader.LoadSeedData<SeedRow>(path + ".missing"));
            File.WriteAllText(path, "{");
            Assert.Empty(JsonSeedDataLoader.LoadSeedData<SeedRow>(path));
        }
        finally
        {
            if (File.Exists(path))
                File.Delete(path);
        }
    }

    [Fact]
    public void LoadMultipleSeedData_ReadsMappedFilesAndSkipsMissingOnes()
    {
        var directory = Path.Combine(Path.GetTempPath(), "sph-seed-dir-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            File.WriteAllText(Path.Combine(directory, "rows.json"), """[{ "name": "one", "active": true, "receivedAt": "2026-03-04" }]""");
            File.WriteAllText(Path.Combine(directory, "broken.json"), "nope");
            var loaded = JsonSeedDataLoader.LoadMultipleSeedData(directory, new Dictionary<string, Type>(StringComparer.Ordinal)
            {
                ["rows.json"] = typeof(SeedRow),
                ["missing.json"] = typeof(SeedRow),
                ["broken.json"] = typeof(SeedRow),
            });

            Assert.Single(loaded["rows"]);
            Assert.Empty(JsonSeedDataLoader.LoadMultipleSeedData(directory + "-missing", new Dictionary<string, Type>(StringComparer.Ordinal)));
            File.WriteAllText(Path.Combine(directory, "tokens.json"), """
                [
                  { "name": 7, "active": 1, "receivedAt": "2026-04-05T00:00:00" },
                  { "name": "two", "active": "yes", "receivedAt": null }
                ]
                """);
            var tokens = JsonSeedDataLoader.LoadMultipleSeedData(directory, new Dictionary<string, Type>(StringComparer.Ordinal)
            {
                ["tokens.json"] = typeof(SeedRow),
            });
            Assert.Equal(2, tokens["tokens"].Count);
            File.WriteAllText(Path.Combine(directory, "bad-date.json"), """[{ "name": "x", "active": true, "receivedAt": "not-a-date" }]""");
            Assert.Empty(JsonSeedDataLoader.LoadSeedData<SeedRow>(Path.Combine(directory, "bad-date.json")));
            File.WriteAllText(Path.Combine(directory, "bad-bool.json"), """[{ "name": "x", "active": [], "receivedAt": "2026-04-05" }]""");
            Assert.Empty(JsonSeedDataLoader.LoadSeedData<SeedRow>(Path.Combine(directory, "bad-bool.json")));
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }

    private sealed class SeedRow
    {
        public SeedRow()
        {
            Name = string.Empty;
            Active = false;
            ReceivedAt = DateTime.UnixEpoch;
        }

        public string Name { get; set; }
        public bool Active { get; set; }
        public DateTime ReceivedAt { get; set; }
    }
}
