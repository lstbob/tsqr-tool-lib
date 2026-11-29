using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace TSQR.ToolLibrary.E2E.Support;

public sealed class ToolLibraryApi(ScenarioState state)
{
    public async Task SendAsync(HttpMethod method, string path, string? body)
    {
        using var request = new HttpRequestMessage(method, path.TrimStart('/'));
        if (state.AccessToken is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", state.AccessToken);
        }

        if (body is not null)
        {
            request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        }

        state.Response?.Dispose();
        state.Response = await state.Api.SendAsync(request);
        state.Body = await state.Response.Content.ReadAsStringAsync();
        state.Json?.Dispose();
        state.Json = null;
    }

    public JsonElement ParseBody()
    {
        state.Json ??= JsonDocument.Parse(state.Body ?? string.Empty);
        return state.Json.RootElement;
    }

    public string? ParseBodyText() => state.Body;

    public int StatusCode => (int)(state.Response ?? throw new InvalidOperationException("No request was sent.")).StatusCode;
}
