using Habits.Shared;
using System.Net;
using System.Net.Http.Json;
using System.Reflection.PortableExecutable;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Habits.Web.Services;

public sealed class HabitsApiClient
{
    // Same JSON format as the API: camelCase names, enums as text.
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly HttpClient _http;
    private readonly CurrentUser _currentUser;

    public HabitsApiClient(HttpClient http, CurrentUser currentUser)
    {
        _http = http;
        _currentUser = currentUser;
    }

   
    public static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);

    private static string TodayQuery => $"today={Today:yyyy-MM-dd}";

    // ---------------- Queries ----------------

    public async Task<IReadOnlyList<HabitDto>> GetHabitsAsync(bool includeArchived = false)
    {
        var archived = includeArchived ? "true" : "false";
        return await GetAsync<List<HabitDto>>($"api/habits?includeArchived={archived}&{TodayQuery}");
    }

    // Atgriež null, ja ieraksts neeksistē (404).
    public async Task<HabitDto?> GetHabitAsync(Guid habitId)
    {
        try
        {
            return await GetAsync<HabitDto>($"api/habits/{habitId}?{TodayQuery}");
        }
        catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task<IReadOnlyList<HabitCompletionDto>> GetCompletionsAsync(Guid habitId) =>
        await GetAsync<List<HabitCompletionDto>>($"api/habits/{habitId}/completions");

    // ---------------- Commands ----------------

    public async Task<HabitDto> CreateAsync(CreateHabitDto dto)
    {
        using var response = await SendAsync(HttpMethod.Post, $"api/habits?{TodayQuery}", dto);
        return await ReadAsync<HabitDto>(response);
    }

    public async Task<HabitDto> UpdateAsync(UpdateHabitDto dto)
    {
        using var response = await SendAsync(HttpMethod.Put, $"api/habits/{dto.Id}?{TodayQuery}", dto);
        return await ReadAsync<HabitDto>(response);
    }

    public async Task SetArchivedAsync(Guid habitId, bool archived)
    {
        var action = archived ? "archive" : "restore";
        using var _ = await SendAsync(HttpMethod.Post, $"api/habits/{habitId}/{action}");
    }

    public async Task DeleteAsync(Guid habitId)
    {
        using var _ = await SendAsync(HttpMethod.Delete, $"api/habits/{habitId}");
    }

    public async Task MarkCompletedAsync(Guid habitId, DateOnly date)
    {
        var dto = new MarkHabitCompletedDto(habitId, date);
        using var _ = await SendAsync(HttpMethod.Post, $"api/habits/{habitId}/completions", dto);
    }

    public async Task UnmarkCompletedAsync(Guid habitId, DateOnly date)
    {
        using var _ = await SendAsync(HttpMethod.Delete, $"api/habits/{habitId}/completions/{date:yyyy-MM-dd}");
    }

    // ---------------- HTTP helpers ----------------

    private async Task<T> GetAsync<T>(string uri)
    {
        using var response = await SendAsync(HttpMethod.Get, uri);
        return await ReadAsync<T>(response);
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string uri, object? body = null)
    {
        using var request = new HttpRequestMessage(method, uri);
        request.Headers.Add(ApiHeaders.UserId, _currentUser.UserId);

        if (body is not null)
        {
            request.Content = JsonContent.Create(body, body.GetType(), options: JsonOptions);
        }

        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(request);
        }
        catch (HttpRequestException ex)   // API nestrādā, nav tīkla, CORS noraidija
        {
            throw new ApiUnavailableException(ex);
        }
        catch (TaskCanceledException ex)  // timeout
        {
            throw new ApiUnavailableException(ex);
        }

        if (!response.IsSuccessStatusCode)
        {
            var message = await ReadErrorMessageAsync(response);
            var status = response.StatusCode;
            response.Dispose();
            throw new ApiException(status, message);
        }

        return response;
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<T>(JsonOptions)
        ?? throw new ApiException(response.StatusCode, "Serveris atgrieza tukšu atbildi.");

    //ProblemDetails atbildes saprotamā veidā
    private static async Task<string> ReadErrorMessageAsync(HttpResponseMessage response)
    {
        try
        {
            var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(JsonOptions);
            if (problem is not null)
            {
                if (!string.IsNullOrWhiteSpace(problem.Detail)) return problem.Detail;

                var firstError = problem.Errors?.Values.SelectMany(e => e).FirstOrDefault();
                if (!string.IsNullOrWhiteSpace(firstError)) return firstError;

                if (!string.IsNullOrWhiteSpace(problem.Title)) return problem.Title;
            }
        }
        catch (JsonException)
        {
        }
        catch (NotSupportedException)
        {
        }

        return $"Servera kļūda ({(int)response.StatusCode}).";
    }
}

//ProblemDetails 
internal sealed record ProblemResponse(
    string? Title,
    string? Detail,
    Dictionary<string, string[]>? Errors);
