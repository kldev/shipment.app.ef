using System.Runtime.CompilerServices;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Shipment.Application.Http;
using Shipment.Tests.Support;

namespace Shipment.Tests.Web;

/// <summary>
/// The REST API against the contract stored next to this file. The other tests send and read the slices' own records, so
/// a renamed field, enum value or route would pass them; here it shows as a difference.
/// </summary>
[Trait("verify", "web")]
[Collection(ApiCollection.Name)]
public sealed class ApiContractTests(ApiFixture api)
{
    private static readonly JsonSerializerOptions Readable = new()
    {
        WriteIndented = true,
        NewLine = "\n",
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    [Fact]
    public async Task The_api_is_the_stored_contract()
    {
        var document = await DocumentAsync();
        // The address of the test server.
        document.Remove("servers");
        var actual = document.ToJsonString(Readable) + "\n";
        var file = ContractFile();
        if (Environment.GetEnvironmentVariable("UPDATE_API_CONTRACT") == "1")
            await File.WriteAllTextAsync(file, actual, TestContext.Current.CancellationToken);

        var stored = await File.ReadAllTextAsync(file, TestContext.Current.CancellationToken);
        var (was, now) = (stored.Split('\n'), actual.Split('\n'));
        var line = was.Zip(now).TakeWhile(pair => pair.First == pair.Second).Count();

        Assert.True(
            stored == actual,
            $"The API differs from {Path.GetFileName(file)} from line {line + 1}: "
                + $"'{was.ElementAtOrDefault(line)?.Trim()}' is now '{now.ElementAtOrDefault(line)?.Trim()}'. "
                + "If that is meant, run this test once with UPDATE_API_CONTRACT=1 and commit the file."
        );
    }

    [Fact]
    public async Task The_document_has_only_the_versioned_api()
    {
        var document = await DocumentAsync();

        Assert.Equal("Shipment API", document["info"]!["title"]!.GetValue<string>());
        var paths = document["paths"]!.AsObject().Select(p => p.Key).ToList();
        Assert.NotEmpty(paths);
        Assert.All(paths, p => Assert.StartsWith("/api/v1/", p));
    }

    private async Task<JsonObject> DocumentAsync() =>
        JsonNode
            .Parse(
                await api.CreateClient()
                    .GetStringAsync(
                        $"/openapi/{ApiRoutes.Document}.json",
                        TestContext.Current.CancellationToken
                    )
            )!
            .AsObject();

    private static string ContractFile([CallerFilePath] string thisFile = "") =>
        Path.Combine(Path.GetDirectoryName(thisFile)!, "api-contract.v1.json");
}
