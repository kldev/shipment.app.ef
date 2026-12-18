using System.Net;
using System.Text.Json.Nodes;

namespace Shipment.Tests;

/// <summary>The REST API's calls as the tests make them: reads, writes and their refusals (ProblemDetails).</summary>
public static class ApiCalls
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    extension(HttpClient client)
    {
        /// <summary>A list (a JSON array).</summary>
        public async Task<JsonArray> ListAsync(string path) =>
            (await client.GetFromJsonAsync<JsonArray>(path, Ct))!;

        /// <summary>One object; the call must succeed.</summary>
        public async Task<JsonObject> GetObjectAsync(string path) =>
            (await client.GetFromJsonAsync<JsonObject>(path, Ct))!;

        /// <summary>A write that must succeed (2xx); its JSON answer.</summary>
        private async Task<JsonObject> SendAsync(HttpMethod method, string path, object body)
        {
            var response = await client.SendAsync(
                new HttpRequestMessage(method, path) { Content = JsonContent.Create(body) },
                Ct
            );
            if (!response.IsSuccessStatusCode)
                Assert.Fail(
                    $"{method} {path}: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync(Ct)}"
                );
            return (await response.Content.ReadFromJsonAsync<JsonObject>(Ct))!;
        }

        public Task<JsonObject> PostAsync(string path, object body) =>
            client.SendAsync(HttpMethod.Post, path, body);

        public Task<JsonObject> PutAsync(string path, object body) =>
            client.SendAsync(HttpMethod.Put, path, body);

        /// <summary>A write that must be refused with this status and a detail that contains <paramref name="message"/>.</summary>
        public async Task RefusedAsync(
            HttpMethod method,
            string path,
            object body,
            HttpStatusCode status,
            string message
        )
        {
            var response = await client.SendAsync(
                new HttpRequestMessage(method, path) { Content = JsonContent.Create(body) },
                Ct
            );
            var text = await response.Content.ReadAsStringAsync(Ct);
            Assert.True(
                response.StatusCode == status,
                $"{method} {path}: expected {(int)status} '{message}', got {(int)response.StatusCode} {text}"
            );
            Assert.Contains(message, JsonNode.Parse(text)!["detail"]!.GetValue<string>());
        }

        /// <summary>
        /// A body the API cannot bind (an unknown enum name, null for a value that cannot be null): 400 before any service
        /// rule, so no message of ours to check.
        /// </summary>
        public async Task NotBoundAsync(HttpMethod method, string path, object body)
        {
            var response = await client.SendAsync(
                new HttpRequestMessage(method, path) { Content = JsonContent.Create(body) },
                Ct
            );
            Assert.True(
                response.StatusCode == HttpStatusCode.BadRequest,
                $"{method} {path}: expected 400, got {(int)response.StatusCode} {await response.Content.ReadAsStringAsync(Ct)}"
            );
        }
    }

    extension(JsonObject result)
    {
        /// <summary>The row version a write answers with (xmin).</summary>
        public uint RowVersion() => result["rowVersion"]!.GetValue<uint>();
    }
}
