using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Shipment.Application.Http;
using Shipment.Domain.Common;

namespace Shipment.Tests.Support;

/// <summary>
/// The REST API as a client uses it, with the records of the slices as its bodies and answers. The names on the wire are
/// guarded by ApiContractTests: renaming a field of a record changes the stored contract.
/// </summary>
public static class ApiCalls
{
    /// <summary>The wire format: enums as snake_case names, sizes as S, M, L, XL.</summary>
    private static readonly JsonSerializerOptions Wire = new(JsonSerializerDefaults.Web)
    {
        Converters =
        {
            new JsonStringEnumConverter<SizeClass>(allowIntegerValues: false),
            new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower, allowIntegerValues: false),
        },
    };

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    extension(HttpClient client)
    {
        /// <summary>One object; the call must succeed.</summary>
        public async Task<T> ReadAsync<T>(string path) =>
            (await client.GetFromJsonAsync<T>(path, Wire, Ct))!;

        public Task<List<T>> ListAsync<T>(string path) => client.ReadAsync<List<T>>(path);

        /// <summary>The status of a read, whatever it is.</summary>
        public async Task<HttpStatusCode> StatusAsync(string path) =>
            (await client.GetAsync(path, Ct)).StatusCode;

        /// <summary>A write that must succeed; the new row version.</summary>
        public async Task<uint> PostAsync(string path, object body) =>
            (await client.PostAsync<Saved>(path, body)).RowVersion;

        /// <summary>A write that must succeed; its answer.</summary>
        public async Task<T> PostAsync<T>(string path, object body) =>
            await AnswerAsync<T>(await client.PostRawAsync(path, body));

        /// <summary>An edit that must succeed; the new row version.</summary>
        public async Task<uint> PutAsync(string path, object body) =>
            (await client.PutAsync<Saved>(path, body)).RowVersion;

        /// <summary>An edit that must succeed; its answer.</summary>
        public async Task<T> PutAsync<T>(string path, object body) =>
            await AnswerAsync<T>(await client.PutRawAsync(path, body));

        /// <summary>A write that must be refused with this status and a detail that contains the message.</summary>
        public async Task PostRefusedAsync(
            string path,
            object body,
            HttpStatusCode status,
            string message
        ) => await RefusedAsync(await client.PostRawAsync(path, body), status, message);

        /// <summary>An edit that must be refused with this status and a detail that contains the message.</summary>
        public async Task PutRefusedAsync(
            string path,
            object body,
            HttpStatusCode status,
            string message
        ) => await RefusedAsync(await client.PutRawAsync(path, body), status, message);

        /// <summary>The answer to a write, whatever it is.</summary>
        public Task<HttpResponseMessage> PostRawAsync(string path, object body) =>
            client.PostAsJsonAsync(path, body, Wire, Ct);

        /// <summary>The answer to an edit, whatever it is.</summary>
        public Task<HttpResponseMessage> PutRawAsync(string path, object body) =>
            client.PutAsJsonAsync(path, body, Wire, Ct);
    }

    /// <summary>The statuses of two writes sent at the same time, the lower first.</summary>
    public static async Task<HttpStatusCode[]> RaceAsync(
        Func<Task<HttpResponseMessage>> one,
        Func<Task<HttpResponseMessage>> other
    )
    {
        var responses = await Task.WhenAll(Task.Run(one, Ct), Task.Run(other, Ct));
        return [.. responses.Select(r => r.StatusCode).Order()];
    }

    /// <summary>The body as JSON with one field set by its wire name: for a value the records cannot hold.</summary>
    public static JsonObject JsonWith(object body, string field, JsonNode? value)
    {
        var json = JsonSerializer.SerializeToNode(body, Wire)!.AsObject();
        Assert.True(json.ContainsKey(field), $"{body.GetType()} has no field {field}.");
        json[field] = value;
        return json;
    }

    private static async Task<T> AnswerAsync<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await DescribeAsync(response));
        return (await response.Content.ReadFromJsonAsync<T>(Wire, Ct))!;
    }

    private static async Task RefusedAsync(
        HttpResponseMessage response,
        HttpStatusCode status,
        string message
    )
    {
        var description = await DescribeAsync(response);
        Assert.True(
            response.StatusCode == status,
            $"Expected {(int)status} '{message}', got {description}"
        );
        var problem = JsonNode.Parse(await response.Content.ReadAsStringAsync(Ct))!;
        Assert.Contains(message, problem["detail"]!.GetValue<string>());
    }

    private static async Task<string> DescribeAsync(HttpResponseMessage response) =>
        $"{response.RequestMessage?.Method} {response.RequestMessage?.RequestUri?.PathAndQuery}: "
        + $"{(int)response.StatusCode} {await response.Content.ReadAsStringAsync(Ct)}";
}
