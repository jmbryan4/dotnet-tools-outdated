using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DotNetToolsOutdated.JsonModels;
using Xunit;

namespace DotNetToolsOutdated.Tests;

public class OutdatedCommandTests
{
    [Fact]
    public void DiscoveryReturnsOnlyToolDirectories()
    {
        var store = Directory.CreateTempSubdirectory();
        try
        {
            foreach (var name in new[] { ".stage", ".locks", ".future", "dotnet-ef", "contoso.tool" })
                store.CreateSubdirectory(name);

            var names = OutdatedCommand.DiscoverGlobalPackages(store.FullName)
                .Select(pkg => pkg.PackageName).OrderBy(name => name, StringComparer.Ordinal);
            Assert.Equal(new[] { "contoso.tool", "dotnet-ef" }, names);
        }
        finally
        {
            store.Delete(true);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TableEmitsRowsWithMissingAndMixedLengthVersions(bool local)
    {
        var versions = new (string? Current, string? Available)[]
        {
            (null, "2.0"),
            ("1.0", null),
            (null, null),
            ("1.0", ""),
            ("10.20.300", "100.200.300"),
        };
        const string manifest = "dotnet-tools.json";
        var packages = new List<OutdatedResponse>();
        foreach (var (current, available) in versions)
        {
            var pkg = new OutdatedResponse
            {
                PackageName = $"tool-{packages.Count}",
                CurrentVer = current,
                AvailableVer = available,
                LocalManifestRefInfo = local ? new LocalManifestRefInfo(manifest, 1, true) : null,
            };
            pkg.processingResult.ProcessedOkOutdated = true;
            packages.Add(pkg);
        }

        var output = Path.GetTempFileName();
        try
        {
            new OutdatedCommand { OutputPath = output }.PrintTable(packages);
            var lines = File.ReadAllLines(output);
            Assert.Equal(packages.Count + 2, lines.Length);
            var header = lines[0];
            var currentCol = header.IndexOf("Current", StringComparison.Ordinal);
            var availableCol = header.IndexOf("Available", StringComparison.Ordinal);
            var manifestCol = header.IndexOf("Manifest", StringComparison.Ordinal);
            for (var i = 0; i < packages.Count; i++)
            {
                var row = lines[i + 2];
                Assert.Equal(packages[i].PackageName, row[..currentCol].TrimEnd());
                Assert.Equal(versions[i].Current ?? "", row[currentCol..availableCol].TrimEnd());
                var availableEnd = local ? manifestCol : row.Length;
                Assert.Equal(versions[i].Available ?? "", row[availableCol..availableEnd].TrimEnd());
                if (local) Assert.Equal(manifest, row[manifestCol..]);
            }
        }
        finally
        {
            File.Delete(output);
        }
    }
}
